// -----------------------------------------------------------------------
// <copyright file="AddStageDrawsMigrationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.Tests.Common;
using Testcontainers.PostgreSql;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

[Trait("Category", "Integration")]
public sealed class AddStageDrawsMigrationTests : IAsyncLifetime
{
    private const string PreviousMigration = "20261222125958_AddStageStandingPenalties";
    private const string TargetMigration = "20261222151944_AddStageDraws";
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero));

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    public async Task InitializeAsync() => await _container.StartAsync().ConfigureAwait(false);

    public async Task DisposeAsync() => await _container.DisposeAsync().ConfigureAwait(false);

    [IntegrationFact]
    public async Task Up_creates_the_draws_owners_and_down_keeps_the_drawsAsync()
    {
        await using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var migrator = context.Database.GetService<IMigrator>();
        await migrator.MigrateAsync(PreviousMigration).ConfigureAwait(false);

        var competition = Competition.Create(new CompetitionName("Coupe"), SampleRegulations.Standard(), _clock);
        var drawn = Stage.Create(competition.Id, new StageName("Tirée"), SampleRegulations.Standard(), _clock);
        var undrawn = Stage.Create(competition.Id, new StageName("Sans tirage"), SampleRegulations.Standard(), _clock);
        competition.AddStage(drawn.Id, _clock);
        competition.AddStage(undrawn.Id, _clock);
        scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().Add(competition);
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        stages.Add(drawn);
        stages.Add(undrawn);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync().ConfigureAwait(false);

        var stageId = drawn.Id.Value;
        await InsertDrawAsync(context, Guid.CreateVersion7(), stageId, 1, 0).ConfigureAwait(false);
        await InsertDrawAsync(context, Guid.CreateVersion7(), stageId, 0, 1).ConfigureAwait(false);
        var drawsBefore = await DrawRowsAsync(context).ConfigureAwait(false);

        await migrator.MigrateAsync(TargetMigration).ConfigureAwait(false);

        (await OwnerIdsAsync(context).ConfigureAwait(false)).Should().Equal(stageId);
        (await DrawRowsAsync(context).ConfigureAwait(false)).Should().Equal(drawsBefore);
        (await DrawForeignKeyTargetAsync(context).ConfigureAwait(false)).Should().Be("stage_draws");

        await migrator.MigrateAsync(PreviousMigration).ConfigureAwait(false);

        (await DrawForeignKeyTargetAsync(context).ConfigureAwait(false)).Should().Be("stages");
        (await DrawRowsAsync(context).ConfigureAwait(false)).Should().Equal(drawsBefore);
        (await TableExistsAsync(context).ConfigureAwait(false)).Should().BeFalse();
    }

    private static async Task InsertDrawAsync(
        PlayUpDbContext context,
        Guid drawId,
        Guid stageId,
        int status,
        int sortOrder) =>
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO draws (id, stage_id, kind, status, resolution, sort_order, inputs_intent) VALUES ({0}, {1}, 0, {2}, '{{}}'::jsonb, {3}, 0)",
            drawId,
            stageId,
            status,
            sortOrder).ConfigureAwait(false);

    private static Task<List<string>> DrawRowsAsync(PlayUpDbContext context) =>
        context.Database.SqlQuery<string>(
            $"""SELECT to_jsonb(d)::text AS "Value" FROM draws d ORDER BY d.sort_order""").ToListAsync();

    private static Task<List<Guid>> OwnerIdsAsync(PlayUpDbContext context) =>
        context.Database.SqlQuery<Guid>($"""SELECT stage_id AS "Value" FROM stage_draws""").ToListAsync();

    private static Task<string> DrawForeignKeyTargetAsync(PlayUpDbContext context) =>
        context.Database.SqlQuery<string>(
            $"""
             SELECT confrelid::regclass::text AS "Value"
             FROM pg_constraint
             WHERE contype = 'f' AND conrelid = 'draws'::regclass
             """).SingleAsync();

    private static Task<bool> TableExistsAsync(PlayUpDbContext context) =>
        context.Database.SqlQuery<bool>($"""SELECT to_regclass('public.stage_draws') IS NOT NULL AS "Value" """)
            .SingleAsync();

    private ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(_container.GetConnectionString());
        return services.BuildServiceProvider(true);
    }
}
