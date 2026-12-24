// -----------------------------------------------------------------------
// <copyright file="DevRunnerMediaResetTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyClub.Media.Application.Media;
using MyClub.Media.Domain;
using MyClub.Media.Infrastructure.DependencyInjection;
using MyClub.Media.Infrastructure.Persistence;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace MyClub.PlayUp.DevRunner.Tests;

[Trait("Category", "Integration")]
public sealed class DevRunnerMediaResetTests : IAsyncLifetime
{
    private static readonly byte[] PngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 1, 12, 0, 0, TimeSpan.Zero));

    private readonly string _mediaStorageRoot = Path.Combine(
        Path.GetTempPath(),
        "myclub-devrunner-media-reset-tests",
        Guid.CreateVersion7().ToString("N"));

    private ServiceProvider? _provider;

    private ServiceProvider Provider => _provider ?? throw new InvalidOperationException("Fixture is not initialized.");

    public async Task InitializeAsync()
    {
        await _container.StartAsync().ConfigureAwait(false);

        var connectionString = DatabaseConnectionString("playup_dev");
        var mediaConnectionString = DatabaseConnectionString("media_dev");

        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(connectionString);
        services.AddDevRunnerPlayUpDatabaseReset();
        services.AddMediaInfrastructure(mediaConnectionString, _mediaStorageRoot);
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
    public async Task Reset_empties_a_separate_media_database_and_its_filesAsync()
    {
        await UploadAsync().ConfigureAwait(false);

        await Provider.GetRequiredService<IWorkspaceStore>().ResetAsync().ConfigureAwait(false);

        (await CountMediaAsync().ConfigureAwait(false)).Should().Be(0);
        Directory.EnumerateFileSystemEntries(_mediaStorageRoot).Should().BeEmpty();
    }

    [IntegrationFact]
    public async Task Reset_refused_by_the_media_folder_deletes_nothingAsync()
    {
        await UploadAsync().ConfigureAwait(false);
        await using (var seedScope = Provider.CreateAsyncScope())
        {
            var competitions = seedScope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var unitOfWork = seedScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            competitions.Add(Competition.Create(
                new CompetitionName("Before reset"),
                SampleRegulations.Standard(),
                _clock));
            await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
        }

        var foreignFile = Path.Combine(_mediaStorageRoot, "notes.txt");
        await File.WriteAllTextAsync(foreignFile, "keep me").ConfigureAwait(false);

        var act = () => Provider.GetRequiredService<IWorkspaceStore>().ResetAsync();

        await act.Should().ThrowAsync<InvalidOperationException>().ConfigureAwait(false);
        File.Exists(foreignFile).Should().BeTrue();
        Directory.EnumerateFiles(_mediaStorageRoot).Should().HaveCount(2);
        (await CountMediaAsync().ConfigureAwait(false)).Should().Be(1);
        await using var verifyScope = Provider.CreateAsyncScope();
        var remaining = verifyScope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        (await remaining.ListAsync().ConfigureAwait(false)).Should().ContainSingle();
    }

    private string DatabaseConnectionString(string database) =>
        new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = database }.ConnectionString;

    private async Task UploadAsync()
    {
        await using var scope = Provider.CreateAsyncScope();
        var media = scope.ServiceProvider.GetRequiredService<MediaService>();
        using var content = new MemoryStream(PngBytes);
        await media.CreateAsync(content, "image/png", PngBytes.Length, "logo.png").ConfigureAwait(false);
    }

    private async Task<int> CountMediaAsync()
    {
        await using var scope = Provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        return await context.Set<MediaItem>().CountAsync().ConfigureAwait(false);
    }
}
