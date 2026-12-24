// -----------------------------------------------------------------------
// <copyright file="DevRunnerServiceCollectionExtensions.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;

namespace MyClub.PlayUp.DevRunner;

/// <summary>
/// DevRunner-only dependency injection helpers (destructive persistence operations).
/// </summary>
public static class DevRunnerServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Play'Up database reset service used by the Development Workspace CLI.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddDevRunnerPlayUpDatabaseReset(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<IPlayUpDatabaseReset, PlayUpDatabaseReset>();
        return services;
    }
}
