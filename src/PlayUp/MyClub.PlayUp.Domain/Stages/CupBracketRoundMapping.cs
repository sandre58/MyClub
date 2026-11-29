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
            : ResolveRoundOwningPair(rounds, cupShape, bracketPairs, anchor);
    }

    /// <summary>
    /// Resolves the round that hosts <paramref name="pair"/> using fixtures first, then structural cup metadata.
    /// </summary>
    public static Round? ResolveRoundOwningPair(
        IReadOnlyList<Round> rounds,
        CupShape cupShape,
        IReadOnlyList<BracketPair> bracketPairs,
        BracketPair pair)
    {
        ArgumentNullException.ThrowIfNull(rounds);
        ArgumentNullException.ThrowIfNull(cupShape);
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

        return pair.IsThirdPlace
            ? ResolveThirdPlaceRoundWithoutFixtures(rounds, cupShape, bracketPairs)
            : ResolveCompetitiveRoundWithoutFixtures(rounds, cupShape, bracketPairs, pair.RoundNumber);
    }

    private static Round? ResolveThirdPlaceRoundWithoutFixtures(
        IReadOnlyList<Round> rounds,
        CupShape cupShape,
        IReadOnlyList<BracketPair> bracketPairs)
    {
        if (!cupShape.ThirdPlaceEnabled)
        {
            return null;
        }

        if (!bracketPairs.Any(p => p.IsThirdPlace))
        {
            return null;
        }

        var competitive = OrderCompetitiveRounds(rounds, cupShape);
        var competitiveIds = competitive.Select(r => r.Id).ToHashSet();
        var third = rounds
            .Where(r => !competitiveIds.Contains(r.Id))
            .OrderBy(r => r.Id.Value)
            .FirstOrDefault();
        return third;
    }

    private static Round? ResolveCompetitiveRoundWithoutFixtures(
        IReadOnlyList<Round> rounds,
        CupShape cupShape,
        IReadOnlyList<BracketPair> bracketPairs,
        int roundNumber)
    {
        if (roundNumber < 1 || roundNumber > cupShape.RoundCount)
        {
            return null;
        }

        if (!bracketPairs.Any(p => !p.IsThirdPlace && p.RoundNumber == roundNumber))
        {
            return null;
        }

        var competitive = OrderCompetitiveRounds(rounds, cupShape);
        if (competitive.Count < roundNumber)
        {
            return null;
        }

        return competitive[roundNumber - 1];
    }

    /// <summary>
    /// Orders competitive rounds by materialization order (stable RoundId), excluding the third-place round when present.
    /// </summary>
    private static List<Round> OrderCompetitiveRounds(IReadOnlyList<Round> rounds, CupShape cupShape)
    {
        var ordered = rounds.OrderBy(r => r.Id.Value).ToList();
        if (!cupShape.ThirdPlaceEnabled || ordered.Count <= cupShape.RoundCount)
        {
            return ordered.Take(cupShape.RoundCount).ToList();
        }

        return ordered.Take(cupShape.RoundCount).ToList();
    }
}
