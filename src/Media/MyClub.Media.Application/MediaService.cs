// -----------------------------------------------------------------------
// <copyright file="MediaService.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.Media.Application.Abstractions;
using MyClub.Media.Domain;

namespace MyClub.Media.Application;

/// <summary>
/// Orchestrates Media metadata persistence and binary storage.
/// </summary>
/// <remarks>
/// Upload order: validate → create aggregate → read the payload → check content signature and image
/// dimensions → save bytes → save metadata;
/// on metadata failure after a successful storage write, the use case deletes the orphan file.
/// Delete order: load → remove metadata + save → delete file (missing file = success;
/// filesystem failure after metadata commit = operational error).
/// </remarks>
public sealed class MediaService(
    IMediaRepository repository,
    IMediaStorage storage,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <summary>
    /// Creates a Media item from an uploaded payload.
    /// </summary>
    /// <param name="content">Payload stream.</param>
    /// <param name="contentType">Declared content type.</param>
    /// <param name="byteSize">Declared payload size.</param>
    /// <param name="originalName">Optional original file name.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Persisted metadata.</returns>
    public async Task<MediaMetadataDto> CreateAsync(
        Stream content,
        string contentType,
        long byteSize,
        string? originalName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        var media = MediaItem.Create(
            contentType,
            byteSize,
            originalName,
            _timeProvider.GetUtcNow());

        var payload = await ReadPayloadAsync(content, byteSize, cancellationToken).ConfigureAwait(false);
        await using (payload)
        {
            EnsureContentAllowed(media.ContentType, payload.GetBuffer().AsSpan(0, (int)payload.Length));
            payload.Position = 0;

            await storage
                .Save(media.StorageKey, payload, cancellationToken)
                .ConfigureAwait(false);

            try
            {
                repository.Add(media);
                await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                try
                {
                    await storage.Delete(media.StorageKey, CancellationToken.None).ConfigureAwait(false);
                }
                catch
                {
                    // Best-effort cleanup; rethrow the original persistence failure.
                }

                throw;
            }
        }

        return ToDto(media);
    }

    /// <summary>
    /// Loads Media metadata by identity.
    /// </summary>
    /// <param name="id">Media identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Metadata DTO.</returns>
    public async Task<MediaMetadataDto> GetMetadataAsync(MediaId id, CancellationToken cancellationToken = default)
    {
        var media = await repository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
                    ?? throw new ApplicationFailureException(
                        $"Media '{id}' was not found.",
                        MediaApplicationErrorCodes.MediaNotFound);

        return ToDto(media);
    }

    /// <summary>
    /// Tells whether a Media item exists.
    /// </summary>
    /// <param name="id">Media identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><see langword="true" /> when the media exists.</returns>
    public Task<bool> ExistsAsync(MediaId id, CancellationToken cancellationToken = default) =>
        repository.ExistsAsync(id, cancellationToken);

    /// <summary>
    /// Opens Media binary content by identity.
    /// </summary>
    /// <param name="id">Media identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Opened content (caller disposes the stream).</returns>
    public async Task<MediaContentResult> OpenContentAsync(MediaId id, CancellationToken cancellationToken = default)
    {
        var media = await repository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
                    ?? throw new ApplicationFailureException(
                        $"Media '{id}' was not found.",
                        MediaApplicationErrorCodes.MediaNotFound);

        try
        {
            var stream = await storage
                .OpenRead(media.StorageKey, cancellationToken)
                .ConfigureAwait(false);

            return new MediaContentResult(stream, media.ContentType, media.ByteSize, media.OriginalName);
        }
        catch (FileNotFoundException exception)
        {
            throw new ApplicationFailureException(
                $"Media '{id}' content is unavailable.",
                MediaApplicationErrorCodes.ContentUnavailable,
                exception);
        }
    }

    /// <summary>
    /// Deletes Media metadata then binary content.
    /// </summary>
    /// <param name="id">Media identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when deletion succeeds.</returns>
    public async Task DeleteAsync(MediaId id, CancellationToken cancellationToken = default)
    {
        var media = await repository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
                    ?? throw new ApplicationFailureException(
                        $"Media '{id}' was not found.",
                        MediaApplicationErrorCodes.MediaNotFound);

        var storageKey = media.StorageKey;
        repository.Remove(media);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            _ = await storage.Delete(storageKey, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new ApplicationFailureException(
                $"Media '{id}' metadata was deleted but the stored file could not be removed.",
                MediaApplicationErrorCodes.StorageDeleteFailed,
                exception);
        }
    }

    private static MediaMetadataDto ToDto(MediaItem media) =>
        new(media.Id.Value, media.ContentType, media.ByteSize, media.OriginalName, media.CreatedAt);

    // The declared size is the caller's claim, so the bytes actually read are bounded too.
    private static async Task<MemoryStream> ReadPayloadAsync(
        Stream content,
        long declaredSize,
        CancellationToken cancellationToken)
    {
        var payload = new MemoryStream((int)declaredSize);
        var buffer = new byte[81920];
        int read;

        while ((read = await content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            MediaPolicies.EnsureByteSizeAllowed(payload.Length + read);
            await payload.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        return payload;
    }

    private static void EnsureContentAllowed(string contentType, ReadOnlySpan<byte> payload)
    {
        if (!MediaContentSignature.Matches(contentType, payload))
        {
            throw new DomainException(
                "Uploaded content does not match the declared content type.",
                MediaErrorCodes.ContentTypeMismatch);
        }

        if (!MediaImageDimensions.TryRead(contentType, payload, out var width, out var height))
        {
            throw new DomainException(
                "Image dimensions cannot be read from the uploaded content.",
                MediaErrorCodes.ImageDimensionsUnreadable);
        }

        MediaPolicies.EnsureImageDimensionsAllowed(width, height);
    }
}
