// -----------------------------------------------------------------------
// <copyright file="FeedSource.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Configuration identity for a single feed contributing to <see cref="SlotFeedResolver"/> (not persisted).
/// </summary>
public abstract record FeedSource
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FeedSource"/> class.
    /// </summary>
    private protected FeedSource()
    {
    }

    /// <summary>
    /// Gets the feed kind.
    /// </summary>
    public abstract FeedKind Kind { get; }
}
