// -----------------------------------------------------------------------
// <copyright file="MediaServiceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using Moq;
using MyClub.Media.Application.Abstractions;
using MyClub.Media.Application.Media;
using MyClub.Media.Domain;
using Xunit;

namespace MyClub.Media.Application.Tests;

public sealed class MediaServiceTests
{
    private static readonly byte[] Png1X1 = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    [SuppressMessage("ReSharper", "AccessToDisposedClosure", Justification = "Test")]
    [SuppressMessage(
        "Reliability",
        "CA2025:Do not pass 'IDisposable' instances into unawaited tasks",
        Justification = "Test")]
    [Fact]
    public async Task CreateAsync_WhenRepositoryFails_DeletesStoredFileAsync()
    {
        var repository = new Mock<IMediaRepository>(MockBehavior.Strict);
        var storage = new Mock<IMediaStorage>(MockBehavior.Strict);
        string? savedKey = null;

        storage
            .Setup(candidate => candidate.SaveAsync(
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, Stream, CancellationToken>((key, _, _) => savedKey = key)
            .Returns(Task.CompletedTask);

        repository.Setup(candidate => candidate.Add(It.IsAny<MediaItem>()));
        repository
            .Setup(candidate => candidate.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("db down"));

        storage
            .Setup(candidate => candidate.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new MediaService(repository.Object, storage.Object);
        await using var stream = new MemoryStream(Png1X1);

        var act = () => service.CreateAsync(stream, MediaContentTypes.Png, Png1X1.Length, "a.png");

        await act.Should().ThrowAsync<InvalidOperationException>();
        savedKey.Should().NotBeNullOrWhiteSpace();
        storage.Verify(
            candidate => candidate.DeleteAsync(savedKey, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [SuppressMessage("ReSharper", "AccessToDisposedClosure", Justification = "Test")]
    [SuppressMessage(
        "Reliability",
        "CA2025:Do not pass 'IDisposable' instances into unawaited tasks",
        Justification = "Test")]
    [Fact]
    public async Task CreateAsync_WhenSignatureDoesNotMatch_ThrowsWithoutPersistingAsync()
    {
        var repository = new Mock<IMediaRepository>(MockBehavior.Strict);
        var storage = new Mock<IMediaStorage>(MockBehavior.Strict);
        var service = new MediaService(repository.Object, storage.Object);
        await using var stream = new MemoryStream([.. "<html>not-an-image</html>"u8]);

        var act = () => service.CreateAsync(stream, MediaContentTypes.Png, stream.Length, "a.png");

        (await act.Should().ThrowAsync<DomainException>())
            .Which.Code.Should().Be(MediaErrorCodes.ContentTypeMismatch);
        storage.Verify(
            candidate => candidate.SaveAsync(
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
        repository.Verify(candidate => candidate.Add(It.IsAny<MediaItem>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_DatesTheMediaFromTheTimeProviderAsync()
    {
        var now = new DateTimeOffset(2026, 3, 14, 9, 26, 53, TimeSpan.Zero);
        var timeProvider = new Mock<TimeProvider>();
        timeProvider.Setup(candidate => candidate.GetUtcNow()).Returns(now);
        var service = new MediaService(
            new Mock<IMediaRepository>().Object,
            new Mock<IMediaStorage>().Object,
            timeProvider.Object);
        await using var stream = new MemoryStream(Png1X1);

        var metadata = await service.CreateAsync(stream, MediaContentTypes.Png, Png1X1.Length, "a.png");

        metadata.CreatedAt.Should().Be(now);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExistsAsync_ReturnsTheRepositoryAnswerAsync(bool exists)
    {
        var id = new MediaId(Guid.NewGuid());
        var repository = new Mock<IMediaRepository>(MockBehavior.Strict);
        repository
            .Setup(candidate => candidate.ExistsAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(exists);
        var service = new MediaService(repository.Object, new Mock<IMediaStorage>(MockBehavior.Strict).Object);

        var result = await service.ExistsAsync(id);

        result.Should().Be(exists);
    }

    [Fact]
    public async Task CreateAsync_WhenStreamCannotSeek_StoresTheFullPayloadAsync()
    {
        var png = Png1X1;
        byte[]? stored = null;
        var repository = new Mock<IMediaRepository>();
        var storage = new Mock<IMediaStorage>();
        storage
            .Setup(candidate => candidate.SaveAsync(
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<CancellationToken>()))
            .Returns<string, Stream, CancellationToken>(async (_, content, _) =>
            {
                await using var buffer = new MemoryStream();
                await content.CopyToAsync(buffer, CancellationToken.None);
                stored = buffer.ToArray();
            });
        repository.Setup(candidate => candidate.Add(It.IsAny<MediaItem>()));
        repository
            .Setup(candidate => candidate.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var service = new MediaService(repository.Object, storage.Object);
        await using var stream = new NonSeekableStream(png);

        var metadata = await service.CreateAsync(stream, MediaContentTypes.Png, png.Length, "a.png");

        metadata.ByteSize.Should().Be(png.Length);
        stored.Should().Equal(png);
    }

    [Theory]
    [InlineData(4097, 1, MediaErrorCodes.ImageDimensionsTooLarge)]
    [InlineData(1, 30000, MediaErrorCodes.ImageDimensionsTooLarge)]
    [InlineData(0, 1, MediaErrorCodes.ImageDimensionsUnreadable)]
    public async Task CreateAsync_WhenDimensionsAreRefused_ThrowsWithoutPersistingAsync(int width, int height, string code)
    {
        var repository = new Mock<IMediaRepository>(MockBehavior.Strict);
        var storage = new Mock<IMediaStorage>(MockBehavior.Strict);
        var service = new MediaService(repository.Object, storage.Object);
        var png = Png1X1.ToArray();
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), height);

        var act = async () =>
        {
            await using var stream = new MemoryStream(png);
            await service.CreateAsync(stream, MediaContentTypes.Png, png.Length, "a.png");
        };

        (await act.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be(code);
    }

    [Fact]
    public async Task CreateAsync_WhenStreamIsLongerThanDeclared_ThrowsPayloadTooLargeAsync()
    {
        var repository = new Mock<IMediaRepository>(MockBehavior.Strict);
        var storage = new Mock<IMediaStorage>(MockBehavior.Strict);
        var service = new MediaService(repository.Object, storage.Object);

        var act = async () =>
        {
            await using var stream = new MemoryStream(new byte[MediaPolicies.MaxByteSize + 1]);
            await service.CreateAsync(stream, MediaContentTypes.Png, 8, "a.png");
        };

        (await act.Should().ThrowAsync<DomainException>())
            .Which.Code.Should().Be(MediaErrorCodes.PayloadTooLarge);
    }

    [Fact]
    public async Task DeleteAsync_RemovesMetadataBeforeFileAsync()
    {
        var media = MediaItem.Create(MediaContentTypes.Webp, 8, "x.webp", DateTimeOffset.UtcNow);
        var repository = new Mock<IMediaRepository>(MockBehavior.Strict);
        var storage = new Mock<IMediaStorage>(MockBehavior.Strict);
        var sequence = new MockSequence();

        repository
            .InSequence(sequence)
            .Setup(candidate => candidate.GetByIdAsync(media.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(media);
        repository.InSequence(sequence).Setup(candidate => candidate.Remove(media));
        repository
            .InSequence(sequence)
            .Setup(candidate => candidate.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        storage
            .InSequence(sequence)
            .Setup(candidate => candidate.DeleteAsync(media.StorageKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new MediaService(repository.Object, storage.Object);

        await service.DeleteAsync(media.Id);

        repository.VerifyAll();
        storage.VerifyAll();
    }

    [Fact]
    public async Task DeleteAsync_WhenStorageFails_ThrowsStorageDeleteFailedAsync()
    {
        var media = MediaItem.Create(MediaContentTypes.Webp, 8, "x.webp", DateTimeOffset.UtcNow);
        var repository = new Mock<IMediaRepository>();
        var storage = new Mock<IMediaStorage>();
        repository
            .Setup(candidate => candidate.GetByIdAsync(media.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(media);
        storage
            .Setup(candidate => candidate.DeleteAsync(media.StorageKey, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("disk failure"));

        var service = new MediaService(repository.Object, storage.Object);

        var act = () => service.DeleteAsync(media.Id);

        (await act.Should().ThrowAsync<ApplicationFailureException>())
            .Which.Code.Should().Be(MediaApplicationErrorCodes.StorageDeleteFailed);
    }

    [Fact]
    public async Task GetMetadataAsync_WhenMissing_ThrowsNotFoundAsync()
    {
        var repository = new Mock<IMediaRepository>();
        var storage = new Mock<IMediaStorage>();
        repository
            .Setup(candidate => candidate.GetByIdAsync(It.IsAny<MediaId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((MediaItem?)null);

        var service = new MediaService(repository.Object, storage.Object);

        var act = () => service.GetMetadataAsync(MediaId.New());

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(MediaApplicationErrorCodes.MediaNotFound);
    }

    private sealed class NonSeekableStream(byte[] payload) : Stream
    {
        private readonly MemoryStream _inner = new(payload);

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => _inner.Length;

        public override long Position
        {
            get => _inner.Position;
            set => throw new NotSupportedException();
        }

        public override void Flush() => _inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
