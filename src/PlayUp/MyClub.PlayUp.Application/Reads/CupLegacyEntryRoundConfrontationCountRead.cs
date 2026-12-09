// -----------------------------------------------------------------------
// <copyright file="CupLegacyEntryRoundConfrontationCountRead.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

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
            .Select(group => new { Count = group.Count() })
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

        return byRound[0].Count;
    }

    private static bool IsAmbiguousManualExtraRoundWithoutFixtures(Stage stage) =>
        stage.Rounds.Count > 1
        && stage.BracketPairs.Any(pair => !pair.IsThirdPlace)
        && stage.BracketPairs.All(pair =>
            pair.IsThirdPlace || stage.FindFixtureByBracketPairKey(pair.PairKey) is null);
}
