// -----------------------------------------------------------------------
// <copyright file="MediaStorageRootGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Host.Hosting;

/// <summary>
/// Production requires a fully qualified media folder: a relative one depends on the folder the Host is started
/// from, which can be the installation that an update replaces.
/// </summary>
internal static class MediaStorageRootGuard
{
    internal const string StorageRootConfigKey = "Media:StorageRoot";

    public static void Check(IHostEnvironment environment, IConfiguration configuration)
    {
        if (!environment.IsProduction())
        {
            return;
        }

        var storageRoot = configuration[StorageRootConfigKey];
        if (string.IsNullOrWhiteSpace(storageRoot) || !Path.IsPathFullyQualified(storageRoot))
        {
            throw new InvalidOperationException(
                $"'{StorageRootConfigKey}' must be a full path in Production, outside the installation folder. "
                + $"Configured value: '{storageRoot}'. See docs/guides/publishing.md.");
        }
    }
}
