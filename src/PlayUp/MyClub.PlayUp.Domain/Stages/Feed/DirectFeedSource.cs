// -----------------------------------------------------------------------
// <copyright file="DirectFeedSource.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Snapshot entry for a direct assignment feed (configuration — not <see cref="Slot.EntryId"/>).
/// </summary>
public sealed record DirectFeedSource : FeedSource
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DirectFeedSource"/> class.
    /// </summary>
    /// <param name="configuredEntryId"><see cref="DirectAssignment.EntryId"/>.</param>
    public DirectFeedSource(EntryId configuredEntryId) => ConfiguredEntryId = configuredEntryId;

    /// <inheritdoc />
    public override FeedKind Kind => FeedKind.Direct;

    /// <summary>
    /// Gets the configured entry from the direct assignment.
    /// </summary>
    public EntryId ConfiguredEntryId { get; }
}
