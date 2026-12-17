// -----------------------------------------------------------------------
// <copyright file="StageStartReadinessGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application guard: Ready → Running Start readiness.
/// </summary>
internal static class StageStartReadinessGuard
{
    /// <summary>Read-side disabled reason when eligible confrontations remain unmaterialized.</summary>
    internal const string DisabledUnmaterializedConfrontations = "UnmaterializedConfrontations";

    internal const string DisabledDrawObsoleteForConsumption = "DrawObsoleteForConsumption";

    internal const string DisabledIncompleteEntryRound = CupCanonicalEntryRoundStartGate.DisabledReasonCode;

    internal const string DisabledNoExploitableInitialConfrontations = "NoExploitableInitialConfrontations";

    internal const string DisabledPhaseRosterIncomplete =
        StructureMaterializeDisabledReasons.PhaseRosterIncomplete;

    internal const string DisabledGroupsNotReady = StructureMaterializeDisabledReasons.GroupsNotReady;

    internal const string DisabledNoDeterminedConfrontations =
        StructureMaterializeDisabledReasons.NoDeterminedConfrontations;

    private const string DisabledInitialRoundNotPlayable = "InitialRoundNotPlayable";

    internal static void EnsureReadyToStart(
        Stage stage,
        Competition competition,
        IReadOnlyList<MatchSummaryRow> matchSummaries,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(matchSummaries);
        if (stage.IsSwiss)
        {
            EnsureSwissEntryCasesReady(stage, competitionStages);
            StructureDrawConsumptionGate.EnsureNoObsoleteDrawsOnStage(stage);
            return;
        }

        EnsureCupEntryRoundReadyForStart(stage, matchSummaries);

        if (CupEntryRoundPairPlacementGauge.HasIncompleteStartedPairPlacement(competition, stage, competitionStages))
        {
            throw new ApplicationFailureException(
                "Start is blocked because canonical Cup entry-round pairs are not all placement-complete.",
                ApplicationErrorCodes.StartBlockedIncompleteEntryRound);
        }

        StructureDrawConsumptionGate.EnsureNoObsoleteDrawsOnStage(stage);

        if (TryGetProductionStartGap(competition, stage, matchSummaries, competitionStages) is { } productionGap)
        {
            ThrowStartBlockedForProductionGap(productionGap);
        }

        if (CupEntryRoundPairPlacementGauge.HasRemainingCanonicalEntryRoundPairs(competition, stage, competitionStages))
        {
            throw new ApplicationFailureException(
                "Start is blocked because canonical Cup entry-round pairs are not all placement-complete.",
                ApplicationErrorCodes.StartBlockedIncompleteEntryRound);
        }

        if (StageConfrontationMaterializationState.LacksExploitableInitialConfrontations(
                competition,
                stage,
                competitionStages))
        {
            throw new ApplicationFailureException(
                "Start is blocked because the phase requires initial confrontations but none can be established.",
                ApplicationErrorCodes.StartBlockedNoExploitableInitialConfrontations);
        }

        if (CupReadyLacksDeterminedConfrontations(stage, matchSummaries))
        {
            throw new ApplicationFailureException(
                "Start is blocked because no confrontation is determined for this Cup phase.",
                ApplicationErrorCodes.StartBlockedNoDeterminedConfrontations);
        }
    }

    internal static string? TryGetDisabledReasonCode(
        Stage stage,
        Competition competition,
        IReadOnlyList<MatchSummaryRow> matchSummaries,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(matchSummaries);
        if (TryGetCupEntryRoundStartBlockedReason(stage, matchSummaries) is { } entryRoundBlocked)
        {
            return entryRoundBlocked;
        }

        if (CupEntryRoundPairPlacementGauge.HasIncompleteStartedPairPlacement(competition, stage, competitionStages))
        {
            return DisabledIncompleteEntryRound;
        }

        if (StructureDrawConsumptionGate.StageHasObsoleteDrawForConsumption(stage))
        {
            return DisabledDrawObsoleteForConsumption;
        }

        if (TryGetProductionStartGap(competition, stage, matchSummaries, competitionStages) is { } productionGap)
        {
            return productionGap;
        }

        if (CupEntryRoundPairPlacementGauge.HasRemainingCanonicalEntryRoundPairs(competition, stage, competitionStages))
        {
            return DisabledIncompleteEntryRound;
        }

        if (StageConfrontationMaterializationState.LacksExploitableInitialConfrontations(
                competition,
                stage,
                competitionStages))
        {
            return DisabledNoExploitableInitialConfrontations;
        }

        if (CupReadyLacksDeterminedConfrontations(stage, matchSummaries))
        {
            return DisabledNoDeterminedConfrontations;
        }

        var format = StructureSkeleton.InferFormat(stage);
        return format == StructureFormatKind.Cup && !IsInitialRoundPlayable(stage)
            ? DisabledInitialRoundNotPlayable
            : null;
    }

