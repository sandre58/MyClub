// -----------------------------------------------------------------------
// <copyright file="SlotFeedSnapshot.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Immutable configuration snapshot used by <see cref="SlotFeedResolver"/> (no <see cref="Slot.EntryId"/>).
/// </summary>
public sealed record SlotFeedSnapshot
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SlotFeedSnapshot"/> class.
    /// </summary>
    public SlotFeedSnapshot(
        StageId targetStageId,
        IReadOnlyList<string> slotKeys,
        IReadOnlyList<SlotFeed> feeds)
    {
        ArgumentNullException.ThrowIfNull(slotKeys);
        ArgumentNullException.ThrowIfNull(feeds);

        var normalizedKeys = slotKeys.Select(k => SlotKey.Create(k).Value).ToArray();
        if (normalizedKeys.Distinct(StringComparer.Ordinal).Count() != normalizedKeys.Length)
        {
            throw new DomainException(
                "Slot keys in a feed snapshot must be unique.",
                StageErrorCodes.FeedSnapshotInvalid);
        }

        var keySet = normalizedKeys.ToHashSet(StringComparer.Ordinal);

        foreach (var feed in feeds)
        {
            if (!keySet.Contains(feed.SlotKey.Value))
            {
                throw new DomainException(
                    $"Feed targets unknown slot '{feed.SlotKey.Value}'.",
                    StageErrorCodes.FeedSnapshotInvalid);
            }
        }

        TargetStageId = targetStageId;
        SlotKeys = normalizedKeys;
        Feeds = [.. feeds];
    }

    /// <summary>
    /// Gets the target stage identity.
    /// </summary>
    public StageId TargetStageId { get; }

    /// <summary>
    /// Gets the slot keys to resolve.
    /// </summary>
    public IReadOnlyList<string> SlotKeys { get; }

    /// <summary>
    /// Gets all configuration feeds targeting slots on this snapshot.
    /// </summary>
    public IReadOnlyList<SlotFeed> Feeds { get; }
}
