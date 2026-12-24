// -----------------------------------------------------------------------
// <copyright file="MediaRetentionService.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.Media.Application.Abstractions;
using MyClub.Media.Domain;

namespace MyClub.Media.Application;

/// <summary>
/// Deletes media that no product data references.
/// </summary>
/// <remarks>
/// Media does not know who references an item: the caller supplies the referenced identities, and claims a
/// media before it stores a new reference to it.
/// </remarks>
public sealed class MediaRetentionService(
    IMediaRetentionStore store,
    IMediaStorage storage,
    IMediaStorageInventory inventory,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <summary>
    /// Keeps a media that is about to be referenced: its retention delay starts over.
    /// </summary>
    /// <param name="id">Media identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><see langword="true" /> when the media exists.</returns>
    public Task<bool> ClaimAsync(MediaId id, CancellationToken cancellationToken = default) =>
        store.ClaimAsync(id, cancellationToken);

    /// <summary>
    /// Runs one purge pass.
    /// </summary>
    /// <param name="referenced">
    /// Every media referenced by product data. A partial set deletes media that are still used.
    /// </param>
    /// <param name="delay">How long a media stays unreferenced before it is deleted.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>What the pass deleted and could not delete.</returns>
    /// <remarks>
    /// Files without metadata are deleted once their last write is older than the delay, except when there
    /// is no metadata at all: an empty database next to a filled folder is more likely a configuration mistake.
    /// </remarks>
    public async Task<MediaPurgeResult> PurgeAsync(
        IReadOnlyCollection<MediaId> referenced,
        TimeSpan delay,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(referenced);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(delay, TimeSpan.Zero);

        var now = _timeProvider.GetUtcNow();
        var cutoff = now - delay;
        var deletedMedia = new List<Guid>();
        var deletedOrphans = new List<string>();
        var failures = new List<MediaPurgeFailure>();

        // Read before any deletion, so a file whose deletion fails below is not handled twice in this pass.
        var knownKeys = (await store.ListStorageKeysAsync(cancellationToken).ConfigureAwait(false))
            .ToHashSet(StringComparer.Ordinal);

        await store.MarkAsync(referenced, now, cancellationToken).ConfigureAwait(false);
        var expired = await store.ListExpiredAsync(cutoff, cancellationToken).ConfigureAwait(false);
        foreach (var media in expired)
        {
            // Metadata first: a failure in between leaves a file without metadata, never the reverse.
            if (await store.DeleteIfExpiredAsync(media.Id, cutoff, cancellationToken).ConfigureAwait(false))
            {
                deletedMedia.Add(media.Id.Value);
                _ = await TryDeleteFileAsync(media.StorageKey, failures, cancellationToken).ConfigureAwait(false);
            }
        }

        if (knownKeys.Count == 0)
        {
            return new MediaPurgeResult(deletedMedia, deletedOrphans, failures);
        }

        foreach (var file in inventory.ListFiles())
        {
            if (file.LastWrittenAt <= cutoff
                && !knownKeys.Contains(file.StorageKey)
                && MediaItem.IsStorageKey(file.StorageKey)
                && await TryDeleteFileAsync(file.StorageKey, failures, cancellationToken).ConfigureAwait(false))
            {
                deletedOrphans.Add(file.StorageKey);
            }
        }

        return new MediaPurgeResult(deletedMedia, deletedOrphans, failures);
    }

    private async Task<bool> TryDeleteFileAsync(
        string storageKey,
        List<MediaPurgeFailure> failures,
        CancellationToken cancellationToken)
    {
        try
        {
            return await storage.DeleteAsync(storageKey, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Reported to the caller; a later sweep of files without metadata retries it.
            failures.Add(new MediaPurgeFailure(storageKey, exception));
            return false;
        }
    }
}
