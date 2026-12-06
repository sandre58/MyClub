// -----------------------------------------------------------------------
// <copyright file="CupBracketPairSelection.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Cup bracket pair selection by persisted <see cref="BracketPair.RoundNumber"/>.
/// </summary>
public static class CupBracketPairSelection
{
    /// <summary>Entry-round competitive pairs for a cup tree stage.</summary>
    public static IReadOnlyList<BracketPair> EntryRoundPairs(Stage stage)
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
}
