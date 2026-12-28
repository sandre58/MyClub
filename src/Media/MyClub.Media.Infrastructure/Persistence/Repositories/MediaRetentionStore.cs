// -----------------------------------------------------------------------
// <copyright file="MediaRetentionStore.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using MyClub.Media.Application.Abstractions;
using MyClub.Media.Domain;

namespace MyClub.Media.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core retention store. Every write is a single statement, so PostgreSQL serializes a claim and a
/// deletion of the same row and rechecks the deletion condition after the claim.
/// </summary>
internal sealed class MediaRetentionStore(MediaDbContext context) : IMediaRetentionStore
{
    /// <inheritdoc />
    public async Task<bool> Claim(MediaId id, CancellationToken cancellationToken = default) =>
        await context.Database.ExecuteSqlAsync(
                $"""
                 UPDATE media.media_items
                 SET unreferenced_since = NULL
                 WHERE id = {id.Value}
                 """,
                cancellationToken)
            .ConfigureAwait(false) > 0;

    /// <inheritdoc />
    public async Task Mark(
        IReadOnlyCollection<MediaId> referenced,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(referenced);
        var ids = referenced.Select(media => media.Value).ToArray();

        if (ids.Length > 0)
        {
            await context.Database.ExecuteSqlAsync(
                    $"""
                     UPDATE media.media_items
                     SET unreferenced_since = NULL
                     WHERE unreferenced_since IS NOT NULL
                       AND id = ANY({ids})
                     """,
                    cancellationToken)
                .ConfigureAwait(false);

            await context.Database.ExecuteSqlAsync(
                    $"""
                     UPDATE media.media_items
                     SET unreferenced_since = {now}
                     WHERE unreferenced_since IS NULL
                       AND NOT (id = ANY({ids}))
                     """,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            await context.Database.ExecuteSqlAsync(
                    $"""
                     UPDATE media.media_items
                     SET unreferenced_since = {now}
                     WHERE unreferenced_since IS NULL
                     """,
                    cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ExpiredMedia>> ListExpiredAsync(
        DateTimeOffset cutoff,
        CancellationToken cancellationToken = default)
    {
        var rows = await context.Database
            .SqlQuery<ExpiredMediaRow>(
                $"""
                 SELECT id AS "Id", storage_key AS "StorageKey"
                 FROM media.media_items
                 WHERE unreferenced_since IS NOT NULL
                   AND unreferenced_since <= {cutoff}
                 """)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.Select(row => new ExpiredMedia(new MediaId(row.Id), row.StorageKey)).ToList();
    }

    /// <inheritdoc />
    public async Task<bool> DeleteIfExpired(
        MediaId id,
        DateTimeOffset cutoff,
        CancellationToken cancellationToken = default) =>
        await context.Database.ExecuteSqlAsync(
                $"""
                 DELETE FROM media.media_items
                 WHERE id = {id.Value}
                   AND unreferenced_since IS NOT NULL
                   AND unreferenced_since <= {cutoff}
                 """,
                cancellationToken)
            .ConfigureAwait(false) > 0;

    /// <inheritdoc />
    public async Task<IReadOnlyCollection<string>> ListStorageKeys(CancellationToken cancellationToken = default) =>
        await context.Set<MediaItem>()
            .Select(media => media.StorageKey)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    [SuppressMessage("ReSharper", "ClassNeverInstantiated.Local", Justification = "SQL projection")]
    private sealed record ExpiredMediaRow(Guid Id, string StorageKey);
}
