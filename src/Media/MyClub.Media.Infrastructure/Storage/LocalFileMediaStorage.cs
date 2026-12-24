// -----------------------------------------------------------------------
// <copyright file="LocalFileMediaStorage.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.Media.Application.Abstractions;

namespace MyClub.Media.Infrastructure.Storage;

/// <summary>
/// Stores Media binaries on the local filesystem under a configured root directory.
/// </summary>
public sealed class LocalFileMediaStorage : IMediaStorage, IMediaStorageInventory
{
    private readonly string _storageRoot;

    /// <summary>
    /// Initializes a new instance of the <see cref="LocalFileMediaStorage"/> class.
    /// </summary>
    /// <param name="storageRoot">Absolute root directory for Media files.</param>
    public LocalFileMediaStorage(string storageRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageRoot);
        _storageRoot = Path.GetFullPath(storageRoot);
    }

    /// <inheritdoc />
    public async Task SaveAsync(string storageKey, Stream content, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        ArgumentNullException.ThrowIfNull(content);

        var path = ResolvePath(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        try
        {
            var file = new FileStream(
                path,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            await using (file.ConfigureAwait(false))
            {
                await content.CopyToAsync(file, cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            TryDeletePartialFile(path);
            throw;
        }
    }

    /// <inheritdoc />
    public Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        cancellationToken.ThrowIfCancellationRequested();

        var path = ResolvePath(storageKey);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Media file '{storageKey}' was not found.", path);
        }

        Stream stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        return Task.FromResult(stream);
    }

    /// <inheritdoc />
    public Task<bool> DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        cancellationToken.ThrowIfCancellationRequested();

        var path = ResolvePath(storageKey);
        if (!File.Exists(path))
        {
            return Task.FromResult(false);
        }

        File.Delete(path);
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public IReadOnlyList<StoredMediaFile> ListFiles()
    {
        var root = new DirectoryInfo(_storageRoot);
        return !root.Exists
            ? []
            : [.. root.EnumerateFiles().Select(file => new StoredMediaFile(file.Name, file.LastWriteTimeUtc))];
    }

    private static void TryDeletePartialFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best-effort cleanup; caller rethrows the original storage failure.
        }
    }

    private string ResolvePath(string storageKey)
    {
        // Keys are always generated as "{guid:N}.ext" — reject path traversal.
        if (storageKey.Contains("..", StringComparison.Ordinal)
            || storageKey.Contains('/', StringComparison.Ordinal)
            || storageKey.Contains('\\', StringComparison.Ordinal)
            || Path.IsPathRooted(storageKey))
        {
            throw new ArgumentException("Storage key must be a simple file name.", nameof(storageKey));
        }

        var fullPath = Path.GetFullPath(Path.Combine(_storageRoot, storageKey));
        return !fullPath.StartsWith(_storageRoot, StringComparison.OrdinalIgnoreCase)
            ? throw new ArgumentException("Storage key resolves outside the storage root.", nameof(storageKey))
            : fullPath;
    }
}
