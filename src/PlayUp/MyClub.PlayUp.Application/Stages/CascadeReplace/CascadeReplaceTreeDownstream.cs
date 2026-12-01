// -----------------------------------------------------------------------
// <copyright file="CascadeReplaceTreeDownstream.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages.CascadeReplace;

/// <summary>
/// When a cup-tree confrontation returns to not played, clears finished results further downstream in the tree.
/// </summary>
internal static class CascadeReplaceTreeDownstream
{
    /// <summary>
    /// Walks form feeds from invalidated source pairs and strips finished results on dependent slots.
    /// Queues further pair invalidations when a finished downstream match is cleared.
    /// </summary>
    internal static void PropagateFromInvalidatedPairs(
        Stage stage,
        IEnumerable<string> sourcePairKeys,
        IReadOnlyList<Match> matches,
        IClock clock,
        List<CascadePlayedMatch> played)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(sourcePairKeys);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(played);

        var queue = new Queue<string>(sourcePairKeys.Select(BracketPair.NormalizePairKey));
        var seenPairs = new HashSet<string>(StringComparer.Ordinal);
        while (queue.Count > 0)
        {
            var pairKey = queue.Dequeue();
            if (!seenPairs.Add(pairKey))
            {
                continue;
            }

            foreach (var slotKey in SlotsFedFrom(stage, pairKey))
            {
                foreach (var invalidated in InvalidateFinishedOnSlot(stage, slotKey, matches, clock, played))
                {
                    if (invalidated is not null)
                    {
                        queue.Enqueue(invalidated);
                    }
                }
            }
        }
    }

    private static IEnumerable<string> SlotsFedFrom(Stage stage, string sourcePairKey)
    {
        var normalized = BracketPair.NormalizePairKey(sourcePairKey);
        foreach (var pair in stage.BracketPairs)
        {
            if (pair.SlotAFeed is not null
                && string.Equals(
                    BracketPair.NormalizePairKey(pair.SlotAFeed.SourcePairKey),
                    normalized,
                    StringComparison.Ordinal))
            {
                yield return pair.SlotAKey;
            }

            if (pair.SlotBFeed is not null
                && string.Equals(
                    BracketPair.NormalizePairKey(pair.SlotBFeed.SourcePairKey),
                    normalized,
                    StringComparison.Ordinal))
            {
                yield return pair.SlotBKey;
            }
        }
    }

    private static IEnumerable<string?> InvalidateFinishedOnSlot(
        Stage stage,
        string slotKey,
        IReadOnlyList<Match> matches,
        IClock clock,
        List<CascadePlayedMatch> played)
    {
        var byId = matches
            .Where(match => match.StageId.Equals(stage.Id))
            .ToDictionary(match => match.Id);
        foreach (var round in stage.Rounds)
        {
            foreach (var fixture in round.Fixtures)
            {
                var onA = string.Equals(fixture.SlotAKey, slotKey, StringComparison.Ordinal);
                var onB = string.Equals(fixture.SlotBKey, slotKey, StringComparison.Ordinal);
                if (!onA && !onB)
                {
                    continue;
                }

                foreach (var attachment in fixture.Attachments)
                {
                    if (!byId.TryGetValue(attachment.MatchId, out var match)
                        || match.Status != MatchStatus.Finished)
                    {
                        continue;
                    }

                    if (played.All(row => row.MatchId != match.Id.Value))
                    {
                        played.Add(new CascadePlayedMatch(
                            match.Id.Value,
                            match.StageId.Value,
                            match.HomeEntryId?.Value,
                            match.AwayEntryId?.Value));
                    }

                    match.InvalidateFinishedResult(clock);
                    yield return fixture.BracketPairKey;
                }
            }
        }
    }

    internal static string? BracketPairKeyForMatch(Stage stage, Guid matchId)
    {
        foreach (var round in stage.Rounds)
        {
            foreach (var fixture in round.Fixtures)
            {
                if (fixture.Attachments.All(attachment => attachment.MatchId.Value != matchId))
                {
                    continue;
                }

                return fixture.BracketPairKey;
            }
        }

        return null;
    }
}
