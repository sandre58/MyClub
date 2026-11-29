// -----------------------------------------------------------------------
// <copyright file="CupBracketRoundMapping.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Maps persisted cup bracket metadata (<see cref="BracketPair.RoundNumber"/>, <see cref="BracketPair.IsThirdPlace"/>)
/// to domain <see cref="Round"/> instances without depending on round labels or list order.
/// </summary>
public static class CupBracketRoundMapping
{
    /// <summary>
    /// Resolves the competitive championship terminal round for a cup tree stage.
    /// </summary>
    public static Round? ChampionshipTerminalRound(
        IReadOnlyList<Round> rounds,
        CupShape cupShape,
        IReadOnlyList<BracketPair> bracketPairs)
    {
        ArgumentNullException.ThrowIfNull(rounds);
        ArgumentNullException.ThrowIfNull(cupShape);
        ArgumentNullException.ThrowIfNull(bracketPairs);

        var terminalNumber = cupShape.RoundCount;
        var anchor = bracketPairs.FirstOrDefault(
            p => !p.IsThirdPlace && p.RoundNumber == terminalNumber);
        return anchor is null
            ? null
            : ResolveRoundOwningPair(rounds, bracketPairs, anchor);
    }

    /// <summary>
    /// Resolves the round that hosts <paramref name="pair"/> using fixtures first, then structural cup metadata.
    /// </summary>
    public static Round? ResolveRoundOwningPair(
        IReadOnlyList<Round> rounds,
        IReadOnlyList<BracketPair> bracketPairs,
        BracketPair pair)
    {
        ArgumentNullException.ThrowIfNull(rounds);
        ArgumentNullException.ThrowIfNull(bracketPairs);
        ArgumentNullException.ThrowIfNull(pair);

        foreach (var round in rounds)
        {
            if (round.Fixtures.Any(f =>
                    string.Equals(f.BracketPairKey, pair.PairKey, StringComparison.Ordinal)))
            {
                return round;
            }
        }

        if (pair.IsThirdPlace)
        {
            return ResolveThirdPlaceRoundWithoutFixtures(rounds, bracketPairs);
        }

        return ResolveCompetitiveRoundWithoutFixtures(rounds, bracketPairs, pair.RoundNumber);
    }

    private static Round? ResolveThirdPlaceRoundWithoutFixtures(
        IReadOnlyList<Round> rounds,
        IReadOnlyList<BracketPair> bracketPairs)
    {
        if (!bracketPairs.Any(p => p.IsThirdPlace))
        {
            return null;
        }

        var competitiveRoundIds = CollectCompetitiveRoundIds(rounds, bracketPairs);
        return rounds.FirstOrDefault(round => !competitiveRoundIds.Contains(round.Id));
    }

    private static Round? ResolveCompetitiveRoundWithoutFixtures(
        IReadOnlyList<Round> rounds,
        IReadOnlyList<BracketPair> bracketPairs,
        int roundNumber)
    {
        var peers = bracketPairs
            .Where(p => !p.IsThirdPlace && p.RoundNumber == roundNumber)
            .ToArray();
        if (peers.Length == 0)
        {
            return null;
        }

        foreach (var round in rounds)
        {
            foreach (var peer in peers)
            {
                if (round.Fixtures.Any(f =>
                        string.Equals(f.BracketPairKey, peer.PairKey, StringComparison.Ordinal)))
                {
                    return round;
                }
            }
        }

        return null;
    }

    private static HashSet<RoundId> CollectCompetitiveRoundIds(
        IReadOnlyList<Round> rounds,
        IReadOnlyList<BracketPair> bracketPairs)
    {
        var ids = new HashSet<RoundId>();
        foreach (var pair in bracketPairs.Where(static p => !p.IsThirdPlace))
        {
            foreach (var round in rounds)
            {
                if (round.Fixtures.Any(f =>
                        string.Equals(f.BracketPairKey, pair.PairKey, StringComparison.Ordinal)))
                {
                    ids.Add(round.Id);
                }
            }
        }

        return ids;
    }
}
