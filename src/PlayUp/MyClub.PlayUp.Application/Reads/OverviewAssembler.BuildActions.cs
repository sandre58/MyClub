// -----------------------------------------------------------------------
// <copyright file="OverviewAssembler.BuildActions.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

public static partial class OverviewAssembler
{
    private static IReadOnlyList<OverviewActionDto> BuildActions(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        StructureViewDto structureView,
        NeedsAttentionDto attention,
        CompletionAnalysis? completion,
        Dictionary<Guid, Guid> fixtureToMatch,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var competitionOpen = competition.Status is not (CompetitionStatus.Completed or CompetitionStatus.Archived);

        var actions = structureView.Actions
            .Select(code => new OverviewActionDto(
                code,
                false,
                structureView.Format.PrimaryStageId))
            .ToList();

        if (!competitionOpen)
        {
            return AppendClosedCompetitionActions(actions, competition);
        }

        AppendCompetitionLifecycleActions(actions, competition);
        AppendPerStageTransitionAndDrawActions(
            actions,
            competition,
            stages,
            drawsByStage,
            matchesByStage,
            structureView,
            penaltiesByStage);
        AppendMaterializeCupAndSwissActions(
            actions,
            competition,
            stages,
            drawsByStage,
            matchesByStage,
            structureView,
            penaltiesByStage);
        AppendScheduleMatchAttentionAndCompletionActions(
            actions,
            competition,
            stages,
            drawsByStage,
            matchesByStage,
            structureView,
            attention,
            completion,
            fixtureToMatch);

        return DeduplicateActions(actions);
    }

    private static IReadOnlyList<OverviewActionDto> AppendClosedCompetitionActions(
        List<OverviewActionDto> actions,
        Competition competition)
    {
        if (competition.Status == CompetitionStatus.Completed)
        {
            actions.Add(new OverviewActionDto(ActionArchiveCompetition, false));
        }

        return DeduplicateActions(actions);
    }

    private static void AppendCompetitionLifecycleActions(
        List<OverviewActionDto> actions,
        Competition competition)
    {
        if (competition is { Status: CompetitionStatus.Draft, StageIds.Count: > 0 }
            && competition.Entries.Any(entry => entry.Status == EntryStatus.Active))
        {
            actions.Add(new OverviewActionDto(ActionPrepareCompetition, false));
        }

        switch (competition.Status)
        {
            case CompetitionStatus.Ready:
                actions.Add(new OverviewActionDto(ActionStartCompetition, false));
                break;
            case CompetitionStatus.Running:
                actions.Add(new OverviewActionDto(ActionSuspendCompetition, false));
                break;
            case CompetitionStatus.Suspended:
                actions.Add(new OverviewActionDto(ActionResumeCompetition, false));
                break;
        }
    }

