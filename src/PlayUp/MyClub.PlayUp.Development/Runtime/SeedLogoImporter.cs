// -----------------------------------------------------------------------
// <copyright file="SeedLogoImporter.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Collections.Concurrent;
using MyClub.Media.Application;
using MyClub.Media.Domain;
using MyClub.PlayUp.Domain.Competitions;

namespace MyClub.PlayUp.Development.Runtime;

/// <summary>
/// Imports Development seed logo assets into Media once per normalized path (CdF/L1 dedup).
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="SeedLogoImporter"/> class.
/// </remarks>
/// <param name="media">Media application service.</param>
public sealed class SeedLogoImporter(MediaService media)
{
    private static readonly string AssetsRoot = Path.Combine(
        AppContext.BaseDirectory,
        "Assets",
        "seed-logos");

    private readonly ConcurrentDictionary<string, LogoMediaId> _cache =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly MediaService _media = media ?? throw new ArgumentNullException(nameof(media));

    /// <summary>
    /// Returns an existing Media id for the asset path, or creates one from the on-disk PNG.
    /// </summary>
    /// <param name="logoAsset">Relative asset path (e.g. <c>teams/as-navadard.png</c>), or null.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Typed logo Media id, or null when <paramref name="logoAsset" /> is null/empty.</returns>
    public async Task<LogoMediaId?> GetOrImportAsync(
        string? logoAsset,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(logoAsset))
        {
            return null;
        }

        var key = Normalize(logoAsset);
        if (_cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var fullPath = ResolveAsset(key);

        await using var stream = File.OpenRead(fullPath);
        var metadata = await _media
            .CreateAsync(
                stream,
                MediaContentTypes.Png,
                stream.Length,
                Path.GetFileName(fullPath),
                cancellationToken)
            .ConfigureAwait(false);

        var id = new LogoMediaId(metadata.Id);
        return _cache.GetOrAdd(key, id);
    }

    private static string ResolveAsset(string key)
    {
        var local = SeedDataDirectory.Current is { } directory
            ? SeedDataDirectory.TryResolveFile(Path.Combine(directory, "logos"), key)
            : null;
        return local
               ?? SeedDataDirectory.TryResolveFile(AssetsRoot, key)
               ?? throw new InvalidOperationException(
                   $"Seed logo asset '{key}' was not found under '{AssetsRoot}' or the local seed data folder.");
    }

    private static string Normalize(string logoAsset) =>
        logoAsset.Replace('\\', '/').Trim().TrimStart('/');
}
