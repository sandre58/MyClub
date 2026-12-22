// -----------------------------------------------------------------------
// <copyright file="CupCanonicalEntryRoundStartGate.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Cup Start guard: canonical mono-round entry pairs must have both placement slots filled before Running.
/// </summary>
internal static class CupCanonicalEntryRoundStartGate
{
    internal const string DisabledReasonCode = "IncompleteEntryRound";

    /// <summary>
    /// Stage-only start gate used when competition context is unavailable (operational edit guards).
    /// </summary>
    internal static bool BlocksStart(
        Stage stage,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);

        return TryGetCanonicalEntryRoundProgress(stage, out var canonical, out var placementIncomplete) && canonical > 0 ? placementIncomplete > 0 : (stage.IsSwiss && CupEntryRoundStartRules.FirstEmptySwissCase(stage) is not null) || (StructureSkeleton.InferFormat(stage) == StructureFormatKind.Cup && stage.Status == StageStatus.Ready && HasUndeterminedBracketPairs(stage));
    }

    /// <summary>
    /// Start gate with competition context: placement gauges count standing penalties.
    /// </summary>
    internal static bool BlocksStart(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (CupEntryRoundPairPlacementGauge.TryGetCanonicalEntryRoundDisplayProgress(
                competition,
                stage,
                draws,
                competitionStages,
                penaltiesByStage,
                out var canonicalPairCount,
                out var incompleteCanonicalPairs)
            && canonicalPairCount > 0)
        {
            if (incompleteCanonicalPairs > 0)
            {
                return true;
            }
        }

        if (stage.IsSwiss && CupEntryRoundStartRules.FirstEmptySwissCase(stage) is not null)
        {
            return true;
        }

        var explicitMeasure = CupEntryRoundPairPlacementGauge.TryMeasure(
            competition,
            stage,
            draws,
            competitionStages,
            penaltiesByStage);
        return explicitMeasure is { Capacity: > 0 } && explicitMeasure.Value.Filled < explicitMeasure.Value.Capacity;
    }

    internal static bool HasUndeterminedBracketPairs(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        var pairs = stage.CupShape is not null
            ? CupTreeRoundPairs.EntryRoundPairs(stage)
            : stage.BracketPairs;
        return pairs.Count != 0 && pairs.Any(pair => !IsPairDetermined(stage, pair));
    }

    /// <summary>
    /// Canonical mono-round Cup entry-round progress for Structure workspace advisories (UX tranche 2).
    /// </summary>
    internal static bool TryGetCanonicalEntryRoundProgress(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        out int canonicalPairCount,
        out int placementIncompletePairCount) =>
        CupEntryRoundPairPlacementGauge.TryGetCanonicalEntryRoundProgress(
            competition,
            stage,
            draws,
            competitionStages,
            penaltiesByStage,
            out canonicalPairCount,
            out placementIncompletePairCount);

    /// <summary>
    /// Stage-only fallback when competition context is unavailable (operational edit guards).
    /// </summary>
    internal static bool TryGetCanonicalEntryRoundProgress(
        Stage stage,
        out int canonicalPairCount,
        out int placementIncompletePairCount)
    {
        ArgumentNullException.ThrowIfNull(stage);
        canonicalPairCount = 0;
        var pairs = CupBracketTopologyClassifier.ExpectedCanonicalPairs(stage);
        if (pairs.Count == 0)
        {
            placementIncompletePairCount = 0;
            return false;
        }

        canonicalPairCount = pairs.Count;
        placementIncompletePairCount = pairs.Count(pair => !IsPairPlacementComplete(stage, pair));

        return true;
    }

    private static bool IsPairPlacementComplete(Stage stage, BracketPair pair) =>
        IsSlotPlacementFilled(stage, pair.SlotAKey)
        && IsSlotPlacementFilled(stage, pair.SlotBKey);

    private static bool IsSlotPlacementFilled(Stage stage, SlotKey slotKey) =>
        stage.FindSlot(slotKey.Value)?.EntryId is not null
        || stage.DirectAssignments.Any(assignment =>
            string.Equals(assignment.SlotKey, slotKey.Value, StringComparison.Ordinal));

    private static bool IsPairDetermined(Stage stage, BracketPair pair)
    {
        var slotA = stage.FindSlot(pair.SlotAKey);
        var slotB = stage.FindSlot(pair.SlotBKey);
        return slotA?.EntryId is { } home
               && slotB?.EntryId is { } away
               && !home.Equals(away);
    }
}
