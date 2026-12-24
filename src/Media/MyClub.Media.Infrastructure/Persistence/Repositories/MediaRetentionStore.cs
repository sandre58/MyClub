// -----------------------------------------------------------------------
// <copyright file="MediaRetentionStore.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using MyClub.Media.Application.Abstractions;
using MyClub.Media.Domain;
using MyClub.Media.Infrastructure.Persistence.Configurations;

namespace MyClub.Media.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core retention store. Every write is a single statement, so PostgreSQL serializes a claim and a
/// deletion of the same row and rechecks the deletion condition after the claim.
/// </summary>
internal sealed class MediaRetentionStore(MediaDbContext context) : IMediaRetentionStore
{
    /// <inheritdoc />
    public async Task<bool> ClaimAsync(MediaId id, CancellationToken cancellationToken = default) =>
        await context.Set<MediaItem>()
            .Where(media => media.Id == id)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    media => EF.Property<DateTimeOffset?>(media, MediaConfiguration.UnreferencedSince),
                    (DateTimeOffset?)null),
                cancellationToken)
            .ConfigureAwait(false) > 0;

    /// <inheritdoc />
    public async Task MarkAsync(
        IReadOnlyCollection<MediaId> referenced,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(referenced);
        var ids = referenced.ToArray();

        await context.Set<MediaItem>()
            .Where(media => ids.Contains(media.Id)
                            && EF.Property<DateTimeOffset?>(media, MediaConfiguration.UnreferencedSince) != null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    media => EF.Property<DateTimeOffset?>(media, MediaConfiguration.UnreferencedSince),
                    (DateTimeOffset?)null),
                cancellationToken)
            .ConfigureAwait(false);

        await context.Set<MediaItem>()
            .Where(media => !ids.Contains(media.Id)
                            && EF.Property<DateTimeOffset?>(media, MediaConfiguration.UnreferencedSince) == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    media => EF.Property<DateTimeOffset?>(media, MediaConfiguration.UnreferencedSince),
                    (DateTimeOffset?)now),
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ExpiredMedia>> ListExpiredAsync(
        DateTimeOffset cutoff,
        CancellationToken cancellationToken = default) =>
        await context.Set<MediaItem>()
            .Where(media => EF.Property<DateTimeOffset?>(media, MediaConfiguration.UnreferencedSince) <= cutoff)
            .Select(media => new ExpiredMedia(media.Id, media.StorageKey))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<bool> DeleteIfExpiredAsync(
        MediaId id,
        DateTimeOffset cutoff,
        CancellationToken cancellationToken = default) =>
        await context.Set<MediaItem>()
            .Where(media => media.Id == id
                            && EF.Property<DateTimeOffset?>(media, MediaConfiguration.UnreferencedSince) <= cutoff)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false) > 0;

    /// <inheritdoc />
    public async Task<IReadOnlyCollection<string>> ListStorageKeysAsync(CancellationToken cancellationToken = default) =>
        await context.Set<MediaItem>()
            .Select(media => media.StorageKey)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}
