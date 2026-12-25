// -----------------------------------------------------------------------
// <copyright file="SetupConnections.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Npgsql;

namespace MyClub.PlayUp.DevRunner.Setup;

/// <summary>
/// Connection strings the setup works with, and the ones it has to store as User Secrets.
/// </summary>
/// <param name="PlayUp">Play'Up connection string.</param>
/// <param name="Media">Media connection string.</param>
/// <param name="MissingSecrets">User Secrets to write; configured values are never overwritten.</param>
internal sealed record SetupConnections(
    string PlayUp,
    string Media,
    IReadOnlyDictionary<string, string> MissingSecrets)
{
    private const string PlayUpKey = "ConnectionStrings:PlayUp";

    private const string PlayUpDevKey = "ConnectionStrings:PlayUpDev";

    /// <summary>
    /// Completes the configured connection strings and refuses any that is not a local <c>*_dev</c> database.
    /// </summary>
    /// <param name="playUp">Configured Host connection string, if any.</param>
    /// <param name="playUpDev">Configured DevRunner connection string, if any.</param>
    /// <param name="media">Configured Media connection string, if any.</param>
    /// <param name="createDefault">Builds the connection string when neither Play'Up one is configured.</param>
    /// <returns>The connections.</returns>
    public static SetupConnections Resolve(
        string? playUp,
        string? playUpDev,
        string? media,
        Func<string> createDefault)
    {
        var host = NullIfBlank(playUp);
        var devRunner = NullIfBlank(playUpDev);
        var target = host ?? devRunner ?? createDefault();
        var mediaTarget = NullIfBlank(media) ?? target;

        DevDatabaseGuard.ValidateForDestructiveUse(target, "PlayUp");
        DevDatabaseGuard.ValidateForDestructiveUse(mediaTarget, "Media");

        var missing = new Dictionary<string, string>(StringComparer.Ordinal);
        if (host is null)
        {
            missing[PlayUpKey] = target;
        }

        if (devRunner is null)
        {
            missing[PlayUpDevKey] = target;
        }
        else
        {
            DevDatabaseGuard.ValidateForDestructiveUse(devRunner);
            if (!TargetsSameDatabase(target, devRunner))
            {
                throw new InvalidOperationException(
                    $"Setup refused: '{PlayUpKey}' and '{PlayUpDevKey}' target different databases. Align them or remove one.");
            }
        }

        return new SetupConnections(target, mediaTarget, missing);
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static bool TargetsSameDatabase(string first, string second)
    {
        var a = new NpgsqlConnectionStringBuilder(first);
        var b = new NpgsqlConnectionStringBuilder(second);
        return a.Port == b.Port && string.Equals(a.Database, b.Database, StringComparison.Ordinal);
    }
}
