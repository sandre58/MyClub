// -----------------------------------------------------------------------
// <copyright file="StructureMaterializeAssembler.cs" company="Stéphane ANDRE">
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

/// <summary>
/// Per-stage Structure workspace projection for Materialize (counts + exhaustive rows).
/// </summary>
internal static class StructureMaterializeAssembler
{
    private sealed record StructureMaterializePackInput(
        Competition Competition,
        Stage Stage,
        StageDraws Draws,
        StructureFormatKind Format,
        string CommandCode,
        int Determined,
        int Eligible,
        int Materialized,
        bool CommandEnabled,
        IReadOnlyList<StructureMaterializeConfrontationDto>? Confrontations = null,
        StructureInboundCompositionDto? InboundComposition = null,
        bool PhaseRosterComplete = true,
        int CanonicalEntryPairCount = 0,
        int UndeterminedCanonicalEntryPairCount = 0,
        int GroupsPlacementFilledCount = 0,
        int GroupsPlacementCapacityCount = 0,
        int ProspectiveConfrontationCount = 0,
        int CreatableRoundRemainingMatchSlots = 0,
        int? CreatableRoundCupTreeRoundNumber = null);

    public const string LabelVariantExhausted = "exhausted";
    public const string LabelVariantIdle = "idle";

    /// <summary>
    /// Builds the workspace capability, or <see langword="null" /> when the format has no Materialize command.
    /// </summary>
    public static StructureMaterializeDto? Assemble(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<MatchSummaryRow> matchSummaries,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        StructureInboundCompositionDto? inboundComposition = null,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage = null)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(matchSummaries);

