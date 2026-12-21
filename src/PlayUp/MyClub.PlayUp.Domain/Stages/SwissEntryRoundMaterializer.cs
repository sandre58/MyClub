// -----------------------------------------------------------------------
// <copyright file="SwissEntryRoundMaterializer.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Builds slot keys and entry-round pairs for a Swiss entry round before domain mutation.
/// </summary>
public static class SwissEntryRoundMaterializer
{
    /// <summary>
    /// Plans Swiss entry-round slots and bracket pairs for <paramref name="teamCount" /> teams.
    /// </summary>
    /// <param name="teamCount">Team count N (validated via <see cref="SwissSettings"/>).</param>
    public static SwissEntryRoundTopology Plan(int teamCount)
    {
        _ = new SwissSettings(SwissSettings.MinRoundCount, teamCount);

        var slotKeys = Enumerable.Range(1, teamCount).Select(SwissEntryRound.SlotKey).ToArray();
        var pairedSlotKeys = slotKeys.Take(SwissEntryRound.PairCount(teamCount) * 2).ToArray();
        var pairs = pairedSlotKeys.Length == 0
            ? Array.Empty<BracketPair>()
            : BracketPair.CreateEntryRoundPairs(pairedSlotKeys);
        return new SwissEntryRoundTopology(slotKeys, pairs);
    }
}

/// <summary>
/// Planned Swiss entry-round topology before domain mutation.
/// </summary>
public sealed record SwissEntryRoundTopology(
    IReadOnlyList<string> SlotKeys,
    IReadOnlyList<BracketPair> BracketPairs);
