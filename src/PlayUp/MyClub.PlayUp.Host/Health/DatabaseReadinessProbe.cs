// -----------------------------------------------------------------------
// <copyright file="DatabaseReadinessProbe.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MyClub.PlayUp.Host.Health;

internal static class DatabaseReadinessProbe
{
    private const string UnreachableDescription = "Database is unreachable.";
    private const string MigrationStateUnreadableDescription = "Database migration state could not be read.";

    internal static async Task<HealthCheckResult> CheckAsync(
        DatabaseFacade database,
        CancellationToken cancellationToken)
    {
        // DatabaseFacade.CanConnectAsync hides the failure, and DatabaseFacade.OpenConnectionAsync logs it a second time.
        var connection = database.GetDbConnection();
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            // A pooled connection opens without reaching the server, so only a round trip proves it is reachable.
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT 1";
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            await connection.CloseAsync().ConfigureAwait(false);
            return HealthCheckResult.Unhealthy(UnreachableDescription, exception);
        }

        try
        {
            var pending = (await database
                .GetPendingMigrationsAsync(cancellationToken)
                .ConfigureAwait(false)).ToList();
            return pending.Count > 0
                ? HealthCheckResult.Unhealthy($"Database has pending migrations: {string.Join(", ", pending)}.")
                : HealthCheckResult.Healthy();
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy(MigrationStateUnreadableDescription, exception);
        }
        finally
        {
            await connection.CloseAsync().ConfigureAwait(false);
        }
    }
}
