// -----------------------------------------------------------------------
// <copyright file="WorkspaceResetReporter.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using Npgsql;

namespace MyClub.PlayUp.DevRunner;

/// <summary>
/// Prints workspace reset targets (no passwords).
/// </summary>
internal static class WorkspaceResetReporter
{
    /// <summary>
    /// Writes the databases and media folder about to be cleared.
    /// </summary>
    /// <param name="playUpConnectionString">Play'Up connection string.</param>
    /// <param name="mediaConnectionString">Media connection string.</param>
    /// <param name="mediaStorageRoot">Media storage folder.</param>
    public static void Print(string playUpConnectionString, string mediaConnectionString, string mediaStorageRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(playUpConnectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaConnectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaStorageRoot);

#pragma warning disable CA1303
        Console.WriteLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Resetting Play'Up database: {Describe(playUpConnectionString)}"));
        Console.WriteLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Resetting Media database: {Describe(mediaConnectionString)}"));
        Console.WriteLine(
            string.Create(CultureInfo.InvariantCulture, $"Clearing media folder: {Path.GetFullPath(mediaStorageRoot)}"));
#pragma warning restore CA1303
    }

    private static string Describe(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Host={builder.Host};Port={builder.Port};Database={builder.Database};Username={builder.Username}");
    }
}
