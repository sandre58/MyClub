// -----------------------------------------------------------------------
// <copyright file="DatabaseReadinessProbe.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MyClub.PlayUp.Host;

internal static class DatabaseReadinessProbe
{
    internal const string NotReadyDescription = "Service is not ready.";

    internal static async Task<HealthCheckResult> CheckAsync(
        DatabaseFacade database,
        CancellationToken cancellationToken)
    {
        try
        {
            var canConnect = await database
                .CanConnectAsync(cancellationToken)
                .ConfigureAwait(false);
            if (!canConnect)
            {
                return HealthCheckResult.Unhealthy(NotReadyDescription);
            }

            var pending = await database
                .GetPendingMigrationsAsync(cancellationToken)
                .ConfigureAwait(false);
            return pending.Any()
                ? HealthCheckResult.Unhealthy(NotReadyDescription)
                : HealthCheckResult.Healthy();
        }
        catch (Exception)
        {
            return HealthCheckResult.Unhealthy(NotReadyDescription);
        }
    }
}
