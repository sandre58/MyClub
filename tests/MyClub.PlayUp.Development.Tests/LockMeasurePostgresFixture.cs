// -----------------------------------------------------------------------
// <copyright file="LockMeasurePostgresFixture.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyClub.Media.Infrastructure.DependencyInjection;
using MyClub.Media.Infrastructure.Persistence;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Development.Tests.Diagnostics;
using MyClub.PlayUp.Development.Tests.Support;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.Persistence.Locking;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// Postgres fixture dedicated to A10-R7 lock measurement — adds advisory-lock timing interceptors
/// without affecting the shared <see cref="DevelopmentPostgresFixture"/> collection.
/// </summary>
[SuppressMessage(
    "Design",
    "CA1515:Consider making public types internal",
    Justification = "xUnit injects the collection fixture through a public test constructor.")]
public sealed class LockMeasurePostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    private readonly string _mediaStorageRoot = Path.Combine(
        Path.GetTempPath(),
        "playup-lock-measure-tests-media",
        Guid.CreateVersion7().ToString("N"));

    private ServiceProvider? _provider;
    private SeedSnapshotCache? _seeds;

    public IServiceProvider Services =>
        _provider ?? throw new InvalidOperationException("PostgreSQL fixture is not initialized.");

    public string PlayUpConnectionString { get; private set; } = string.Empty;

    private SeedSnapshotCache Seeds =>
        _seeds ?? throw new InvalidOperationException("PostgreSQL fixture is not initialized.");

    public async Task InitializeAsync()
    {
        await _container.StartAsync().ConfigureAwait(false);

        var adminBuilder = new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Pooling = false };
        const string databaseName = "playup_lock_measure_tests";
        await using (var admin = new NpgsqlConnection(adminBuilder.ConnectionString))
        {
            await admin.OpenAsync().ConfigureAwait(false);
            await using var create = new NpgsqlCommand(
                $"CREATE DATABASE \"{databaseName}\";",
                admin);
            try
            {
                await create.ExecuteNonQueryAsync().ConfigureAwait(false);
            }
            catch (PostgresException ex) when (ex.SqlState == "42P04")
            {
                // database already exists
            }
        }

        var adminConnectionString = adminBuilder.ConnectionString;
        adminBuilder.Database = databaseName;

        // Pooling stays off for the admin connections above (CREATE/DROP DATABASE), not for the product: without a
        // pool every connection EF opens starts a new PostgreSQL backend and authenticates, which cost the seeds more
        // than their SQL. SeedSnapshotCache and the workspace reset clear the pools before dropping the database.
        adminBuilder.Pooling = true;
        PlayUpConnectionString = adminBuilder.ConnectionString;

        Directory.CreateDirectory(_mediaStorageRoot);

        var services = new ServiceCollection();
        services.AddLogging();
        var sqlCommandCounter = new SqlCommandCounterInterceptor();
        var seedProfiler = new SeedSqlProfiler();
        services.AddSingleton(seedProfiler);
        var lockTiming = new CompetitionAdvisoryLockTimingInterceptor();
        var lockTransactionTiming = new CompetitionAdvisoryLockTransactionInterceptor();
        services.AddSingleton(sqlCommandCounter);
        services.AddSingleton(lockTiming);
        services.AddPlayUpInfrastructure(PlayUpConnectionString,
            options => options.AddInterceptors(seedProfiler, sqlCommandCounter, lockTiming, lockTransactionTiming));
        services.AddPlayUpOutbox();
        services.AddMediaInfrastructure(PlayUpConnectionString, _mediaStorageRoot);
        services.AddScoped<IMediaReferenceChecker, AlwaysExistingMediaReferences>();
        services.AddSingleton<IWorkspaceStore>(sp => new FixturePostgresWorkspaceStore(
            sp.GetRequiredService<IServiceScopeFactory>(),
            _mediaStorageRoot));
        services.AddPlayUpDevelopmentWorkspace(new DevelopmentWorkspaceOptions { Seed = 42 });
        services.AddScoped<UseCaseExecutor>();
        services.AddSingleton<IClock>(_ =>
            new FakeClock(new DateTimeOffset(2026, 8, 1, 12, 0, 0, TimeSpan.Zero)));
        _provider = services.BuildServiceProvider(true);
        _seeds = new SeedSnapshotCache(() => Services, adminConnectionString, databaseName, _mediaStorageRoot);

        using var scope = _provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        await context.Database.MigrateAsync().ConfigureAwait(false);
        var media = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        await media.Database.MigrateAsync().ConfigureAwait(false);
    }

    public async Task DisposeAsync()
    {
        if (_provider is not null)
        {
            await _provider.DisposeAsync().ConfigureAwait(false);
        }

        await _container.DisposeAsync().ConfigureAwait(false);

        if (Directory.Exists(_mediaStorageRoot))
        {
            Directory.Delete(_mediaStorageRoot, true);
        }

        _seeds?.DeleteSnapshotMedia();
    }

    /// <summary>
    /// Resets the workspace to the given scenarios, from a snapshot after the first run (<see cref="SeedSnapshotCache"/>
    /// ).
    /// </summary>
    /// <param name="specs">Scenario seed specs.</param>
    /// <returns>A task that completes when the workspace holds the seed.</returns>
    public Task ResetAndRunAsync(IEnumerable<SeedSpec> specs) => Seeds.ResetAndRunAsync(specs);

    /// <summary>
    /// Resets the workspace to the given templates, from a snapshot after the first run (<see cref="SeedSnapshotCache"/>
    /// ).
    /// </summary>
    /// <param name="specs">Template seed specs.</param>
    /// <returns>A task that completes when the workspace holds the seed.</returns>
    public Task ResetAndRunTemplatesAsync(IEnumerable<SeedSpec> specs) => Seeds.ResetAndRunTemplatesAsync(specs);

    private sealed class AlwaysExistingMediaReferences : IMediaReferenceChecker
    {
        public Task<bool> ExistsAsync(Guid mediaId, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class FixturePostgresWorkspaceStore(
        IServiceScopeFactory scopeFactory,
        string mediaStorageRoot) : IWorkspaceStore
    {
        public async Task ResetAsync(CancellationToken cancellationToken = default)
        {
            var scope = scopeFactory.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
                var connectionString = context.Database.GetConnectionString()
                                       ?? throw new InvalidOperationException("Missing connection string.");
                var builder = new NpgsqlConnectionStringBuilder(connectionString);
                var databaseName = builder.Database
                                   ?? throw new InvalidOperationException("Missing database name.");
                builder.Database = "postgres";

                NpgsqlConnection.ClearAllPools();
                await using (var connection = new NpgsqlConnection(builder.ConnectionString))
                {
                    await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
#pragma warning disable CA2100
                    await using var command = new NpgsqlCommand(
                        $"DROP DATABASE IF EXISTS \"{databaseName}\" WITH (FORCE); CREATE DATABASE \"{databaseName}\";",
                        connection);
#pragma warning restore CA2100
                    await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                }

                await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
                var media = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
                await media.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
            }

            if (Directory.Exists(mediaStorageRoot))
            {
                foreach (var entry in Directory.EnumerateFileSystemEntries(mediaStorageRoot))
                {
                    if (Directory.Exists(entry))
                    {
                        Directory.Delete(entry, true);
                    }
                    else
                    {
                        File.Delete(entry);
                    }
                }
            }
            else
            {
                Directory.CreateDirectory(mediaStorageRoot);
            }
        }
    }
}

[CollectionDefinition("LockMeasurePostgres")]
[SuppressMessage("Design", "CA1515", Justification = "xUnit collection definition must be public.")]
[SuppressMessage("Naming", "CA1711", Justification = "xUnit collection naming convention.")]
public sealed class LockMeasurePostgresCollectionDefinition : ICollectionFixture<LockMeasurePostgresFixture>;
