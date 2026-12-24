// -----------------------------------------------------------------------
// <copyright file="PlayUpNpgsqlDefaults.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Infrastructure.Persistence;

/// <summary>
/// Shared Npgsql timing defaults for Play'Up persistence registration and outbox gap rules.
/// </summary>
public static class PlayUpNpgsqlDefaults
{
    /// <summary>
    /// Default Npgsql command timeout in seconds for Play'Up DbContext registration.
    /// </summary>
    public const int CommandTimeoutSeconds = 30;
}
