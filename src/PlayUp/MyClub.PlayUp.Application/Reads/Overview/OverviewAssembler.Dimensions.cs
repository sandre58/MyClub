// -----------------------------------------------------------------------
// <copyright file="OverviewAssembler.Dimensions.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

public static partial class OverviewAssembler
{
    private static OverviewConstructionDimensionsDto BuildDimensions(
        Competition competition,
        StructureViewDto structureView,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        OverviewMatchCountsDto matchCounts,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var inConstruction = competition.Status is CompetitionStatus.Draft or CompetitionStatus.Ready;
        var running = competition.Status is CompetitionStatus.Running or CompetitionStatus.Suspended;
        var hasStructureBlockers = structureView.Readiness.Blockers.Count > 0;

        var teamsProminence = inConstruction
            ? hasStructureBlockers &&
              structureView.Readiness.Blockers.Contains(StructureViewAssembler.BlockerInsufficientParticipants)
                ? ProminenceDominant
                : ProminencePresent
            : ProminenceCondensed;

        var structureProminence = inConstruction ? structureView.Readiness.Blockers.Any(blocker => blocker is StructureViewAssembler.BlockerMissingStage or StructureViewAssembler.BlockerMissingStructure or StructureViewAssembler.BlockerMissingPotRules or StructureViewAssembler.BlockerCupBracketInvalid) ? ProminenceDominant : ProminencePresent : ProminenceCondensed;

        var regulationProminence = inConstruction ? ProminencePresent : ProminenceCondensed;
        var matchesProminence = matchCounts.Total == 0
            ? inConstruction ? ProminenceCondensed : ProminenceAbsent
            : running
                ? matchCounts.Live > 0 ? ProminenceDominant : ProminencePresent
                : ProminenceCondensed;

        var structureFacts = new Dictionary<string, string>
        {
            ["formatKind"] = structureView.Format.Kind?.ToString() ?? "None",
            ["groupCount"] = structureView.Structure.GroupCount.ToString(CultureInfo.InvariantCulture),
            ["roundCount"] = structureView.Structure.RoundCount.ToString(CultureInfo.InvariantCulture),
            ["matchdayCount"] =
                structureView.Structure.MatchdayCount.ToString(CultureInfo.InvariantCulture),
            ["slotCount"] = structureView.Structure.SlotCount.ToString(CultureInfo.InvariantCulture)
        };
        if (structureView.Format.Kind != StructureFormatKind.Swiss)
        {
            return new OverviewConstructionDimensionsDto(
                new OverviewDimensionDto(
                    teamsProminence,
                    new Dictionary<string, string>
                    {
                        ["activeCount"] = structureView.Participants.ActiveCount.ToString(CultureInfo.InvariantCulture),
                        ["occupyingCount"] =
                            structureView.Participants.OccupyingCount.ToString(CultureInfo.InvariantCulture),
                        ["minimumTeams"] =
                            structureView.Regulation.MinimumTeams.ToString(CultureInfo.InvariantCulture),
                        ["maximumTeams"] =
                            structureView.Regulation.MaximumTeams.ToString(CultureInfo.InvariantCulture)
                    }),
                new OverviewDimensionDto(structureProminence, structureFacts),
                BuildRegulationDimension(
                    competition,
                    structureView,
                    stages,
                    drawsByStage,
                    matchesByStage,
                    regulationProminence,
                    inConstruction,
                    penaltiesByStage),
                new OverviewDimensionDto(
                    matchesProminence,
                    new Dictionary<string, string>
                    {
                        ["live"] = matchCounts.Live.ToString(CultureInfo.InvariantCulture),
                        ["scheduled"] = matchCounts.Scheduled.ToString(CultureInfo.InvariantCulture),
                        ["finished"] = matchCounts.Finished.ToString(CultureInfo.InvariantCulture),
                        ["total"] = matchCounts.Total.ToString(CultureInfo.InvariantCulture)
                    }));
        }

        structureFacts["swissRoundCount"] =
            (structureView.Structure.SwissRoundCount ?? 0).ToString(CultureInfo.InvariantCulture);
        structureFacts["swissByeCount"] = stages
            .Where(stage => stage.IsSwiss)
            .Sum(stage => stage.SwissByeHistory.Count)
            .ToString(CultureInfo.InvariantCulture);

        return new OverviewConstructionDimensionsDto(
            new OverviewDimensionDto(
                teamsProminence,
                new Dictionary<string, string>
                {
                    ["activeCount"] = structureView.Participants.ActiveCount.ToString(CultureInfo.InvariantCulture),
                    ["occupyingCount"] =
                        structureView.Participants.OccupyingCount.ToString(CultureInfo.InvariantCulture),
                    ["minimumTeams"] =
                        structureView.Regulation.MinimumTeams.ToString(CultureInfo.InvariantCulture),
                    ["maximumTeams"] =
                        structureView.Regulation.MaximumTeams.ToString(CultureInfo.InvariantCulture)
                }),
            new OverviewDimensionDto(structureProminence, structureFacts),
            BuildRegulationDimension(
                competition,
                structureView,
                stages,
                drawsByStage,
                matchesByStage,
                regulationProminence,
                inConstruction,
                penaltiesByStage),
            new OverviewDimensionDto(
                matchesProminence,
                new Dictionary<string, string>
                {
                    ["live"] = matchCounts.Live.ToString(CultureInfo.InvariantCulture),
                    ["scheduled"] = matchCounts.Scheduled.ToString(CultureInfo.InvariantCulture),
                    ["finished"] = matchCounts.Finished.ToString(CultureInfo.InvariantCulture),
                    ["total"] = matchCounts.Total.ToString(CultureInfo.InvariantCulture)
                }));
    }

