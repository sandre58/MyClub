// -----------------------------------------------------------------------
// <copyright file="DevRunnerMediaStorageRoot.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.DevRunner.Setup;

namespace MyClub.PlayUp.DevRunner;

/// <summary>
/// Resolves <c>Media:StorageRoot</c> the same way as Play'Up Host (<see cref="HostContentRootPath"/> + relative path).
/// </summary>
internal static class DevRunnerMediaStorageRoot
{
    internal const string StorageRootConfigKey = "Media:StorageRoot";

    /// <summary>
    /// Resolves the configured media folder for DevRunner workspace reset and seed imports.
    /// </summary>
    /// <param name="configuration">DevRunner configuration.</param>
    /// <returns>Absolute path to the media storage root.</returns>
    public static string Resolve(Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var configured = configuration[StorageRootConfigKey];
        if (string.IsNullOrWhiteSpace(configured))
        {
            return Path.GetFullPath(Path.Combine(HostContentRootPath(), ".local", "media"));
        }

        if (Path.IsPathRooted(configured))
        {
            return Path.GetFullPath(configured);
        }

        return Path.GetFullPath(Path.Combine(HostContentRootPath(), configured));
    }

    /// <summary>
    /// Play'Up Host content root (same folder <c>dotnet run --project …Host</c> uses).
    /// </summary>
    /// <returns>Absolute path.</returns>
    public static string HostContentRootPath()
    {
        var repositoryRoot = SetupCommand.FindRepositoryRoot(AppContext.BaseDirectory);
        return Path.Combine(repositoryRoot, "src", "PlayUp", "MyClub.PlayUp.Host");
    }
}
