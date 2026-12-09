// -----------------------------------------------------------------------
// <copyright file="CupLegacyEntryRoundConfrontationCountRead.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Hub projection for entry-round confrontation count on legacy (without-tree) cups.
/// </summary>
internal static class CupLegacyEntryRoundConfrontationCountRead
{
    /// <summary>
    /// Resolves a count when the entry round is identifiable; otherwise <see langword="null"/>.
    /// </summary>
    internal static int? TryResolve(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        if (stage.CupShape is not null || stage.Rounds.Count == 0)
        {
            return null;
        }

        if (IsAmbiguousManualExtraRoundWithoutFixtures(stage))
        {
            return null;
        }

        var entryPairs = stage.BracketPairs.Where(pair => !pair.IsThirdPlace).ToArray();
        if (entryPairs.Length == 0)
        {
            return null;
        }

        var byRound = entryPairs
            .Select(pair => stage.FindRoundForConfrontationKey(pair.PairKey))
            .Where(round => round is not null)
            .GroupBy(round => round!.Id)
            .Select(group => new { RoundId = group.Key, Count = group.Count() })
            .OrderByDescending(group => group.Count)
            .ToArray();

        if (byRound.Length == 0)
        {
            return null;
        }

        if (byRound.Length > 1 && byRound[1].Count == byRound[0].Count)
        {
            return null;
        }

        var dominant = byRound[0];
        if (DominantFirstRoundIsUncertainEntryRound(stage, entryPairs, dominant.RoundId))
        {
            return null;
        }

        return dominant.Count;
    }

    private static bool DominantFirstRoundIsUncertainEntryRound(
        Stage stage,
        IReadOnlyList<BracketPair> entryPairs,
        RoundId dominantRoundId)
    {
        if (stage.Rounds.Count <= 1 || dominantRoundId != stage.Rounds[0].Id)
        {
            return false;
        }

        var firstRoundId = stage.Rounds[0].Id;
        var structuralOnFirst = entryPairs
            .Where(pair => stage.FindFixtureByBracketPairKey(pair.PairKey) is null)
            .Where(pair => stage.FindRoundForConfrontationKey(pair.PairKey)?.Id == firstRoundId)
            .ToArray();
        if (structuralOnFirst.Length == 0)
        {
            return false;
        }

        foreach (var structural in structuralOnFirst)
        {
            var structuralPrefix = PlacePrefix(structural.SlotAKey);
            if (structuralPrefix.Length == 0)
            {
                continue;
            }

            foreach (var other in entryPairs)
            {
                if (other.PairKey == structural.PairKey
                    || stage.FindFixtureByBracketPairKey(other.PairKey) is null)
                {
                    continue;
                }

                if (!SharesPlacePrefix(structural, other))
                {
                    continue;
                }

                var otherRound = stage.FindRoundForConfrontationKey(other.PairKey);
                if (otherRound is null
                    || otherRound.Id == firstRoundId
                    || !RoundNameMatchesPlacePrefix(otherRound.Name, structuralPrefix))
                {
                    continue;
                }

                return true;
            }
        }

        return false;
    }

    private static bool RoundNameMatchesPlacePrefix(string roundName, string placePrefix) =>
        roundName.StartsWith(placePrefix, StringComparison.OrdinalIgnoreCase)
        || placePrefix.StartsWith(roundName, StringComparison.OrdinalIgnoreCase);

    private static bool SharesPlacePrefix(BracketPair left, BracketPair right) =>
        SharesPlacePrefix(left.SlotAKey, right.SlotAKey)
        || SharesPlacePrefix(left.SlotAKey, right.SlotBKey)
        || SharesPlacePrefix(left.SlotBKey, right.SlotAKey)
        || SharesPlacePrefix(left.SlotBKey, right.SlotBKey);

    private static bool SharesPlacePrefix(string left, string right)
    {
        var leftPrefix = PlacePrefix(left);
        var rightPrefix = PlacePrefix(right);
        return leftPrefix.Length > 0
            && string.Equals(leftPrefix, rightPrefix, StringComparison.Ordinal);
    }

    private static string PlacePrefix(string slotKey)
    {
        var separator = slotKey.IndexOf('-', StringComparison.Ordinal);
        return separator <= 0 ? string.Empty : slotKey[..separator];
    }

    private static bool IsAmbiguousManualExtraRoundWithoutFixtures(Stage stage) =>
        stage.Rounds.Count > 1
        && stage.BracketPairs.Any(pair => !pair.IsThirdPlace)
        && stage.BracketPairs.All(pair =>
            pair.IsThirdPlace || stage.FindFixtureByBracketPairKey(pair.PairKey) is null);
}
