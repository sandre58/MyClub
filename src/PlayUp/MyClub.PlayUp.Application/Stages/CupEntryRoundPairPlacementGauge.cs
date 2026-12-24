// -----------------------------------------------------------------------
// <copyright file="CupEntryRoundPairPlacementGauge.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Matchs prerequisite gauge — entry-round <em>pairs</em> with both placement slots filled (see <see cref="CupSlotPlacement"/>),
/// independent of slot <see cref="Slot.EntryId"/> resolution (see Qualifiés « Résolues ») and of Start gates.
/// </summary>
internal static class CupEntryRoundPairPlacementGauge
{
    internal static (int Filled, int Capacity)? TryMeasure(
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);

        var pairs = ResolveEntryRoundPairs(stage);
        if (pairs.Count == 0)
        {
            return null;
        }

        var filledSlots = CupSlotPlacement.FilledSlotKeys(stage, draws, competitionStages);
        var filled = pairs.Count(pair => IsPairPlacementComplete(filledSlots, pair));
        return filled == 0 && pairs.All(pair => !PairPlacementStarted(filledSlots, pair)) ? null : (filled, pairs.Count);
    }

    /// <summary>
    /// Canonical entry-round progress for hub gauges (all expected pairs; unscaffolded pairs count as incomplete).
    /// </summary>
    internal static bool TryGetCanonicalEntryRoundDisplayProgress(
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        out int canonicalPairCount,
        out int placementIncompletePairCount)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);

        var pairs = ResolveEntryRoundPairs(stage);
        if (pairs.Count == 0)
        {
            canonicalPairCount = 0;
            placementIncompletePairCount = 0;
            return false;
        }

        var filledSlots = CupSlotPlacement.FilledSlotKeys(stage, draws, competitionStages);
        canonicalPairCount = pairs.Count;
        placementIncompletePairCount = pairs.Count(pair => !IsPairPlacementComplete(filledSlots, pair));
        return true;
    }

    internal static bool HasIncompleteStartedPairPlacement(
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages) =>
        TryGetCanonicalEntryRoundDisplayProgress(
            stage,
            draws,
            competitionStages,
            out _,
            out var incomplete)
        && incomplete > 0;

    internal static bool HasRemainingCanonicalEntryRoundPairs(
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);

        var pairs = CupBracketTopologyClassifier.ExpectedCanonicalPairs(stage);
        if (pairs.Count == 0)
        {
            return false;
        }

        var filledSlots = CupSlotPlacement.FilledSlotKeys(stage, draws, competitionStages);
        var startedPairs = pairs.Where(pair => PairPlacementStarted(filledSlots, pair)).ToArray();
        return startedPairs.Length != 0 && startedPairs.All(pair => IsPairPlacementComplete(filledSlots, pair)) &&
               pairs.Count > startedPairs.Length;
    }

    /// <summary>
    /// Canonical entry-round progress aligned with the operational « Paires » gauge (placement, not team resolution).
    /// </summary>
    internal static bool TryGetCanonicalEntryRoundProgress(
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        out int canonicalPairCount,
        out int placementIncompletePairCount)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);

        var pairs = ResolveEntryRoundPairs(stage);
        if (pairs.Count == 0)
        {
            canonicalPairCount = 0;
            placementIncompletePairCount = 0;
            return false;
        }

        var filledSlots = CupSlotPlacement.FilledSlotKeys(stage, draws, competitionStages);
        var startedPairs = pairs.Where(pair => PairPlacementStarted(filledSlots, pair)).ToArray();
        if (startedPairs.Length == 0)
        {
            canonicalPairCount = 0;
            placementIncompletePairCount = 0;
            return false;
        }

        var filled = startedPairs.Count(pair => IsPairPlacementComplete(filledSlots, pair));
        canonicalPairCount = startedPairs.Length;
        placementIncompletePairCount = startedPairs.Length - filled;
        return true;
    }

    private static bool PairPlacementStarted(IReadOnlySet<string> filledSlots, BracketPair pair) =>
        filledSlots.Contains(pair.SlotAKey)
        || filledSlots.Contains(pair.SlotBKey);

    private static bool IsPairPlacementComplete(IReadOnlySet<string> filledSlots, BracketPair pair) =>
        filledSlots.Contains(pair.SlotAKey)
        && filledSlots.Contains(pair.SlotBKey);

    private static IReadOnlyList<BracketPair> ResolveEntryRoundPairs(Stage stage) =>
        CupEntryRoundStartRules.ResolveEntryRoundPairs(stage);
}
