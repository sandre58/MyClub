// -----------------------------------------------------------------------
// <copyright file="OverviewAssembler.OperationalFocus.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

public static partial class OverviewAssembler
{
    private static OverviewOperationalFocusDto BuildOperationalFocus(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage,
        OverviewMatchCountsDto matchCounts,
        StructureFormatKind? formatKind,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var names = EntryDisplayNames.ToMap(competition);
        var stageFocus = stages
            .Select(stage => new OverviewStageFocusDto(stage.Id.Value, stage.Name.Value, stage.Status))
            .ToArray();

        var draws = stages
            .SelectMany(stage => drawsByStage.For(stage.Id).Draws
                .Where(draw => draw.Status != DrawStatus.Cancelled)
                .Select(draw => new OverviewDrawFocusDto(
                    stage.Id.Value,
                    draw.Id.Value,
                    draw.Kind,
                    draw.Status,
                    draw.Resolution.State,
                    DrawAppliedState.IsApplied(draw, stage))))
            .ToArray();

        var swissByes = stages
            .Where(stage => stage.IsSwiss)
            .SelectMany(stage => stage.SwissByeHistory.Select(bye => new OverviewSwissByeDto(
                stage.Id.Value,
                bye.RoundIndex,
                bye.EntryId.Value,
                EntryDisplayNames.Resolve(names, bye.EntryId) ?? bye.EntryId.Value.ToString())))
            .OrderBy(bye => bye.RoundIndex)
            .ThenBy(bye => bye.EntryId)
            .ToArray();

        var (recentUnit, nextUnit) = BuildTemporalSportUnits(competition, stages, matchesByStage, schedulesByStage, names);

        return new OverviewOperationalFocusDto(
            stageFocus,
            draws,
            matchCounts,
            swissByes,
            recentUnit,
            nextUnit,
            BuildStandingCompact(competition, stages, matchesByStage, penaltiesByStage),
            BuildReferenceStageGameRules(competition, stages, formatKind));
    }

    /// <summary>
    /// Game-rule facts for Overview Regulation — ReferenceStage only.
    /// </summary>
    internal static OverviewReferenceStageGameRulesDto? BuildReferenceStageGameRules(
        Competition competition,
        IReadOnlyList<Stage> stages,
        StructureFormatKind? competitionFormatKind)
    {
        var reference = ResolveReferenceStage(competition, stages);
        if (reference is null)
        {
            return null;
        }

        var match = reference.Regulation.MatchRules;

        // Stage StandingRules when classifying; otherwise competition defaults  for display.
        var standing = (reference.Regulation.StandingRules ?? competition.Regulation.StandingRules).Points;
        var roundsInOrder = CupTreeReadSupport.RoundsInFormOrder(reference);
        var entryRound = roundsInOrder.Count > 0 ? roundsInOrder[0] : null;
        var tie = entryRound is not null
            ? Stage.ResolveEffectiveTieFormat(entryRound, reference.Regulation)
            : Stage.ResolveEffectiveDefault(reference.Regulation);
        var variesByRound = roundsInOrder.Count > 1
                            && roundsInOrder
                                .Select(round => Stage.ResolveEffectiveTieFormat(round, reference.Regulation))
                                .DistinctBy(format => (
                                    format.NumberOfLegs,
                                    format.AggregateScoring,
                                    format.AwayGoalsRule is not null,
                                    format.ExtraTimeRule is not null,
                                    format.PenaltyShootoutRule is not null))
                                .Skip(1)
                                .Any();
        var formatKind = ResolveGameRulesFormatKind(reference, competitionFormatKind);

        return new OverviewReferenceStageGameRulesDto(
            reference.Id.Value,
            reference.Name.Value,
            formatKind.ToString(),
            standing.WinPoints,
            standing.DrawPoints,
            standing.LossPoints,
            match.Duration.NumberOfPeriods,
            match.Duration.DurationPerPeriod,
            match.ExtraTimePolicy is not null,
            match.PenaltyShootoutPolicy is not null,
            tie.NumberOfLegs,
            tie.AggregateScoring,
            tie.ExtraTimeRule is not null,
            tie.PenaltyShootoutRule is not null,
            reference.SwissSettings?.RoundCount,
            variesByRound);
    }

    private static StructureFormatKind ResolveGameRulesFormatKind(
        Stage stage,
        StructureFormatKind? competitionFormatKind) =>
        stage.IsSwiss
            ? StructureFormatKind.Swiss
            : competitionFormatKind ?? (stage.Rounds.Count > 0 && stage.Matchdays.Count == 0
                ? StructureFormatKind.Cup
                : stage.Groups.Count > 0
                    ? StructureFormatKind.Groups
                    : StructureFormatKind.Championship);

    private static OverviewStandingCompactDto? BuildStandingCompact(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        // Operational In-progress / Completed — not useful during construction.
        if (competition.Status is not (
            CompetitionStatus.Running or
            CompetitionStatus.Suspended or
            CompetitionStatus.Completed or
            CompetitionStatus.Archived))
        {
            return null;
        }

        var reference = ResolveReferenceStage(competition, stages);
        if (reference is null)
        {
            return null;
        }

        var matches = matchesByStage.TryGetValue(reference.Id, out var list) ? list : [];
        var section = ConsultationAssembler.ProjectStandingsForStage(competition, reference, matches, penaltiesByStage);
        return !section.Applicable || section.Tables.Count == 0
            ? null
            : new OverviewStandingCompactDto(
                reference.Id.Value,
                reference.Name.Value,
                [
                    .. section.Tables.Select(table => new OverviewStandingCompactTableDto(
                        table.Scope,
                        table.GroupId,
                        table.GroupName,
                        [
                            .. table.Rows.Select(row => new OverviewStandingCompactRowDto(
                                row.Position,
                                row.EntryId,
                                row.DisplayName,
                                row.Played,
                                row.Points))
                        ]))
                ]);
    }

    /// <summary>
    /// Reference stage for compact standing:
    /// first Running or Suspended in StageIds order; else last Completed in StageIds order; else null.
    /// For Overview display, Suspended is treated as Running. Multiple candidates → first wins (no error).
    /// </summary>
    public static Stage? ResolveReferenceStage(
        Competition competition,
        IReadOnlyList<Stage> stages)
    {
        var byId = stages.ToDictionary(stage => stage.Id);
        Stage? firstActive = null;
        Stage? lastCompleted = null;

        foreach (var stageId in competition.StageIds)
        {
            if (!byId.TryGetValue(stageId, out var stage))
            {
                continue;
            }

            if (firstActive is null && stage.Status is StageStatus.Running or StageStatus.Suspended)
            {
                firstActive = stage;
            }

            if (stage.Status == StageStatus.Completed)
            {
                lastCompleted = stage;
            }
        }

        return firstActive ?? lastCompleted;
    }
}
