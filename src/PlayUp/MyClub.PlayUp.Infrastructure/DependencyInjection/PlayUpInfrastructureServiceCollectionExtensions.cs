// -----------------------------------------------------------------------
// <copyright file="PlayUpInfrastructureServiceCollectionExtensions.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.Persistence.Locking;
using MyClub.PlayUp.Infrastructure.Persistence.Outbox;
using MyClub.PlayUp.Infrastructure.Persistence.Repositories;
using MyClub.PlayUp.Infrastructure.Persistence.SaveInterceptors;
using MyClub.PlayUp.Infrastructure.Time;

namespace MyClub.PlayUp.Infrastructure.DependencyInjection;

/// <summary>
/// Registers Play'Up infrastructure services for the Host composition root and for tests.
/// </summary>
public static class PlayUpInfrastructureServiceCollectionExtensions
{
    /// <summary>
    /// Default Npgsql command timeout in seconds for Play'Up infrastructure registration.
    /// </summary>
    public const int DefaultNpgsqlCommandTimeoutSeconds = PlayUpNpgsqlDefaults.CommandTimeoutSeconds;

    /// <summary>
    /// Adds the Play'Up DbContext (PostgreSQL), ordered-collection interceptors, repositories, unit of work, and system
    /// clock.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="connectionString">The PostgreSQL connection string.</param>
    /// <param name="configureDbContextOptions">Optional hook for tests or diagnostics (e.g. SQL command counter).</param>
    /// <param name="competitionLockOptions">Optional competition lock timeout override.</param>
    /// <param name="npgsqlCommandTimeoutSeconds">Npgsql command timeout in seconds.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddPlayUpInfrastructure(
        this IServiceCollection services,
        string connectionString,
        Action<DbContextOptionsBuilder>? configureDbContextOptions = null,
        PlayUpCompetitionLockOptions? competitionLockOptions = null,
        int npgsqlCommandTimeoutSeconds = DefaultNpgsqlCommandTimeoutSeconds)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        var lockOptions = competitionLockOptions ?? PlayUpCompetitionLockOptions.Default;
        lockOptions.ValidateAgainstCommandTimeout(npgsqlCommandTimeoutSeconds);
        services.AddSingleton(lockOptions);

        services.AddSingleton<CompetitionOrderedCollectionsInterceptor>();
        services.AddSingleton<StageOrderedCollectionsInterceptor>();
        services.AddSingleton<MatchOrderedCollectionsInterceptor>();
        services.AddScoped<OutboxWriteScope>();
        services.AddDbContext<PlayUpDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.CommandTimeout(npgsqlCommandTimeoutSeconds));
            configureDbContextOptions?.Invoke(options);
            options.AddInterceptors(
                serviceProvider.GetRequiredService<CompetitionOrderedCollectionsInterceptor>(),
                serviceProvider.GetRequiredService<StageOrderedCollectionsInterceptor>(),
                serviceProvider.GetRequiredService<MatchOrderedCollectionsInterceptor>());
            var outboxInterceptor = serviceProvider.GetService<OutboxSaveChangesInterceptor>();
            if (outboxInterceptor is not null)
            {
                options.AddInterceptors(outboxInterceptor);
            }
        });
        services.AddScoped<IUnitOfWork>(static sp => sp.GetRequiredService<PlayUpDbContext>());
        services.AddScoped<ICompetitionRepository, CompetitionRepository>();
        services.AddScoped<IMatchRepository, MatchRepository>();
        services.AddScoped<IStageRepository, StageRepository>();
        services.AddScoped<IStageScheduleRepository, StageScheduleRepository>();
        services.AddScoped<IStageDrawsRepository, StageDrawsRepository>();
        services.AddScoped<IStageStandingPenaltiesRepository, StageStandingPenaltiesRepository>();
        services.AddScoped<LogoMediaReferences>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IIdentityGenerator>(VersionSevenIdentityGenerator.Instance);
        services.AddSingleton<IRandomSource, SystemRandomSource>();

        return services;
    }
}
