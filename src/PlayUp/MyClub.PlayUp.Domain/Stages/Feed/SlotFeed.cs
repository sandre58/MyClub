// -----------------------------------------------------------------------
// <copyright file="SlotFeed.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// One configuration feed targeting a slot in a <see cref="SlotFeedSnapshot"/>.
/// </summary>
public sealed record SlotFeed
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SlotFeed"/> class.
    /// </summary>
    /// <param name="slotKey">Target slot key.</param>
    /// <param name="source">Feed source identity.</param>
    public SlotFeed(SlotKey slotKey, FeedSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        SlotKey = global::MyClub.PlayUp.Domain.Stages.SlotKey.Create(slotKey.Value);
        Source = source;
    }

    /// <summary>
    /// Gets the normalized target slot key.
    /// </summary>
    public SlotKey SlotKey { get; }

    /// <summary>
    /// Gets the feed source.
    /// </summary>
    public FeedSource Source { get; }
}
