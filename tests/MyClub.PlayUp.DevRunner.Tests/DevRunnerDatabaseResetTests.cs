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
using Testcontainers.PostgreSql;
using Xunit;

namespace MyClub.PlayUp.DevRunner.Tests;

[Trait("Category", "Integration")]
public sealed class DevRunnerDatabaseResetTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 1, 12, 0, 0, TimeSpan.Zero));

    private readonly string _mediaStorageRoot = Path.Combine(
        Path.GetTempPath(),
        "myclub-devrunner-reset-tests",
        Guid.CreateVersion7().ToString("N"));

    private ServiceProvider? _provider;

    public async Task InitializeAsync()
    {
        await _container.StartAsync().ConfigureAwait(false);
        Directory.CreateDirectory(_mediaStorageRoot);

        var connectionString = _container.GetConnectionString();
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

        await _container.DisposeAsync().ConfigureAwait(false);

        if (Directory.Exists(_mediaStorageRoot))
        {
            Directory.Delete(_mediaStorageRoot, true);
        }
    }

    [IntegrationFact]
    public async Task DevRunner_workspace_reset_clears_play_up_data()
    {
        var provider = _provider ?? throw new InvalidOperationException("Fixture is not initialized.");

        await using (var seedScope = provider.CreateAsyncScope())
        {
            var competitions = seedScope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var unitOfWork = seedScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            competitions.Add(Competition.Create(
                new CompetitionName("Before reset"),
                SampleRegulations.Standard(),
                _clock));
            await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
        }

        await provider.GetRequiredService<IWorkspaceStore>().ResetAsync().ConfigureAwait(false);

        await using (var verifyScope = provider.CreateAsyncScope())
        {
            var competitions = verifyScope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            (await competitions.ListAsync().ConfigureAwait(false)).Should().BeEmpty();
        }
    }
}
