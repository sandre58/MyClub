// -----------------------------------------------------------------------
// <copyright file="DevMediaStorageGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.Media.Domain;

namespace MyClub.PlayUp.DevRunner;

/// <summary>
/// Structural safety checks before destructive operations on the Media storage folder.
/// </summary>
internal static class DevMediaStorageGuard
{
    /// <summary>Files the operating system drops into folders; ignored and left in place.</summary>
    private static readonly HashSet<string> SystemFileNames =
        new(StringComparer.OrdinalIgnoreCase) { ".DS_Store", "Thumbs.db", "desktop.ini" };

    /// <summary>
    /// Lists the Media files of a storage folder, refusing a folder that holds anything else.
    /// </summary>
    /// <param name="root">Existing Media storage folder.</param>
    /// <returns>Full paths of the files Media created.</returns>
    public static IReadOnlyList<string> ListMediaFiles(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);

        var files = new List<string>();
        foreach (var entry in Directory.EnumerateFileSystemEntries(root))
        {
            var name = Path.GetFileName(entry);
            var isFile = !Directory.Exists(entry);
            if (isFile && SystemFileNames.Contains(name))
            {
                continue;
            }

            if (!isFile || !MediaItem.IsStorageKey(name))
            {
                throw new InvalidOperationException(
                    $"Workspace reset refused: '{root}' is not a Media storage folder, it contains '{name}'. Check 'Media:StorageRoot'.");
            }

            files.Add(entry);
        }

        return files;
    }
}
