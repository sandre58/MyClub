// -----------------------------------------------------------------------
// <copyright file="LocalFileMediaStorageTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using MyClub.Media.Domain;
using MyClub.Media.Infrastructure.Storage;
using Xunit;

namespace MyClub.Media.Infrastructure.Tests;

public sealed class LocalFileMediaStorageTests
{
    [Fact]
    public async Task SaveOpenDelete_RoundTripsBytesAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "myclub-media-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var storage = new LocalFileMediaStorage(root);
            var key = $"{Guid.CreateVersion7():N}.png";
            var payload = new byte[] { 0x89, 0x50, 0x4E, 0x47 };

            await using (var input = new MemoryStream(payload))
            {
                await storage.SaveAsync(key, input, MediaContentTypes.Png);
            }

            await using (var output = await storage.OpenReadAsync(key))
            {
                await using var buffer = new MemoryStream();
                await output.CopyToAsync(buffer);
                buffer.ToArray().Should().Equal(payload);
            }

            (await storage.DeleteAsync(key)).Should().BeTrue();
            (await storage.DeleteAsync(key)).Should().BeFalse();
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Fact]
    [SuppressMessage("ReSharper", "AccessToDisposedClosure", Justification = "Test")]
    [SuppressMessage(
        "Reliability",
        "CA2025:Do not pass 'IDisposable' instances into unawaited tasks",
        Justification = "Test")]
    public async Task Save_RejectsPathTraversalKeyAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "myclub-media-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var storage = new LocalFileMediaStorage(root);
            await using var input = new MemoryStream([1, 2, 3]);

            var act = () => storage.SaveAsync("../escape.png", input, MediaContentTypes.Png);

            await act.Should().ThrowAsync<ArgumentException>();
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Fact]
    [SuppressMessage("ReSharper", "AccessToDisposedClosure", Justification = "Test")]
    [SuppressMessage(
        "Reliability",
        "CA2025:Do not pass 'IDisposable' instances into unawaited tasks",
        Justification = "Test")]
    public async Task Save_WhenCopyFails_RemovesPartialFileAndRethrowsAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "myclub-media-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var storage = new LocalFileMediaStorage(root);
            var key = $"{Guid.CreateVersion7():N}.png";
            var path = Path.Combine(root, key);
            await using var input = new FailingAfterBytesStream([1, 2, 3, 4, 5], failAfterBytesRead: 2);

            var act = () => storage.SaveAsync(key, input, MediaContentTypes.Png);

            await act.Should().ThrowAsync<IOException>();
            File.Exists(path).Should().BeFalse("a failed upload must not leave a partial file on disk");
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Fact]
    [SuppressMessage("ReSharper", "AccessToDisposedClosure", Justification = "Test")]
    [SuppressMessage(
        "Reliability",
        "CA2025:Do not pass 'IDisposable' instances into unawaited tasks",
        Justification = "Test")]
    public async Task Save_WhenCancelled_RemovesPartialFileAndRethrowsAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "myclub-media-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var storage = new LocalFileMediaStorage(root);
            var key = $"{Guid.CreateVersion7():N}.png";
            var path = Path.Combine(root, key);
            using var cts = new CancellationTokenSource();
            await using var input = new CancellableAfterBytesStream(
                [1, 2, 3, 4, 5, 6, 7, 8],
                cancelAfterBytesRead: 3,
                cancellationTokenSource: cts);

            var act = () => storage.SaveAsync(key, input, MediaContentTypes.Png, cts.Token);

            await act.Should().ThrowAsync<OperationCanceledException>();
            File.Exists(path).Should().BeFalse("a cancelled upload must not leave a partial file on disk");
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    private sealed class FailingAfterBytesStream(byte[] payload, int failAfterBytesRead) : MemoryStream(payload)
    {
        private int _bytesRead;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_bytesRead >= failAfterBytesRead)
            {
                throw new IOException("Simulated copy failure.");
            }

            var read = await base.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            _bytesRead += read;
            return read;
        }
    }

    private sealed class CancellableAfterBytesStream(
        byte[] payload,
        int cancelAfterBytesRead,
        CancellationTokenSource cancellationTokenSource) : MemoryStream(payload)
    {
        private int _bytesRead;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_bytesRead >= cancelAfterBytesRead)
            {
                await cancellationTokenSource.CancelAsync().ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
            }

            var read = await base.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            _bytesRead += read;
            return read;
        }
    }
}
