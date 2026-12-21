// -----------------------------------------------------------------------
// <copyright file="StructureMatchProductionCapacity.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Match-slot capacity for production gauges (legs-aware); confrontations come from materialize reads.
/// </summary>
internal static class StructureMatchProductionCapacity
{
    internal static int ResolveLegsPerConfrontation(
        StructureTieFormatSummaryDto? defaultTieFormat,
        int? numberOfLegs)
    {
        var legs = numberOfLegs ?? defaultTieFormat?.NumberOfLegs ?? 1;
        return legs > 0 ? legs : 1;
    }

    internal static int ConfrontationsToMatchSlots(int confrontationCount, int legsPerConfrontation) =>
        confrontationCount <= 0 ? 0 : confrontationCount * legsPerConfrontation;

    /// <summary>
    /// Full-form match-slot capacity for a cup with persisted <see cref="CupShape"/>
    /// (every competitive confrontation plus third place when enabled, legs per round).
    /// </summary>
    internal static bool UsesShapedMultiRoundCupFullTreePrimaryGauge(Stage stage) =>
        stage.CupShape is { RoundCount: > 1 };

    internal static int ResolveShapedCupFormProductionCapacityMatchSlots(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        var shape = stage.CupShape
                    ?? throw new InvalidOperationException("Cup shape is required.");
        var total = 0;
        for (var roundNumber = 1; roundNumber <= shape.RoundCount; roundNumber++)
        {
            var confrontations = shape.ConfrontationsAtCompetitiveRound(roundNumber);
            var round = stage.Rounds.FirstOrDefault(candidate =>
                candidate.CupTreeRoundNumber == roundNumber);
            var legs = round is not null
                ? CupConfrontationMaterializer.ExpectedLegsForRound(stage, round)
                : Stage.ResolveEffectiveDefault(stage.Regulation).NumberOfLegs;
            total += ConfrontationsToMatchSlots(confrontations, legs);
        }

        if (!shape.ThirdPlaceEnabled) return total;
        {
            var thirdPlaceRound = stage.Rounds.FirstOrDefault(candidate =>
                candidate.CupTreeRoundNumber == CupShape.ThirdPlaceRoundNumber);
            var legs = thirdPlaceRound is not null
                ? CupConfrontationMaterializer.ExpectedLegsForRound(stage, thirdPlaceRound)
                : Stage.ResolveEffectiveDefault(stage.Regulation).NumberOfLegs;
            total += ConfrontationsToMatchSlots(1, legs);
        }

        return total;
    }

    internal static int ResolveProspectiveChampionshipMatchSlots(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        int legsPerConfrontation)
    {
        var places = ChampionshipSwissPhasePlaces.ResolvePlacesN(competition, stage, competitionStages);
        if (places is null or < 2)
        {
            return 0;
        }

        var confrontations = places.Value * (places.Value - 1) / 2;
        return ConfrontationsToMatchSlots(confrontations, legsPerConfrontation);
    }

    internal static int ResolveProductionCapacityMatchSlots(
        StructureMaterializeDto materialize,
        StructureFormatKind? formatKind,
        int legsPerConfrontation,
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages)
    {
        var determined = materialize.DeterminedCount;
        if (determined > 0 && !IsGroupsPoolPlacementIncomplete(materialize))
        {
            if (materialize.CommandCode != OverviewAssembler.ActionMaterializeFromOccupiedSlots)
                return ConfrontationsToMatchSlots(determined, legsPerConfrontation);
            if (TryResolveEntryRoundSlotMaterializeCapacityMatchSlots(
                    formatKind,
                    stage,
                    legsPerConfrontation,
                    out var entryRoundCapacity))
            {
                return entryRoundCapacity;
            }

            var capacityConfrontations = Math.Max(determined, materialize.MaterializedCount);
            return ConfrontationsToMatchSlots(capacityConfrontations, legsPerConfrontation);
        }

        if (materialize.CommandCode == OverviewAssembler.ActionMaterializeFromOccupiedSlots
            && TryResolveEntryRoundSlotMaterializeCapacityMatchSlots(
                formatKind,
                stage,
                legsPerConfrontation,
                out var entryOnlyCapacity))
        {
            return entryOnlyCapacity;
        }

        if (!IsGroupsPoolPlacementIncomplete(materialize))
        {
            return formatKind is StructureFormatKind.Championship
                ? ResolveProspectiveChampionshipMatchSlots(
                    competition,
                    stage,
                    competitionStages,
                    legsPerConfrontation)
                : 0;
        }

        var prospective = materialize.ProspectiveConfrontationCount;
        return prospective > 0
            ? ConfrontationsToMatchSlots(prospective, legsPerConfrontation)
            : 0;
    }

    internal static bool IsGroupsPoolPlacementIncomplete(StructureMaterializeDto materialize)
    {
        if (materialize.DisabledReason == StructureMaterializeDisabledReasons.GroupsNotReady)
        {
            return true;
        }

        var capacity = materialize.GroupsPlacementCapacityCount;
        var filled = materialize.GroupsPlacementFilledCount;
        return capacity > 0 && filled < capacity;
    }

    internal static bool PhaseRosterBlocksProduction(
        StructureMaterializeDto? materialize,
        StructureFormatKind? formatKind,
        PhaseRosterPresentationKind? phaseRosterPresentation,
        StageStatus status) =>
        materialize?.DisabledReason == StructureMaterializeDisabledReasons.PhaseRosterIncomplete ||
        (status == StageStatus.Ready
         && formatKind is StructureFormatKind.Championship or StructureFormatKind.Swiss &&
         phaseRosterPresentation is PhaseRosterPresentationKind.AwaitingInboundQualification
             or PhaseRosterPresentationKind.CompositionIncomplete);

    internal static int ResolveCreatableRoundMaterializedMatchSlots(Stage stage) =>
        CupCreatableRoundRead.TryResolveGaugeScope(stage) is { } scope
            ? CupCreatableRoundRead.CountMaterializedMatchSlots(stage, scope)
            : 0;

    internal static bool TryResolveCreatableRoundCapacityMatchSlots(Stage stage, out int capacity)
    {
        if (CupCreatableRoundRead.TryResolveGaugeScope(stage) is not { } scope)
        {
            capacity = 0;
            return false;
        }

        capacity = CupCreatableRoundRead.CountCapacityMatchSlots(stage, scope);
        return capacity > 0;
    }

    private static bool TryResolveEntryRoundSlotMaterializeCapacityMatchSlots(
        StructureFormatKind? formatKind,
        Stage stage,
        int legsPerConfrontation,
        out int capacity)
    {
        switch (formatKind)
        {
            case StructureFormatKind.Cup
                when TryResolveCreatableRoundCapacityMatchSlots(stage, out capacity):
                return true;
            case StructureFormatKind.Swiss:
                {
                    var pairCount = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage).Count;
                    if (pairCount > 0)
                    {
                        capacity = ConfrontationsToMatchSlots(pairCount, legsPerConfrontation);
                        return true;
                    }

                    break;
                }
        }

        capacity = 0;
        return false;
    }

    internal static (int Filled, int Capacity)? ResolveDeterminedConfrontationGauge(
        StructureMaterializeDto materialize)
    {
        var rows = materialize.Confrontations;
        if (rows.Count == 0)
        {
            return null;
        }

        var filled = rows.Count(row => row.Determined);
        return (filled, rows.Count);
    }
}
