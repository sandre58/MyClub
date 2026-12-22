// -----------------------------------------------------------------------
// <copyright file="SlotFeedResolver.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Pure WhoFeeds helper: resolves configuration feeds from a snapshot (no aggregate loading).
/// </summary>
public static class SlotFeedResolver
{
    /// <summary>
    /// Resolves all slots in the snapshot.
    /// </summary>
    /// <param name="snapshot">Immutable feed snapshot.</param>
    /// <returns>One resolution per slot key, in snapshot order.</returns>
    public static IReadOnlyList<SlotFeedResolution> ResolveAll(SlotFeedSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return [.. snapshot.SlotKeys.Select(key => Resolve(snapshot, key))];
    }

    /// <summary>
    /// Resolves a single slot key.
    /// </summary>
    /// <param name="snapshot">Immutable feed snapshot.</param>
    /// <param name="slotKey">Slot key to resolve.</param>
    /// <returns>The resolution for that slot.</returns>
    public static SlotFeedResolution Resolve(SlotFeedSnapshot snapshot, SlotKey slotKey)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var key = SlotKey.Create(slotKey).Value;
        if (!snapshot.SlotKeys.Contains(key, StringComparer.Ordinal))
        {
            throw new DomainException(
                $"Slot '{key}' is not part of the feed snapshot.",
                StageErrorCodes.FeedSnapshotInvalid);
        }

        var feedsForSlot = snapshot.Feeds
            .Where(feed => string.Equals(feed.SlotKey.Value, key, StringComparison.Ordinal))
            .ToArray();

        var counts = feedsForSlot
            .GroupBy(feed => feed.Source.Kind)
            .ToDictionary(group => group.Key, group => group.Count());

        var contributing = counts
            .Where(pair => pair.Value > 0)
            .Select(pair => pair.Key)
            .Order()
            .ToArray();

        if (contributing.Length == 0)
        {
            return SlotFeedResolution.Missing(key);
        }

        // InvalidFeed takes precedence when any kind has multiple sources.
        if (counts.Values.Any(count => count > 1))
        {
            return SlotFeedResolution.Invalid(key, contributing);
        }

        if (contributing.Length > 1)
        {
            return SlotFeedResolution.Multiple(key, contributing);
        }

        return SlotFeedResolution.Unique(key, feedsForSlot[0].Source);
    }
}
