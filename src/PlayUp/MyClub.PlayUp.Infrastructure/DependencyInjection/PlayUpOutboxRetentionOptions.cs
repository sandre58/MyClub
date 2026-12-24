// -----------------------------------------------------------------------
// <copyright file="PlayUpOutboxRetentionOptions.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Infrastructure.DependencyInjection;

/// <summary>
/// Outbox retention settings. <see cref="ConsumerWatermark"/> stays unset until a consumer exists.
/// </summary>
public sealed class PlayUpOutboxRetentionOptions
{
    /// <summary>
    /// Configuration section key.
    /// </summary>
    public const string ConfigKey = "PlayUp:Outbox";

    /// <summary>
    /// Gets or sets the retention window in days.
    /// </summary>
    public int RetentionDays { get; set; } = 30;

    /// <summary>
    /// Gets or sets the purge interval.
    /// </summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(24);

    /// <summary>
    /// Gets or sets the maximum rows deleted per batch.
    /// </summary>
    public int BatchSize { get; set; } = 1000;

    /// <summary>
    /// Gets or sets the optional consumer watermark (last contiguous processed position). When set, unprocessed rows with a greater position are kept.
    /// </summary>
    /// <remarks>
    /// Must use the same contiguous frontier as <c>OutboxConsumerReadingRule</c> (processed rows and permanently
    /// skipped IDENTITY or purged gaps). Purge may remove unprocessed rows at or below this position when they are
    /// older than <see cref="RetentionDays"/>.
    /// </remarks>
    public long? ConsumerWatermark { get; set; }

    /// <summary>
    /// Validates option values.
    /// </summary>
    public void Validate()
    {
        if (RetentionDays <= 0)
        {
            throw new InvalidOperationException("Outbox retention days must be greater than zero.");
        }

        if (Interval <= TimeSpan.Zero)
        {
            throw new InvalidOperationException("Outbox purge interval must be greater than zero.");
        }

        if (BatchSize <= 0)
        {
            throw new InvalidOperationException("Outbox purge batch size must be greater than zero.");
        }
    }
}
