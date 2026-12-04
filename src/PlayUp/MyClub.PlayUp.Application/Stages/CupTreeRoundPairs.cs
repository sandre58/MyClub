// -----------------------------------------------------------------------
// <copyright file="CupTreeRoundPairs.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Cup-tree bracket pair selection by persisted <see cref="BracketPair.RoundNumber"/>,
/// not list order or round labels.
/// </summary>
internal static class CupTreeRoundPairs
{
    internal static IReadOnlyList<BracketPair> EntryRoundPairs(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        if (stage.CupShape is null)
        {
            return [];
        }

        return
        [
            .. stage.BracketPairs.Where(pair => !pair.IsThirdPlace && pair.RoundNumber == 1)
        ];
    }

    internal static IReadOnlyList<BracketPair> PairsInCompetitiveRound(Stage stage, int roundNumber)
    {
        ArgumentNullException.ThrowIfNull(stage);
        return
        [
            .. stage.BracketPairs.Where(pair => !pair.IsThirdPlace && pair.RoundNumber == roundNumber)
        ];
    }

    internal static Round? ResolveRound(Stage stage, BracketPair pair)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(pair);
        if (stage.CupShape is null)
        {
            return stage.FindRoundForConfrontationKey(pair.PairKey);
        }

        return CupBracketRoundMapping.ResolveRoundOwningPair(
            stage.Rounds,
            stage.CupShape,
            stage.BracketPairs,
            pair);
    }
}