    /// <summary>
    /// Builds the regulation dimension: factual Competition + Stage summaries and transition readiness.
    /// </summary>
    /// <remarks>
    /// Reuses <see cref="StructureViewAssembler"/> readiness — does not invent Domain validation.
    /// PrepareStage / StartStage are status transitions, not regulation content gates — not projected here.
    /// Competition Prepare/Start are projected in <see cref="BuildActions"/>, not as regulation readiness.
    /// </remarks>
    private static OverviewRegulationDimensionDto BuildRegulationDimension(
        Competition competition,
        StructureViewDto structureView,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        string prominence,
        bool inConstruction,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var stageSummary = BuildStageRegulationSummary(structureView, stages);
        var mutable = competition.Status is CompetitionStatus.Draft or CompetitionStatus.Ready;
        var readiness = inConstruction
            ? BuildRegulationTransitionReadiness(structureView)
            : [];
        AppendFromSlotsTransitionReadiness(competition, stages, drawsByStage, matchesByStage, readiness, penaltiesByStage);
        AppendSwissGenerateNextRoundReadiness(competition, structureView, stages, matchesByStage, readiness, penaltiesByStage);

        return new OverviewRegulationDimensionDto(
            prominence,
            structureView.Regulation,
            stageSummary,
            mutable,
            readiness);
    }

    private static OverviewStageRegulationSummaryDto? BuildStageRegulationSummary(
        StructureViewDto structureView,
        IReadOnlyList<Stage> stages)
    {
        if (structureView.Format.PrimaryStageId is not { } primaryId)
        {
            return null;
        }

        var stage = stages.FirstOrDefault(candidate => candidate.Id.Value == primaryId);
        if (stage is null)
        {
            return null;
        }

        var regulation = stage.Regulation;
        var qualificationPaths = regulation.QualificationRules?.Paths.Count ?? 0;
        var progressionPaths = regulation.ProgressionRules?.Paths.Count ?? 0;

        return new OverviewStageRegulationSummaryDto(
            stage.Id.Value,
            stage.Name.Value,
            regulation.DrawRules is not null,
            regulation.DrawRules?.PotRules?.NumberOfPots,
            regulation.QualificationRules is not null,
            qualificationPaths,
            regulation.ProgressionRules is not null,
            progressionPaths,
            regulation.HasExplicitTieFormatDefault);
    }

    private static List<OverviewTransitionReadinessDto> BuildRegulationTransitionReadiness(
        StructureViewDto structureView)
    {
        var blockers = structureView.Readiness.Blockers;
        var readiness = new List<OverviewTransitionReadinessDto>();
        var kind = structureView.Format.Kind;

        // Championship never uses the draw path — omit Draw readiness. Swiss uses the slot draw.
        if (kind is not StructureFormatKind.Championship)
        {
            readiness.Add(
                new OverviewTransitionReadinessDto(
                    TransitionDraw,
                    structureView.Readiness.ReadyForDraw,
                    structureView.Readiness.ReadyForDraw ? [] : blockers));
        }

        // Cup and Swiss create fixtures from slots. The skeleton transition stays on Championship and Groups.
        if (kind is not (StructureFormatKind.Cup or StructureFormatKind.Swiss))
        {
            readiness.Add(
                new OverviewTransitionReadinessDto(
                    TransitionMaterializeMatches,
                    structureView.Readiness.ReadyForMaterialization,
                    structureView.Readiness.ReadyForMaterialization ? [] : blockers));
        }

        return readiness;
    }

