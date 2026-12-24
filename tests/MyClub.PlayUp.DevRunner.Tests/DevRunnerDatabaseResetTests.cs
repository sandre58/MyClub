// -----------------------------------------------------------------------
// <copyright file="DevRunnerDatabaseResetTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.Media.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.DevRunner;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using Npgsql;
using Xunit;

namespace MyClub.PlayUp.DevRunner.Tests;

/// <summary>
/// Exercises <see cref="PostgresWorkspaceStore"/> reset against local Compose PostgreSQL (same stack as DevRunner).
/// Testcontainers default databases reject <c>DROP DATABASE</c> while the EF session is attached.
/// </summary>
[Trait("Category", "Integration")]
public sealed class DevRunnerDatabaseResetTests : IAsyncLifetime
{
    private const string AdminConnectionString =
        "Host=127.0.0.1;Port=5432;Database=postgres;Username=myclub;Password=postgres;Pooling=false";

    private const string DatabaseName = "myclub_dev_runner_reset_test";

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 1, 12, 0, 0, TimeSpan.Zero));

    private readonly string _mediaStorageRoot = Path.Combine(
        Path.GetTempPath(),
        "myclub-devrunner-reset-tests",
        Guid.CreateVersion7().ToString("N"));

    private ServiceProvider? _provider;

    public async Task InitializeAsync()
    {
        if (!IntegrationTestGate.CheckDockerSocket())
        {
            return;
        }

        await using (var admin = new NpgsqlConnection(AdminConnectionString))
        {
            await admin.OpenAsync().ConfigureAwait(false);
#pragma warning disable CA2100
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{DatabaseName}\";", admin);
#pragma warning restore CA2100
            await drop.ExecuteNonQueryAsync().ConfigureAwait(false);
#pragma warning disable CA2100
            await using var create = new NpgsqlCommand($"CREATE DATABASE \"{DatabaseName}\";", admin);
#pragma warning restore CA2100
            await create.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        var connectionString =
            $"Host=127.0.0.1;Port=5432;Database={DatabaseName};Username=myclub;Password=postgres;Pooling=false";
        Directory.CreateDirectory(_mediaStorageRoot);

        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(connectionString);
        services.AddDevRunnerPlayUpDatabaseReset();
        services.AddMediaInfrastructure(connectionString, _mediaStorageRoot);
        services.AddSingleton<IWorkspaceStore>(sp => new PostgresWorkspaceStore(
            sp.GetRequiredService<IServiceScopeFactory>(),
            _mediaStorageRoot));
        _provider = services.BuildServiceProvider(validateScopes: true);

        await _provider.GetRequiredService<IWorkspaceStore>().ResetAsync().ConfigureAwait(false);
    }

    public async Task DisposeAsync()
    {
        if (_provider is not null)
        {
            await _provider.DisposeAsync().ConfigureAwait(false);
        }

        if (Directory.Exists(_mediaStorageRoot))
        {
            Directory.Delete(_mediaStorageRoot, true);
        }

        if (!IntegrationTestGate.CheckDockerSocket())
        {
            return;
        }

        NpgsqlConnection.ClearAllPools();
        await using var admin = new NpgsqlConnection(AdminConnectionString);
        await admin.OpenAsync().ConfigureAwait(false);
#pragma warning disable CA2100
        await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{DatabaseName}\";", admin);
#pragma warning restore CA2100
        await drop.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    [IntegrationFact]
    public async Task DevRunner_workspace_reset_clears_play_up_data()
    {
        if (_provider is null)
        {
            return;
        }

        await using (var seedScope = _provider.CreateAsyncScope())
        {
            var competitions = seedScope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var unitOfWork = seedScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            competitions.Add(Competition.Create(
                new CompetitionName("Before reset"),
                SampleRegulations.Standard(),
                _clock));
            await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
        }

        await _provider.GetRequiredService<IWorkspaceStore>().ResetAsync().ConfigureAwait(false);

        await using (var verifyScope = _provider.CreateAsyncScope())
        {
            var competitions = verifyScope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            (await competitions.ListAsync().ConfigureAwait(false)).Should().BeEmpty();
        }
    }
}