    private static bool CupReadyLacksDeterminedConfrontations(
        Stage stage,
        IReadOnlyList<MatchSummaryRow> matchSummaries)
    {
        if (StructureSkeleton.InferFormat(stage) != StructureFormatKind.Cup
            || stage.Status is not StageStatus.Ready)
        {
            return false;
        }

        if (stage.BracketPairs.Count == 0)
        {
            return false;
        }

        if (matchSummaries.Any(row => row.StageId.Equals(stage.Id)))
        {
            return false;
        }

        foreach (var pair in stage.BracketPairs)
        {
            var slotA = stage.FindSlot(pair.SlotAKey);
            var slotB = stage.FindSlot(pair.SlotBKey);
            if (slotA?.EntryId is { } home
                && slotB?.EntryId is { } away
                && !home.Equals(away))
            {
                return false;
            }
        }

        return true;
    }

    private static string? TryGetProductionStartGap(
        Competition competition,
        Stage stage,
        IReadOnlyList<MatchSummaryRow> matchSummaries,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);
        if (stage.Status is not StageStatus.Ready)
        {
            return null;
        }

        var format = StructureSkeleton.InferFormat(stage);
        if (format == StructureFormatKind.Swiss)
        {
            if (CupEntryRoundStartRules.FirstEmptySwissCase(stage) is not null)
            {
                return DisabledIncompleteEntryRound;
            }

            if (StageConfrontationMaterializationState.CountEligibleUnmaterialized(
                    competition,
                    stage,
                    matchSummaries,
                    competitionStages) > 0)
            {
                return DisabledUnmaterializedConfrontations;
            }

            if (!SwissRoundOneRoster.CompositionMatchesSlotOccupants(stage, competitionStages))
            {
                return ApplicationErrorCodes.SwissCompositionSlotMismatch;
            }

            return null;
        }

        if ((format == StructureFormatKind.Groups && GroupsPlacementReadiness.BlocksProduction(stage))
            || StageConfrontationMaterializationState.CountEligibleUnmaterialized(
                competition,
                stage,
                matchSummaries,
                competitionStages) > 0
            || CupReadyEntryRoundMatchProductionIncomplete(stage))
        {
            return DisabledUnmaterializedConfrontations;
        }

