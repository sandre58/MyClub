// -----------------------------------------------------------------------
// <copyright file="MediaDatabaseHealthCheck.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.Diagnostics.HealthChecks;
using MyClub.Media.Infrastructure.Persistence;

namespace MyClub.PlayUp.Host.Health;

internal sealed class MediaDatabaseHealthCheck(MediaDbContext dbContext) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default) =>
        DatabaseReadinessProbe.CheckAsync(dbContext.Database, cancellationToken);
}