    private static void AppendSwissGenerateNextRoundReadiness(
        Competition competition,
        StructureViewDto structureView,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        List<OverviewTransitionReadinessDto> readiness,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        if (competition.Status is CompetitionStatus.Completed or CompetitionStatus.Archived)
        {
            return;
        }

        var swissStages = stages.Where(stage => stage is { IsSwiss: true, SwissSettings: not null }).ToArray();
        if (swissStages.Length == 0)
        {
            return;
        }

        if (structureView.Format is { Kind: StructureFormatKind.Swiss, PrimaryStageId: { } primaryId })
        {
            var primary = swissStages.FirstOrDefault(stage => stage.Id.Value == primaryId);
            if (primary is not null)
            {
                AppendSwissGenerateNextRoundReadinessForStage(
                    competition,
                    primary,
                    stages,
                    matchesByStage,
                    readiness,
                    penaltiesByStage);
            }

            return;
        }

        foreach (var stage in swissStages)
        {
            AppendSwissGenerateNextRoundReadinessForStage(
                competition,
                stage,
                stages,
                matchesByStage,
                readiness,
                penaltiesByStage);
        }
    }

    private static void AppendSwissGenerateNextRoundReadinessForStage(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        List<OverviewTransitionReadinessDto> readiness,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var loaded = matchesByStage.TryGetValue(stage.Id, out var matches)
            ? matches
            : [];
        var evaluation = SwissNextRoundPlanning.Evaluate(competition, stage, loaded, stages, penaltiesByStage);
        readiness.Add(
            new OverviewTransitionReadinessDto(
                TransitionGenerateNextRound,
                evaluation.Ready,
                evaluation.BlockerCodes));
    }

    /// <summary>
    /// Projects from-slots transition only when an opportunity exists.
    /// Omitting the not-ready row avoids poisoning regulation primaryGap with
    /// <see cref="BlockerInsufficientOccupiedSlots"/> during early Cup construction
    /// (skeleton and draw are separate concepts).
    /// </summary>
    private static void AppendFromSlotsTransitionReadiness(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        List<OverviewTransitionReadinessDto> readiness,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        if (competition.Status is not (CompetitionStatus.Draft or CompetitionStatus.Ready or CompetitionStatus.Running))
        {
            return;
        }

        if (!stages.Any(stage =>
                TryDescribeFromSlotsOpportunity(competition, stage, drawsByStage.For(stage.Id), stages, matchesByStage, penaltiesByStage, out _)
                || TryDescribeCupTreeFromSlotsOpportunity(competition, stage, drawsByStage.For(stage.Id), stages, matchesByStage, penaltiesByStage)))
        {
            return;
        }

        readiness.Add(
            new OverviewTransitionReadinessDto(
                TransitionMaterializeFromOccupiedSlots,
                true,
                []));
    }

    private static bool TryDescribeCupTreeFromSlotsOpportunity(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        if (stage.CupShape is null
            || !StructureMaterializeAssembler.IsCupMaterializeCommandEnabled(competition, stage))
        {
            return false;
        }

        var eligibleByRound = CupTreeReadSupport.MaterializeEligibleCountByCupRound(
            competition,
            stage,
            draws,
            competitionStages,
            matchesByStage,
            penaltiesByStage);
        return eligibleByRound.Values.Any(count => count > 0);
    }

    /// <summary>
    /// Opportunity for from-slots materialization: Cup stage Draft/Ready with at least one
    /// eligible <see cref="BracketPair"/> (known sides distinct, unknown sides allowed, no fixture bound yet).
    /// </summary>
    private static bool TryDescribeFromSlotsOpportunity(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        out int occupiedSlotCount)
    {
        occupiedSlotCount = 0;
        if (competition.Status is not (CompetitionStatus.Draft or CompetitionStatus.Ready or CompetitionStatus.Running))
        {
            return false;
        }

        if (stage.Status is not (StageStatus.Draft or StageStatus.Ready))
        {
            return false;
        }

        if (!IsCupStage(stage) && stage is not { IsSwiss: true, SwissSettings.TeamCount: not null })
        {
            return false;
        }

        occupiedSlotCount = stage.Slots.Count(slot => slot.EntryId is not null);
        return MaterializeCupFromOccupiedSlots.CountEligiblePairs(
            stage,
            draws,
            competitionStages,
            penaltiesByStage,
            competition,
            matchesByStage) > 0;
    }

    private static bool IsCupStage(Stage stage) =>
        stage.Rounds.Count > 0 && stage.Groups.Count == 0 && stage.Matchdays.Count == 0;
}