        return format switch
        {
            StructureFormatKind.Championship when !ChampionshipSwissPhasePlaces.IsRosterComplete(
                competition,
                stage,
                competitionStages) => DisabledPhaseRosterIncomplete,
            _ => null
        };
    }

    private static bool BracketPairPlacementStarted(Stage stage, BracketPair pair)
    {
        var slotA = stage.FindSlot(pair.SlotAKey)?.EntryId;
        var slotB = stage.FindSlot(pair.SlotBKey)?.EntryId;
        return slotA is not null || slotB is not null;
    }

    private static bool CupReadyEntryRoundMatchProductionIncomplete(Stage stage)
    {
        if (StructureSkeleton.InferFormat(stage) != StructureFormatKind.Cup
            || stage.Status is not StageStatus.Ready
            || stage.BracketPairs.Count == 0)
        {
            return false;
        }

        var scope = stage.CupShape is not null
            ? CupTreeRoundPairs.EntryRoundPairs(stage)
            : stage.BracketPairs;
        var startedPairs = scope
            .Where(pair => BracketPairPlacementStarted(stage, pair))
            .ToArray();
        if (startedPairs.Length == 0)
        {
            return false;
        }

        var targetMatchSlots = startedPairs.Sum(pair =>
        {
            var entryRound = stage.FindRoundForConfrontationKey(pair.PairKey);
            var legs = entryRound is not null
                ? CupConfrontationMaterializer.ExpectedLegsForRound(stage, entryRound)
                : Stage.ResolveEffectiveDefault(stage.Regulation).NumberOfLegs;
            return legs > 0 ? legs : 1;
        });
        return StructureSkeleton.CountAttachedMatches(stage) < targetMatchSlots;
    }

    private static void ThrowStartBlockedForProductionGap(string productionGap) =>
        throw productionGap switch
        {
            DisabledUnmaterializedConfrontations => new ApplicationFailureException(
                "Start is blocked because eligible confrontations are not fully materialized.",
                ApplicationErrorCodes.StartBlockedUnmaterialized),
            DisabledPhaseRosterIncomplete => new ApplicationFailureException(
                "Start is blocked because the phase composition roster is incomplete.",
                ApplicationErrorCodes.StartBlockedPhaseRosterIncomplete),
            DisabledGroupsNotReady => new ApplicationFailureException(
                "Start is blocked because groups are not ready for this phase.",
                ApplicationErrorCodes.StartBlockedGroupsNotReady),
            _ => new ApplicationFailureException(
                "Start is blocked because production prerequisites are not met.",
                ApplicationErrorCodes.StartBlockedUnmaterialized)
        };

    internal static IReadOnlyList<MatchSummaryRow> ToSummaryRows(IReadOnlyList<Match> stageMatches) =>
    [
        .. stageMatches
            .Select(match => new MatchSummaryRow(
                match.Id,
                match.StageId,
                match.Status,
                match.HomeEntryId,
                match.AwayEntryId,
                match.Result,
                match.HasObservedLive))
    ];

    private static bool IsInitialRoundPlayable(Stage stage)
    {
        if (stage.Rounds.Count == 0)
        {
            return true;
        }

        var hasSlottedFixtures = stage.Rounds
            .SelectMany(round => round.Fixtures)
            .Any(fixture => fixture.SlotAKey is not null || fixture.SlotBKey is not null);
        if (!hasSlottedFixtures)
        {
            return true;
        }

        var entryPairs = stage.CupShape is not null
            ? CupTreeRoundPairs.EntryRoundPairs(stage)
            : CupEntryRoundStartRules.ResolveEntryRoundPairs(stage);
        if (entryPairs.Count > 0)
        {
            return entryPairs.All(pair => IsPairDetermined(stage, pair));
        }

        var initialRound = stage.Rounds.FirstOrDefault(round => round.CupTreeRoundNumber == 1)
                           ?? stage.Rounds[0];
        return initialRound.Fixtures.Any(fixture => IsFixturePlayable(stage, fixture));
    }

    private static bool IsFixturePlayable(Stage stage, Fixture fixture)
    {
        if (fixture.SlotAKey is null || fixture.SlotBKey is null)
        {
            return false;
        }

        var slotA = stage.Slots.FirstOrDefault(slot => slot.SlotKey == fixture.SlotAKey);
        var slotB = stage.Slots.FirstOrDefault(slot => slot.SlotKey == fixture.SlotBKey);
        return slotA?.EntryId is not null && slotB?.EntryId is not null;
    }

    private static bool IsPairDetermined(Stage stage, BracketPair pair)
    {
        var slotA = stage.FindSlot(pair.SlotAKey);
        var slotB = stage.FindSlot(pair.SlotBKey);
        return slotA?.EntryId is { } home
               && slotB?.EntryId is { } away
               && !home.Equals(away);
    }

    private static void EnsureSwissEntryCasesReady(Stage stage, IReadOnlyList<Stage> competitionStages)
    {
        if (stage.SwissSettings?.TeamCount is null)
        {
            throw new ApplicationFailureException(
                "Start is blocked because the Swiss phase has no team count; rebuild the structure first.",
                ApplicationErrorCodes.StartBlockedIncompleteEntryRound);
        }

        if (CupEntryRoundStartRules.FirstEmptySwissCase(stage) is { } empty)
        {
            throw new ApplicationFailureException(
                $"Start is blocked because case '{empty}' is empty.",
                ApplicationErrorCodes.StartBlockedIncompleteEntryRound);
        }

        var shape = EntryRoundShape.For(stage);
        foreach (var pair in shape.Pairs)
        {
            var fixture = stage.FindFixtureByBracketPairKey(pair.PairKey);
            if (fixture is null || fixture.Attachments.Count == 0)
            {
                throw new ApplicationFailureException(
                    "Start is blocked because eligible confrontations are not fully materialized.",
                    ApplicationErrorCodes.StartBlockedUnmaterialized);
            }
        }

        SwissRoundOneRoster.EnsureCompositionMatchesSlotOccupants(stage, competitionStages);
    }

    private static void EnsureCupEntryRoundReadyForStart(
        Stage stage,
        IReadOnlyList<MatchSummaryRow> matchSummaries)
    {
        if (TryGetCupEntryRoundStartBlockedReason(stage, matchSummaries) is null)
        {
            return;
        }

        throw new ApplicationFailureException(
            "Start is blocked because Cup entry-round places or materialized entry matches are incomplete.",
            ApplicationErrorCodes.StartBlockedIncompleteEntryRound);
    }

    private static string? TryGetCupEntryRoundStartBlockedReason(
        Stage stage,
        IReadOnlyList<MatchSummaryRow> matchSummaries)
    {
        if (!CupEntryRoundStartRules.AppliesTo(stage))
        {
            return null;
        }

        var snapshots = matchSummaries
            .Where(row => row.StageId.Equals(stage.Id))
            .Select(row => new MatchParticipantSnapshot(row.Id, row.HomeEntryId, row.AwayEntryId))
            .ToArray();

        if (CupEntryRoundStartRules.HasIncompletePlacement(stage)
            || CupEntryRoundStartRules.HasIncompleteMaterializedEntryMatches(stage, snapshots))
        {
            return DisabledIncompleteEntryRound;
        }

        return null;
    }
}
