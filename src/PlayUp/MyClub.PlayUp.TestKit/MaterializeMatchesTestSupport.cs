// -----------------------------------------------------------------------
// <copyright file="MaterializeMatchesTestSupport.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.TestKit;

/// <summary>
/// Test helpers for championship / groups materialization expectations.
/// </summary>
public static class MaterializeMatchesTestSupport
{
    /// <summary>
    /// Builds single round-robin directed pairs (home/away ordered stably by EntryId).
    /// </summary>
    public static IReadOnlyList<(EntryId Home, EntryId Away)> BuildRoundRobinPairs(IReadOnlyList<EntryId> entries)
    {
        var ordered = entries.OrderBy(id => id.Value).ToList();
        var pairs = new List<(EntryId, EntryId)>();
        for (var i = 0; i < ordered.Count; i++)
        {
            for (var j = i + 1; j < ordered.Count; j++)
            {
                pairs.Add((ordered[i], ordered[j]));
            }
        }

        return pairs;
    }
}
