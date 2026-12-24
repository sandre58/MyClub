// -----------------------------------------------------------------------
// <copyright file="OutboxRetentionPurge.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Infrastructure.DependencyInjection;

namespace MyClub.PlayUp.Infrastructure.Persistence.Outbox;

/// <summary>
/// Deletes expired outbox rows in batches outside competition exclusive-write locks.
/// </summary>
public sealed class OutboxRetentionPurge(PlayUpDbContext context, PlayUpOutboxRetentionOptions options)
{
    /// <summary>
    /// Deletes rows older than the configured retention, in batches of <see cref="PlayUpOutboxRetentionOptions.BatchSize"/>.
    /// </summary>
    /// <param name="utcNow">The current UTC timestamp used to compute the cutoff.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The number of deleted rows.</returns>
    public async Task<int> PurgeExpiredAsync(DateTimeOffset utcNow, CancellationToken cancellationToken = default)
    {
        options.Validate();
        var cutoff = utcNow.AddDays(-options.RetentionDays);
        var deleted = 0;

        while (true)
        {
            var batch = await DeleteBatchAsync(cutoff, options.ConsumerWatermark, options.BatchSize, cancellationToken)
                .ConfigureAwait(false);
            deleted += batch;
            if (batch < options.BatchSize)
            {
                return deleted;
            }
        }
    }

    // Ordering by occurred_on first keeps the batch on ix_outbox_messages_occurred_on: ordering by position alone lets
    // PostgreSQL walk the primary key and filter, which reads every row when statistics overestimate expired rows.
    private Task<int> DeleteBatchAsync(
        DateTimeOffset cutoff,
        long? watermark,
        int batchSize,
        CancellationToken cancellationToken) =>
        watermark is { } value
            ? context.Database.ExecuteSqlAsync(
                $"""
                 DELETE FROM outbox_messages
                 WHERE position IN (
                     SELECT position
                     FROM outbox_messages
                     WHERE occurred_on < {cutoff}
                       AND (processed_at IS NOT NULL OR position <= {value})
                     ORDER BY occurred_on, position
                     LIMIT {batchSize}
                 )
                 """,
                cancellationToken)
            : context.Database.ExecuteSqlAsync(
                $"""
                 DELETE FROM outbox_messages
                 WHERE position IN (
                     SELECT position
                     FROM outbox_messages
                     WHERE occurred_on < {cutoff}
                     ORDER BY occurred_on, position
                     LIMIT {batchSize}
                 )
                 """,
                cancellationToken);
}
