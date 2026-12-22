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
        return stage.CupShape is null
            ? []
            : [.. stage.BracketPairs.Where(pair => pair is { IsThirdPlace: false, RoundNumber: 1 })];
    }

    /// <summary>Entry-round pairs for a cup tree stage; every bracket pair otherwise.</summary>
    internal static IReadOnlyList<BracketPair> EntryRoundOrAllPairs(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        return stage.CupShape is null ? stage.BracketPairs : EntryRoundPairs(stage);
    }
}
