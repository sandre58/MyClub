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

        var fixturesOnFirst = false;
        var fixturesOffFirst = false;
        foreach (var pair in entryPairs)
        {
            if (stage.FindFixtureByBracketPairKey(pair.PairKey) is null)
            {
                continue;
            }

            var fixtureRound = stage.Rounds.FirstOrDefault(round =>
                round.Fixtures.Any(fixture =>
                    string.Equals(fixture.BracketPairKey, pair.PairKey, StringComparison.Ordinal)));
            if (fixtureRound is null)
            {
                continue;
            }

            if (fixtureRound.Id == stage.Rounds[0].Id)
            {
                fixturesOnFirst = true;
            }
            else
            {
                fixturesOffFirst = true;
            }
        }

        return fixturesOnFirst && fixturesOffFirst;
    }

    private static bool IsAmbiguousManualExtraRoundWithoutFixtures(Stage stage) =>
        stage.Rounds.Count > 1
        && stage.BracketPairs.Any(pair => !pair.IsThirdPlace)
        && stage.BracketPairs.All(pair =>
            pair.IsThirdPlace || stage.FindFixtureByBracketPairKey(pair.PairKey) is null);
}