    private static void AppendPerStageTransitionAndDrawActions(
        List<OverviewActionDto> actions,
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        StructureViewDto structureView,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        foreach (var stage in stages)
        {
            var stageParams = new Dictionary<string, string> { ["stageName"] = stage.Name.Value };
            var stageRows = matchesByStage.TryGetValue(stage.Id, out var loadedStageRows)
                ? loadedStageRows
                : [];
            switch (stage.Status)
            {
                case StageStatus.Draft:
                    if (IsTransitionEnabled(structureView, stage))
                    {
                        actions.Add(new OverviewActionDto(
                            ActionPrepareStage,
                            false,
                            stage.Id.Value,
                            Params: stageParams));
                    }

                    break;
                case StageStatus.Ready:
                    if (StageStartReadinessGuard.TryGetDisabledReasonCode(
                            stage,
                            drawsByStage.For(stage.Id),
                            competition,
                            stageRows,
                            stages,
                            penaltiesByStage) is null)
                    {
                        actions.Add(new OverviewActionDto(
                            ActionStartStage,
                            false,
                            stage.Id.Value,
                            Params: stageParams));
                    }

                    break;
                case StageStatus.Running:
                case StageStatus.Suspended:
                case StageStatus.Completed:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(stages));
            }

            var drawContext = new DrawActionContext(
                stage,
                drawsByStage.For(stage.Id),
                stages,
                MaterializedParticipantSnapshots.FromSummaryRows(stageRows),
                StageAttachedProduction.HasAttachedMatches(stage, stageRows));
            foreach (var draw in drawsByStage.For(stage.Id).Draws)
            {
                var projected = DrawActionEvaluator.Evaluate(drawContext, draw);
                if (projected.PublishAndApply.State == StageDrawActionState.Available)
                {
                    actions.Add(new OverviewActionDto(
                        ActionPublishAndApplyDraw,
                        false,
                        stage.Id.Value,
                        draw.Id.Value));
                }

                if (projected.Apply.State == StageDrawActionState.Available)
                {
                    actions.Add(new OverviewActionDto(
                        ActionApplyDraw,
                        false,
                        stage.Id.Value,
                        draw.Id.Value));
                }
            }
        }
    }

    private static void AppendMaterializeCupAndSwissActions(
        List<OverviewActionDto> actions,
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        StructureViewDto structureView,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        if (structureView.Readiness.ReadyForMaterialization
            && competition.Status is CompetitionStatus.Draft or CompetitionStatus.Ready
            && structureView.Format.PrimaryStageId is { } materializeStageId)
        {
            var primary = stages.First(candidate => candidate.Id.Value == materializeStageId);
            var existing = matchesByStage.TryGetValue(primary.Id, out var loaded)
                ? loaded
                : [];
            if (MaterializeMatches.CountUncoveredDeterminedPairs(competition, primary, existing, stages) > 0)
            {
                actions.Add(new OverviewActionDto(
                    ActionMaterializeMatches,
                    false,
                    materializeStageId,
                    Params: MaterializeCommandParams(primary, null)));
            }
        }

        foreach (var stage in stages.Where(candidate => candidate is { IsSwiss: true, SwissSettings: not null }))
        {
            var loaded = matchesByStage.TryGetValue(stage.Id, out var matches)
                ? matches
                : [];
            var evaluation = SwissNextRoundPlanning.Evaluate(competition, stage, loaded, stages, penaltiesByStage);
            if (!evaluation.Ready)
            {
                continue;
            }

            var generateParams = new Dictionary<string, string>
            {
                ["stageName"] = stage.Name.Value,
                ["roundIndex"] = evaluation.NextRoundIndex.ToString(CultureInfo.InvariantCulture),
                ["plannedRounds"] = evaluation.PlannedRoundCount.ToString(CultureInfo.InvariantCulture)
            };
            if (evaluation.NextRoundIndex == 1)
            {
                generateParams["labelVariant"] = "roundOne";
            }

            actions.Add(new OverviewActionDto(
                ActionGenerateNextRound,
                false,
                stage.Id.Value,
                Params: generateParams));
        }

        foreach (var stage in stages)
        {
            if (stage.CupShape is not null)
            {
                var eligibleByRound = CupTreeReadSupport.MaterializeEligibleCountByCupRound(
                    competition,
                    stage,
                    drawsByStage.For(stage.Id),
                    stages,
                    matchesByStage,
                    penaltiesByStage);
                foreach (var (roundKey, eligibleCount) in eligibleByRound)
                {
                    if (eligibleCount <= 0)
                    {
                        continue;
                    }

                    actions.Add(new OverviewActionDto(
                        ActionMaterializeFromOccupiedSlots,
                        false,
                        stage.Id.Value,
                        Params: MaterializeCommandParams(
                            stage,
                            new Dictionary<string, string>
                            {
                                ["cupTreeRoundNumber"] = roundKey,
                                ["eligiblePairCount"] = eligibleCount.ToString(CultureInfo.InvariantCulture)
                            })));
                }

                continue;
            }

            if (!TryDescribeFromSlotsOpportunity(competition, stage, drawsByStage.For(stage.Id), stages, matchesByStage, penaltiesByStage, out var occupiedSlotCount))
            {
                continue;
            }

            actions.Add(new OverviewActionDto(
                ActionMaterializeFromOccupiedSlots,
                false,
                stage.Id.Value,
                Params: MaterializeCommandParams(
                    stage,
                    new Dictionary<string, string>
                    {
                        ["occupiedSlotCount"] = occupiedSlotCount.ToString(CultureInfo.InvariantCulture)
                    })));
        }
    }

    private static void AppendScheduleMatchAttentionAndCompletionActions(
        List<OverviewActionDto> actions,
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        StructureViewDto structureView,
        NeedsAttentionDto attention,
        CompletionAnalysis? completion,
        Dictionary<Guid, Guid> fixtureToMatch)
    {
        if (structureView.Readiness.ReadyForSchedule
            && structureView.Format.PrimaryStageId is { } scheduleStageId)
        {
            actions.Add(new OverviewActionDto(
                ActionGenerateSchedule,
                false,
                scheduleStageId));
            actions.Add(new OverviewActionDto(
                ActionApplySchedule,
                false,
                scheduleStageId));
        }

        var liveMatches = matchesByStage
            .SelectMany(pair => pair.Value
                .Where(match => match.Status == MatchStatus.Live)
                .Select(match => (StageId: pair.Key.Value, Match: match)))
            .Take(3);
        foreach (var (stageId, match) in liveMatches)
        {
            actions.Add(new OverviewActionDto(
                ActionFinishMatch,
                false,
                stageId,
                MatchId: match.Id.Value));
        }

        var scheduledMatches = matchesByStage
            .SelectMany(pair => pair.Value
                .Where(match => match.Status == MatchStatus.Scheduled)
                .Select(match => (StageId: pair.Key.Value, Match: match)))
            .Take(3);
        foreach (var (stageId, match) in scheduledMatches)
        {
            actions.Add(new OverviewActionDto(
                ActionStartMatch,
                false,
                stageId,
                MatchId: match.Id.Value));
        }

        foreach (var item in attention.Items)
        {
            switch (item.Source)
            {
                case NeedsAttentionAssembler.SourceProgressionPending
                    or NeedsAttentionAssembler.SourceProgressionConflict:
                    {
                        var fixtureId = ResolveMaterializedFixtureIdForAttentionItem(item, stages);
                        Guid? matchId =
                            fixtureId is not null && fixtureToMatch.TryGetValue(fixtureId.Value, out var mid)
                                ? mid
                                : null;
                        var stageId = fixtureId is not null
                            ? FindStageIdForFixture(stages, fixtureId.Value)
                            : ResolveStageIdFromAttention(item, stages, drawsByStage);
                        actions.Add(new OverviewActionDto(
                            ActionApplyProgression,
                            false,
                            stageId,
                            MatchId: matchId,
                            FixtureId: fixtureId));
                        break;
                    }

                case NeedsAttentionAssembler.SourceQualificationPending
                    or NeedsAttentionAssembler.SourceQualificationConflict:
                    {
                        var stageId = ResolveStageIdFromAttention(item, stages, drawsByStage);
                        actions.Add(new OverviewActionDto(
                            ActionApplyQualification,
                            false,
                            stageId));
                        break;
                    }
            }
        }

        if (completion?.CanCompleteNormally == true)
        {
            actions.Add(new OverviewActionDto(ActionCompleteCompetition, false));
        }
    }
}
