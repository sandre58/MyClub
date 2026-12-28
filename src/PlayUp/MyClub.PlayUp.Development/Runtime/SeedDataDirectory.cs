// -----------------------------------------------------------------------
// <copyright file="SeedDataDirectory.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Development.Runtime;

/// <summary>
/// Optional local seed data folder that overrides the embedded Development data.
/// </summary>
/// <remarks>
/// The folder is named by the <c>MYCLUB_DEV_SEED_DATA</c> environment variable and is never versioned.
/// It mirrors the embedded layout: <c>datasets/*.json</c> replaces datasets by key, <c>squads.json</c>
/// replaces the squad overlay, and <c>logos/</c> replaces logo files by their relative asset path.
/// Missing entries fall back to the embedded data.
/// </remarks>
public static class SeedDataDirectory
{
    /// <summary>Environment variable that names the local seed data folder.</summary>
    public const string EnvironmentVariable = "MYCLUB_DEV_SEED_DATA";

    private static readonly Lazy<string?> Resolved = new(Resolve);

    /// <summary>Gets the full path of the local seed data folder, or <see langword="null" /> when none is configured.</summary>
    /// <exception cref="InvalidOperationException">The variable names a folder that does not exist.</exception>
    public static string? Current => Resolved.Value;

    /// <summary>
    /// Returns the full path of a file under <paramref name="root" /> when it exists and stays inside that root.
    /// </summary>
    /// <param name="root">Folder that bounds the lookup.</param>
    /// <param name="relativePath">Relative path with <c>/</c> or <c>\</c> separators.</param>
    /// <returns>Full file path, or <see langword="null" /> when the file is missing or escapes the root.</returns>
    public static string? TryResolveFile(string root, string relativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);

        var fullRoot = Path.GetFullPath(root) + Path.DirectorySeparatorChar;
        var fullPath = Path.GetFullPath(Path.Combine(fullRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        return fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath)
            ? fullPath
            : null;
    }

    private static string? Resolve()
    {
        var value = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var fullPath = Path.GetFullPath(value.Trim());
        return Directory.Exists(fullPath)
            ? fullPath
            : throw new InvalidOperationException(
                $"{EnvironmentVariable} names a folder that does not exist: '{fullPath}'.");
    }
}
