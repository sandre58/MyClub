// -----------------------------------------------------------------------
// <copyright file="CupTreeMaterializer.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Builds rounds, slots, and bracket pairs for a multi-round cup tree.
/// </summary>
public static class CupTreeMaterializer
{
    /// <summary>
    /// Materializes the tree topology described by <paramref name="shape"/>.
    /// </summary>
    public static CupTreeTopology Plan(CupShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);

        var roundLabels = new List<(int RoundNumber, string RoundName)>(shape.RoundCount + (shape.ThirdPlaceEnabled ? 1 : 0));
        var slotKeys = new List<string>();
        var pairs = new List<BracketPair>();

        for (var roundNumber = 1; roundNumber <= shape.RoundCount; roundNumber++)
        {
            roundLabels.Add((
                roundNumber,
                CupTreeRoundNames.DefaultFrenchName(roundNumber, shape.RoundCount)));
            var confrontationCount = shape.ConfrontationsAtCompetitiveRound(roundNumber);
            for (var confrontationIndex = 1; confrontationIndex <= confrontationCount; confrontationIndex++)
            {
                var (pairKey, slotAKey, slotBKey, slotAFeed, slotBFeed) =
                    roundNumber == 1
                        ? BuildEntryRoundPair(confrontationIndex)
                        : BuildLinkedRoundPair(roundNumber, confrontationIndex, pairs);

                slotKeys.Add(slotAKey);
                slotKeys.Add(slotBKey);
                pairs.Add(new BracketPair(
                    pairKey,
                    slotAKey,
                    slotBKey,
                    roundNumber,
                    isThirdPlace: false,
                    slotAFeed,
                    slotBFeed));
            }
        }

        if (shape.ThirdPlaceEnabled)
        {
            roundLabels.Add((CupShape.ThirdPlaceRoundNumber, "Petite finale"));
            var semiFinalPairs = pairs
                .Where(p => p.RoundNumber == shape.RoundCount - 1 && !p.IsThirdPlace)
                .OrderBy(p => p.PairKey, StringComparer.Ordinal)
                .ToArray();
            if (semiFinalPairs.Length != 2)
            {
                throw new DomainException(
                    "Third-place materialization requires exactly two semi-final confrontations.",
                    StageErrorCodes.InvalidConfiguration);
            }

            const string slotA = "PF-S1";
            const string slotB = "PF-S2";
            slotKeys.Add(slotA);
            slotKeys.Add(slotB);
            pairs.Add(new BracketPair(
                "PF-P1",
                slotA,
                slotB,
                CupShape.ThirdPlaceRoundNumber,
                isThirdPlace: true,
                BracketPairSlotFeed.FromConfrontation(semiFinalPairs[0].PairKey, ProgressionOutcome.Loser),
                BracketPairSlotFeed.FromConfrontation(semiFinalPairs[1].PairKey, ProgressionOutcome.Loser)));
        }

        return new CupTreeTopology(roundLabels, slotKeys, pairs, shape);
    }

    private static (string PairKey, string SlotA, string SlotB, BracketPairSlotFeed? FeedA, BracketPairSlotFeed? FeedB)
        BuildEntryRoundPair(int confrontationIndex) =>
        ($"P{confrontationIndex}", $"S{(confrontationIndex * 2) - 1}", $"S{confrontationIndex * 2}", null, null);

    private static (string PairKey, string SlotA, string SlotB, BracketPairSlotFeed? FeedA, BracketPairSlotFeed? FeedB)
        BuildLinkedRoundPair(int roundNumber, int confrontationIndex, IReadOnlyList<BracketPair> existingPairs)
    {
        var prefix = $"T{roundNumber}";
        var pairKey = $"{prefix}-P{confrontationIndex}";
        var slotAKey = $"{prefix}-S{(confrontationIndex * 2) - 1}";
        var slotBKey = $"{prefix}-S{confrontationIndex * 2}";

        var previousRound = roundNumber - 1;
        var parentAKey = previousRound == 1
            ? $"P{(confrontationIndex * 2) - 1}"
            : $"T{previousRound}-P{(confrontationIndex * 2) - 1}";
        var parentBKey = previousRound == 1
            ? $"P{confrontationIndex * 2}"
            : $"T{previousRound}-P{confrontationIndex * 2}";

        if (existingPairs.All(p => !string.Equals(p.PairKey, parentAKey, StringComparison.Ordinal))
            || existingPairs.All(p => !string.Equals(p.PairKey, parentBKey, StringComparison.Ordinal)))
        {
            throw new DomainException(
                $"Missing parent confrontations for '{pairKey}'.",
                StageErrorCodes.InvalidConfiguration);
        }

        return (
            pairKey,
            slotAKey,
            slotBKey,
            BracketPairSlotFeed.FromConfrontation(parentAKey, ProgressionOutcome.Winner),
            BracketPairSlotFeed.FromConfrontation(parentBKey, ProgressionOutcome.Winner));
    }
}

/// <summary>
/// Planned cup topology before domain mutation.
/// </summary>
public sealed record CupTreeTopology(
    IReadOnlyList<(int RoundNumber, string RoundName)> Rounds,
    IReadOnlyList<string> SlotKeys,
    IReadOnlyList<BracketPair> BracketPairs,
    CupShape Shape);
