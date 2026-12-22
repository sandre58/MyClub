// -----------------------------------------------------------------------
// <copyright file="DrawFeedSource.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Snapshot row: a Slot is fed by a published Draw Slot resolution
/// (Draw → SlotResolution → DrawFeedSource → WhoFeeds).
/// </summary>
public sealed record DrawFeedSource : FeedSource
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DrawFeedSource"/> class.
    /// </summary>
    /// <param name="drawId">Published draw identity.</param>
    public DrawFeedSource(DrawId drawId) => DrawId = drawId;

    /// <inheritdoc />
    public override FeedKind Kind => FeedKind.Draw;

    /// <summary>
    /// Gets the published draw identity.
    /// </summary>
    public DrawId DrawId { get; }
}