        var format = StructureSkeleton.InferFormat(stage);
        return format switch
        {
            StructureFormatKind.Championship => AssembleChampionship(
                competition,
                stage,
                draws,
                competitionStages,
                matchSummaries),
            StructureFormatKind.Groups => AssembleGroups(
                competition,
                stage,
                draws,
                matchSummaries,
                inboundComposition),
            StructureFormatKind.Cup => AssembleCup(
                competition,
                stage,
                draws,
                competitionStages,
                inboundComposition,
                matchSummariesByStage,
                penaltiesByStage),
            StructureFormatKind.Swiss => AssembleSwiss(
                competition,
                stage,
                draws,
                competitionStages,
                matchSummariesByStage,
                penaltiesByStage),
            null => null,
            _ => null
        };
    }

    private static StructureMaterializeDto AssembleChampionship(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<MatchSummaryRow> matchSummaries)
    {
        var rosterReady = ChampionshipSwissPhasePlaces.IsRosterComplete(competition, stage, competitionStages);
        var entries = rosterReady
            ? ChampionshipSwissPhasePlaces.ResolveOccupyingRoster(competition, stage)
            : [];
        var covered = CoveredPairs(stage, matchSummaries);
        var pairs = entries.Count < 2
            ? []
            : MaterializeMatches.BuildRoundRobinRounds(entries, stage.MatchGenerationFormat)
                .SelectMany(round => round)
                .ToArray();
        var determined = pairs.Length;
        var materialized = pairs.Count(pair =>
            covered.Contains(MaterializeMatches.CoverageKey(pair.Home, pair.Away, stage.MatchGenerationFormat)));

        var mutable = IsChampionshipOrGroupsMutable(competition, stage);
        var eligible = mutable && rosterReady && determined > 0 ? determined - materialized : 0;
        return Pack(
            new StructureMaterializePackInput(
                competition,
                stage,
                draws,
                StructureFormatKind.Championship,
                OverviewAssembler.ActionMaterializeMatches,
                determined,
                eligible,
                materialized,
                eligible > 0,
                PhaseRosterComplete: rosterReady));
    }

    private static StructureMaterializeDto AssembleGroups(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<MatchSummaryRow> matchSummaries,
        StructureInboundCompositionDto? inboundComposition)
    {
        var covered = CoveredPairs(stage, matchSummaries);
        var names = EntryDisplayNames.ToMap(competition);
        var groupsReady = stage.Groups.Count > 0
                          && stage.Groups.All(group => group.EntryIds.Count >= 2);
        var mutable = IsChampionshipOrGroupsMutable(competition, stage);
        var rows = new List<StructureMaterializeConfrontationDto>();
        foreach (var group in stage.Groups)
        {
            if (group.EntryIds.Count < 2)
            {
                continue;
            }

            var pairs = MaterializeMatches.BuildRoundRobinRounds(
                    [.. group.EntryIds],
                    stage.MatchGenerationFormat)
                .SelectMany(round => round);
            foreach (var (home, away) in pairs)
            {
                var materialized = covered.Contains(
                    MaterializeMatches.CoverageKey(home, away, stage.MatchGenerationFormat));
                var eligible = groupsReady && mutable && !materialized;
                rows.Add(
                    new StructureMaterializeConfrontationDto(
                        $"{home.Value:N}|{away.Value:N}",
                        EntryDisplayNames.Resolve(names, home) ?? home.Value.ToString(),
                        EntryDisplayNames.Resolve(names, away) ?? away.Value.ToString(),
                        true,
                        materialized,
                        eligible,
                        false,
                        group.Name));
            }
        }

        var determined = rows.Count;
        var materializedCount = rows.Count(row => row.Materialized);
        var eligibleCount = rows.Count(row => row.Eligible);
        var (groupsPlacementFilled, groupsPlacementCapacity, blocksProduction) =
            GroupsPlacementReadiness.Evaluate(stage);
        var prospectiveConfrontations = CountGroupsProspectiveConfrontations(stage);
        return Pack(
            new StructureMaterializePackInput(
                competition,
                stage,
                draws,
                StructureFormatKind.Groups,
                OverviewAssembler.ActionMaterializeMatches,
                determined,
                eligibleCount,
                materializedCount,
                eligibleCount > 0 && !blocksProduction,
                rows,
                inboundComposition,
                GroupsPlacementFilledCount: groupsPlacementFilled,
                GroupsPlacementCapacityCount: groupsPlacementCapacity,
                ProspectiveConfrontationCount: prospectiveConfrontations));
    }

    private static int CountGroupsProspectiveConfrontations(Stage stage)
    {
        if (stage.Groups.Count == 0)
        {
            return 0;
        }

        var total = 0;
        foreach (var group in stage.Groups)
        {
            if (group.Capacity < 2)
            {
                return 0;
            }

            List<EntryId> placeholder =
            [
                .. Enumerable.Range(0, group.Capacity).Select(_ => EntryId.New())
            ];
            total += MaterializeMatches.BuildRoundRobinRounds(placeholder, stage.MatchGenerationFormat)
                .Sum(round => round.Count);
        }

        return total;
    }

    private static StructureMaterializeDto AssembleCup(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        StructureInboundCompositionDto? inboundComposition,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var names = EntryDisplayNames.ToMap(competition);
        var mutable = IsCupMutable(competition, stage);
        var pairContext = new CupBracketPairMaterialization.ResolutionContext(
            competitionStages,
            matchSummariesByStage,
            penaltiesByStage);
        var slotFeedSnapshot = SlotFeedSnapshotAssembler.Assemble(stage, draws, competitionStages);
        var rows = new List<StructureMaterializeConfrontationDto>(stage.BracketPairs.Count);
        foreach (var pair in stage.BracketPairs.OrderBy(item => item.PairKey, BracketPairKeyComparer.Comparer))
        {
            var (determined, _, materialized, eligibleForMaterialize, _, _, _, _) = CupPairEvaluation.Evaluate(
                new CupPairEvaluationInput(
                    competition,
                    stage,
                    draws,
                    pair,
                    competitionStages,
                    matchSummariesByStage,
                    mutable,
                    penaltiesByStage,
                    slotFeedSnapshot));
            var eligible = eligibleForMaterialize
                           && CupTreeMaterializationPrerequisites.AllowsMaterializingPair(
                               stage,
                               pair,
                               pairContext);
            int? cupTreeRoundNumber = stage.CupShape is null
                ? null
                : pair.IsThirdPlace
                    ? CupShape.ThirdPlaceRoundNumber
                    : pair.RoundNumber;
            rows.Add(
                new StructureMaterializeConfrontationDto(
                    pair.PairKey,
                    SideLabel(names, pair.SlotAKey, stage, pairContext),
                    SideLabel(names, pair.SlotBKey, stage, pairContext),
                    determined,
                    materialized,
                    eligible,
                    eligible,
                    CupTreeRoundNumber: cupTreeRoundNumber));
        }

        var determinedCount = rows.Count(row => row.Determined);
        var materializedCount = rows.Count(row => row.Materialized);
        var eligibleCount = rows.Count(row => row.Eligible);
        var creatableRound = CupCreatableRoundRead.TryResolveCreatableRound(stage, pairContext);
        var creatableRemaining = CupCreatableRoundRead.CountRemainingMatchSlotsOnCreatableRound(
            stage,
            draws,
            competition,
            competitionStages,
            mutable,
            penaltiesByStage,
            pairContext);
        var hasCanonicalEntryRound = CupEntryRoundPairPlacementGauge.TryGetCanonicalEntryRoundDisplayProgress(
            stage,
            draws,
            competitionStages,
            out var canonicalEntryPairCount,
            out var undeterminedCanonicalEntryPairCount);
        var canonicalCount = hasCanonicalEntryRound ? canonicalEntryPairCount : 0;
        var undeterminedCanonicalCount =
            hasCanonicalEntryRound ? undeterminedCanonicalEntryPairCount : 0;
        return Pack(
            new StructureMaterializePackInput(
                competition,
                stage,
                draws,
                StructureFormatKind.Cup,
                OverviewAssembler.ActionMaterializeFromOccupiedSlots,
                determinedCount,
                eligibleCount,
                materializedCount,
                eligibleCount > 0,
                rows,
                inboundComposition,
                CanonicalEntryPairCount: canonicalCount,
                UndeterminedCanonicalEntryPairCount: undeterminedCanonicalCount,
                CreatableRoundRemainingMatchSlots: creatableRemaining,
                CreatableRoundCupTreeRoundNumber: creatableRound?.CupTreeRoundNumber));
    }

    private static StructureMaterializeDto AssembleSwiss(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        if (stage.SwissSettings?.TeamCount is null)
        {
            return Pack(
                new StructureMaterializePackInput(
                    competition,
                    stage,
                    draws,
                    StructureFormatKind.Swiss,
                    OverviewAssembler.ActionMaterializeFromOccupiedSlots,
                    0,
                    0,
                    0,
                    false));
        }

        var mutable = stage.Status == StageStatus.Ready
                      && competition.Status is not (CompetitionStatus.Suspended
                          or CompetitionStatus.Completed
                          or CompetitionStatus.Archived);
        var pairContext = new CupBracketPairMaterialization.ResolutionContext(
            competitionStages,
            matchSummariesByStage,
            penaltiesByStage);
        var names = EntryDisplayNames.ToMap(competition);
        List<StructureMaterializeConfrontationDto> rows =
        [
            with(stage.BracketPairs.Count),
            .. from pair in stage.BracketPairs.OrderBy(item => item.PairKey, BracketPairKeyComparer.Comparer)
            let evaluation =
                CupPairEvaluation.Evaluate(new CupPairEvaluationInput(competition, stage, draws, pair, competitionStages, matchSummariesByStage, mutable, penaltiesByStage))
            let complete = SwissRoundOneMaterialization.IsCompletePair(stage, pair)
            let eligible = mutable && SwissRoundOneMaterialization.IsEligible(stage, pair, pairContext)
            select new StructureMaterializeConfrontationDto(pair.PairKey,
                SideLabel(names, pair.SlotAKey, stage, pairContext),
                SideLabel(names, pair.SlotBKey, stage, pairContext),
                complete,
                evaluation.Materialized,
                eligible,
                eligible)
        ];

        return Pack(
            new StructureMaterializePackInput(
                competition,
                stage,
                draws,
                StructureFormatKind.Swiss,
                OverviewAssembler.ActionMaterializeFromOccupiedSlots,
                rows.Count(row => row.Determined),
                rows.Count(row => row.Eligible),
                rows.Count(row => row.Materialized),
                rows.Any(row => row.Eligible),
                rows));
    }

    private static StructureMaterializeDto Pack(StructureMaterializePackInput input)
    {
        var commandEnabled = input.CommandEnabled;
        if (StructureDrawConsumptionGate.StageHasObsoleteDrawForConsumption(input.Stage, input.Draws))
        {
            commandEnabled = false;
        }

        var confrontations = input.Confrontations ?? [];
        var disabledReason = ResolveDisabledReason(
            input.Competition,
            input.Stage,
            input.Draws,
            input.Format,
            input.Determined,
            input.Eligible,
            input.Materialized,
            commandEnabled,
            input.PhaseRosterComplete,
            input.InboundComposition,
            confrontations.Count);
        return new StructureMaterializeDto(
            input.CommandCode,
            LabelVariant(input.Determined, input.Eligible, input.Materialized),
            input.Determined,
            input.Eligible,
            input.Materialized,
            commandEnabled,
            confrontations,
            disabledReason,
            input.CanonicalEntryPairCount,
            input.UndeterminedCanonicalEntryPairCount,
            input.GroupsPlacementFilledCount,
            input.GroupsPlacementCapacityCount,
            input.ProspectiveConfrontationCount,
            input.CreatableRoundRemainingMatchSlots,
            input.CreatableRoundCupTreeRoundNumber);
    }

    private static string? ResolveDisabledReason(
        Competition competition,
        Stage stage,
        StageDraws draws,
        StructureFormatKind format,
        int determined,
        int eligible,
        int materialized,
        bool commandEnabled,
        bool phaseRosterComplete,
        StructureInboundCompositionDto? inboundComposition,
        int totalConfrontationCount)
    {
        var hasDrawRules = stage.Regulation.DrawRules is not null;
        var drawExecutionBadge = StructureViewAssembler.GetDrawExecutionBadge(stage, draws, hasDrawRules);
        var deferGroupsNotReady = StructurePlaceOccupancyIssues.DeferGroupsNotReadyForDraw(
            hasDrawRules,
            drawExecutionBadge);
        if (StructureDrawConsumptionGate.StageHasObsoleteDrawForConsumption(stage, draws))
        {
            return StructureMaterializeDisabledReasons.DrawObsoleteForConsumption;
        }

        if (commandEnabled)
        {
            return null;
        }

        if (determined > 0 && materialized >= determined)
        {
            return totalConfrontationCount > materialized
                ? StructureMaterializeDisabledReasons.NoEligibleConfrontations
                : null;
        }

        if (MatchProductionInboundFeedDeferral.IsAwaitingResolution(inboundComposition, determined))
        {
            return StructureMaterializeDisabledReasons.NoDeterminedConfrontations;
        }

        var mutable = format switch
        {
            StructureFormatKind.Cup => IsCupMutable(competition, stage),
            StructureFormatKind.Groups or StructureFormatKind.Championship => IsChampionshipOrGroupsMutable(
                competition,
                stage),
            StructureFormatKind.Swiss => stage.Status == StageStatus.Ready
                                         && competition.Status is not (CompetitionStatus.Suspended
                                             or CompetitionStatus.Completed
                                             or CompetitionStatus.Archived),
            _ => false
        };

        return !mutable ? StructureMaterializeDisabledReasons.StructureNotMutable : format switch { StructureFormatKind.Championship when !phaseRosterComplete => StructureMaterializeDisabledReasons.PhaseRosterIncomplete, StructureFormatKind.Groups when !deferGroupsNotReady && GroupsPlacementReadiness.BlocksProduction(stage) => StructureMaterializeDisabledReasons.GroupsNotReady, _ => determined == 0 ? StructureMaterializeDisabledReasons.NoDeterminedConfrontations : eligible == 0 ? StructureMaterializeDisabledReasons.NoEligibleConfrontations : null };
    }

    private static string LabelVariant(int determined, int eligible, int materialized) =>
        eligible > 0 && materialized > 0
            ? OverviewAssembler.LabelVariantComplete
            : eligible > 0
                ? OverviewAssembler.LabelVariantCreate
                : determined > 0
                    ? LabelVariantExhausted
                    : LabelVariantIdle;

    private static HashSet<(EntryId First, EntryId Second)> CoveredPairs(
        Stage stage,
        IReadOnlyList<MatchSummaryRow> matchSummaries) =>
    [
        .. matchSummaries
            .Where(row => row.StageId.Equals(stage.Id) && row.HomeEntryId is not null && row.AwayEntryId is not null)
            .Select(row => MaterializeMatches.CoverageKey(
                row.HomeEntryId!.Value,
                row.AwayEntryId!.Value,
                stage.MatchGenerationFormat))
    ];

    private static string SideLabel(
        IReadOnlyDictionary<EntryId, string> names,
        SlotKey slotKey,
        Stage stage,
        CupBracketPairMaterialization.ResolutionContext pairContext)
    {
        var entryId = CupBracketPairMaterialization.ResolveSlotEntry(stage, slotKey, pairContext);
        return entryId is { } resolved
            ? EntryDisplayNames.Resolve(names, resolved) ?? slotKey.Value
            : slotKey.Value;
    }

    /// <summary>
    /// Read-side eligibility mirrors command preflight in
    /// <see cref="MaterializeMatches"/> (Ch/G) and <see cref="MaterializeCupFromOccupiedSlots"/> (Cup).
    /// Every format requires a Draft, Ready, or Running competition.
    /// Registered cup trees may materialize in Ready or Running; legacy cup stages stay Ready only.
    /// Dematerialization uses separate rules in <see cref="DematerializationCapability"/>.
    /// </summary>
    private static bool IsChampionshipOrGroupsMutable(Competition competition, Stage stage) =>
        competition.Capabilities.CanProgress
        && stage.Status is StageStatus.Ready;

    private static bool IsCupMutable(Competition competition, Stage stage) =>
        competition.Capabilities.CanProgress
        && (stage.Status is StageStatus.Ready
            || (stage.CupShape is not null && stage.Status is StageStatus.Running));

    internal static bool IsCupMaterializeCommandEnabled(Competition competition, Stage stage) =>
        IsCupMutable(competition, stage);

    internal static bool IsEntryRoundSlotMaterializeCommandEnabled(Competition competition, Stage stage) =>
        stage.IsSwiss
            ? competition.Status is not (
                  CompetitionStatus.Suspended
                  or CompetitionStatus.Completed
                  or CompetitionStatus.Archived)
              && stage.Status == StageStatus.Ready
            : IsCupMaterializeCommandEnabled(competition, stage);
}
