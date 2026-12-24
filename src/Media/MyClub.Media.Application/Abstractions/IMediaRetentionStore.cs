// -----------------------------------------------------------------------
// <copyright file="IMediaRetentionStore.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.Media.Domain;

namespace MyClub.Media.Application.Abstractions;

/// <summary>
/// Persistence port for the retention of unreferenced media. Each operation is applied immediately.
/// </summary>
/// <remarks>
/// A media carries the time since which no product data references it. <see cref="ClaimAsync"/> and
/// <see cref="DeleteIfExpiredAsync"/> must be atomic with each other: either the claim keeps the media,
/// or the deletion wins and the claim reports that the media does not exist.
/// </remarks>
public interface IMediaRetentionStore
{
    /// <summary>
    /// Clears the unreferenced time of a media that is about to be referenced.
    /// </summary>
    /// <param name="id">Media identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><see langword="true" /> when the media exists.</returns>
    Task<bool> ClaimAsync(MediaId id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Clears the unreferenced time of referenced media and starts it for the other media that have none.
    /// </summary>
    /// <param name="referenced">Every media referenced by product data.</param>
    /// <param name="now">Time recorded on newly unreferenced media.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the marks are saved.</returns>
    Task MarkAsync(
        IReadOnlyCollection<MediaId> referenced,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the media unreferenced since the cutoff or before.
    /// </summary>
    /// <param name="cutoff">Latest unreferenced time to include.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The expired media.</returns>
    Task<IReadOnlyList<ExpiredMedia>> ListExpiredAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the metadata of a media only if it is still unreferenced since the cutoff or before.
    /// </summary>
    /// <param name="id">Media identity.</param>
    /// <param name="cutoff">Latest unreferenced time to delete.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><see langword="true" /> when the metadata was deleted.</returns>
    Task<bool> DeleteIfExpiredAsync(MediaId id, DateTimeOffset cutoff, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the storage keys of every media.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The storage keys.</returns>
    Task<IReadOnlyCollection<string>> ListStorageKeysAsync(CancellationToken cancellationToken = default);
}
