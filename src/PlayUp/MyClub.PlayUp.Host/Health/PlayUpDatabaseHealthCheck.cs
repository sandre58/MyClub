// -----------------------------------------------------------------------
// <copyright file="PlayUpDatabaseHealthCheck.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.Diagnostics.HealthChecks;
using MyClub.PlayUp.Infrastructure.Persistence;

namespace MyClub.PlayUp.Host.Health;

internal sealed class PlayUpDatabaseHealthCheck(PlayUpDbContext dbContext) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default) =>
        DatabaseReadinessProbe.CheckAsync(dbContext.Database, cancellationToken);
}
