// -----------------------------------------------------------------------
// <copyright file="CupBracketRoundMapping.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Maps persisted cup bracket metadata (<see cref="BracketPair.RoundNumber"/>, <see cref="BracketPair.IsThirdPlace"/>)
/// to domain <see cref="Round"/> instances without depending on round labels, list order, or fixtures.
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

        return ResolveRoundByCupTreeNumber(rounds, cupShape.RoundCount);
    }

    /// <summary>
    /// Resolves the round that hosts <paramref name="pair"/> using fixtures first, then persisted cup-tree round numbers.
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

        if (cupShape is not null)
        {
            return pair.IsThirdPlace
                ? ResolveRoundByCupTreeNumber(rounds, CupShape.ThirdPlaceRoundNumber)
                : ResolveRoundByCupTreeNumber(rounds, pair.RoundNumber);
        }

        foreach (var round in rounds)
        {
            if (round.Fixtures.Any(f =>
                    string.Equals(f.BracketPairKey, pair.PairKey, StringComparison.Ordinal)))
            {
                return round;
            }
        }

        return pair.IsThirdPlace
            ? ResolveRoundByCupTreeNumber(rounds, CupShape.ThirdPlaceRoundNumber)
            : ResolveRoundByCupTreeNumber(rounds, pair.RoundNumber);
    }

    /// <summary>
    /// Resolves a round by persisted <see cref="Round.CupTreeRoundNumber"/>.
    /// </summary>
    public static Round? ResolveRoundByCupTreeNumber(IReadOnlyList<Round> rounds, int cupTreeRoundNumber)
    {
        ArgumentNullException.ThrowIfNull(rounds);
        return rounds.FirstOrDefault(round => round.CupTreeRoundNumber == cupTreeRoundNumber);
    }
}
