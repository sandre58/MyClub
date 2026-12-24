// -----------------------------------------------------------------------
// <copyright file="MediaService.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.Media.Application.Abstractions;
using MyClub.Media.Domain;

namespace MyClub.Media.Application.Media;

/// <summary>
/// Orchestrates Media metadata persistence and binary storage.
/// </summary>
/// <remarks>
/// Upload order: validate → create aggregate → check content signature → save bytes → save metadata;
/// on metadata failure after a successful storage write, the use case deletes the orphan file.
/// Delete order: load → remove metadata + save → delete file (missing file = success;
/// filesystem failure after metadata commit = operational error).
/// </remarks>
public sealed class MediaService(IMediaRepository repository, IMediaStorage storage)
{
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
            DateTimeOffset.UtcNow);

        var payload = await EnsureContentMatchesDeclaredTypeAsync(
                content,
                media.ContentType,
                cancellationToken)
            .ConfigureAwait(false);

        await storage
            .SaveAsync(media.StorageKey, payload, media.ContentType, cancellationToken)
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
                await storage.DeleteAsync(media.StorageKey, CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
                // Best-effort cleanup; rethrow the original persistence failure.
            }

            throw;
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
                .OpenReadAsync(media.StorageKey, cancellationToken)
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
            _ = await storage.DeleteAsync(storageKey, cancellationToken).ConfigureAwait(false);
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

    private static async Task<Stream> EnsureContentMatchesDeclaredTypeAsync(
        Stream content,
        string contentType,
        CancellationToken cancellationToken)
    {
        var header = new byte[MediaContentSignature.HeaderLength];
        var origin = content.CanSeek ? content.Position : 0;
        var read = await ReadHeaderAsync(content, header, cancellationToken).ConfigureAwait(false);

        if (!MediaContentSignature.Matches(contentType, header.AsSpan(0, read)))
        {
            throw new DomainException(
                "Uploaded content does not match the declared content type.",
                MediaErrorCodes.ContentTypeMismatch);
        }

        if (content.CanSeek)
        {
            content.Position = origin;
            return content;
        }

        return new PrefixReadStream(header, read, content);
    }

    private static async Task<int> ReadHeaderAsync(
        Stream content,
        byte[] header,
        CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < header.Length)
        {
            var read = await content
                .ReadAsync(header.AsMemory(total, header.Length - total), cancellationToken)
                .ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        return total;
    }

    /// <summary>
    /// Replays a probed header, then continues with the original unread remainder.
    /// </summary>
    private sealed class PrefixReadStream(byte[] prefix, int prefixLength, Stream inner) : Stream
    {
        private int _prefixPosition;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            ArgumentNullException.ThrowIfNull(buffer);
            ArgumentOutOfRangeException.ThrowIfNegative(offset);
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            if (buffer.Length - offset < count)
            {
                throw new ArgumentException("The sum of offset and count is larger than the buffer length.");
            }

            return Read(buffer.AsSpan(offset, count));
        }

        public override int Read(Span<byte> buffer)
        {
            var copied = CopyPrefix(buffer);
            return copied == buffer.Length ? copied : copied + inner.Read(buffer[copied..]);
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            var copied = CopyPrefix(buffer.Span);
            if (copied == buffer.Length)
            {
                return copied;
            }

            return copied + await inner.ReadAsync(buffer[copied..], cancellationToken).ConfigureAwait(false);
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        private int CopyPrefix(Span<byte> destination)
        {
            var remaining = prefixLength - _prefixPosition;
            if (remaining <= 0 || destination.Length == 0)
            {
                return 0;
            }

            var toCopy = Math.Min(remaining, destination.Length);
            prefix.AsSpan(_prefixPosition, toCopy).CopyTo(destination);
            _prefixPosition += toCopy;
            return toCopy;
        }
    }
}
