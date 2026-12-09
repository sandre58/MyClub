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

        var firstDomainRound = stage.Rounds[0];
        var hasStructuralOnFirstDomainRound = entryPairs.Any(pair =>
            stage.FindFixtureByBracketPairKey(pair.PairKey) is null
            && stage.FindRoundForConfrontationKey(pair.PairKey)?.Id == firstDomainRound.Id);

        int count;
        if (hasStructuralOnFirstDomainRound)
        {
            count = CountPairsOnRound(stage, entryPairs, firstDomainRound.Id);
        }
        else
        {
            var byOwningRound = entryPairs
                .Select(pair => (pair, Round: stage.FindRoundForConfrontationKey(pair.PairKey)))
                .Where(entry => entry.Round is not null)
                .GroupBy(entry => entry.Round!.Id)
                .Select(group => new
                {
                    RoundId = group.Key,
                    Count = group.Count(),
                    Order = IndexOfRound(stage.Rounds, group.Key)
                })
                .OrderByDescending(group => group.Count)
                .ThenBy(group => group.Order)
                .ToArray();

            if (byOwningRound.Length == 0)
            {
                return null;
            }

            if (byOwningRound.Length > 1 && byOwningRound[1].Count == byOwningRound[0].Count)
            {
                return null;
            }

            count = CountPairsOnRound(stage, entryPairs, byOwningRound[0].RoundId);
        }

        return count > 0 ? count : null;
    }

    private static int CountPairsOnRound(
        Stage stage,
        IReadOnlyList<BracketPair> entryPairs,
        RoundId entryRoundId)
    {
        var counted = 0;
        foreach (var pair in entryPairs)
        {
            var fixture = stage.FindFixtureByBracketPairKey(pair.PairKey);
            if (fixture is not null)
            {
                var fixtureRound = stage.Rounds.FirstOrDefault(round =>
                    round.Fixtures.Any(candidate =>
                        string.Equals(candidate.BracketPairKey, pair.PairKey, StringComparison.Ordinal)));
                if (fixtureRound?.Id == entryRoundId)
                {
                    counted++;
                }
            }
            else if (stage.FindRoundForConfrontationKey(pair.PairKey)?.Id == entryRoundId)
            {
                counted++;
            }
        }

        return counted;
    }

    private static bool IsAmbiguousManualExtraRoundWithoutFixtures(Stage stage) =>
        stage.Rounds.Count > 1
        && stage.BracketPairs.Any(pair => !pair.IsThirdPlace)
        && stage.BracketPairs.All(pair =>
            pair.IsThirdPlace || stage.FindFixtureByBracketPairKey(pair.PairKey) is null)
        && !stage.Rounds
            .SelectMany(round => round.Fixtures)
            .Any(fixture => fixture.BracketPairKey is not null);

    private static int IndexOfRound(IReadOnlyList<Round> rounds, RoundId roundId)
    {
        for (var index = 0; index < rounds.Count; index++)
        {
            if (rounds[index].Id == roundId)
            {
                return index;
            }
        }

        return int.MaxValue;
    }
}
