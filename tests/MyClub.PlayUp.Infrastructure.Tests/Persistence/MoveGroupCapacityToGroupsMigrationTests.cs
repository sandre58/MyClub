// -----------------------------------------------------------------------
// <copyright file="MoveGroupCapacityToGroupsMigrationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using Testcontainers.PostgreSql;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

[Trait("Category", "Integration")]
public sealed class MoveGroupCapacityToGroupsMigrationTests : IAsyncLifetime
{
    private const string PreviousMigration = "20261215083852_AddSwissTeamCount";
    private const string TargetMigration = "20261219164951_MoveGroupCapacityToGroups";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    public async Task InitializeAsync() => await _container.StartAsync().ConfigureAwait(false);

    public async Task DisposeAsync() => await _container.DisposeAsync().ConfigureAwait(false);

    [IntegrationFact]
    public async Task Up_backfills_group_capacity_from_places_per_group_and_drops_the_stage_columnAsync()
    {
        await using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var migrator = context.Database.GetService<IMigrator>()!;

        await migrator.MigrateAsync(PreviousMigration).ConfigureAwait(false);

        var competitionId = Guid.CreateVersion7();
        var stageId = Guid.CreateVersion7();
        var groupA = Guid.CreateVersion7();
        var groupB = Guid.CreateVersion7();
        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO competitions (id, name, regulation, status)
            VALUES ({0}, 'Backfill', '{{}}'::jsonb, 0);
            """,
            competitionId).ConfigureAwait(false);
        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO stages (
                id, competition_id, name, status, match_generation_format,
                stage_regulation, defaults_binding, places_per_group)
            VALUES ({0}, {1}, 'Poules', 0, 0, '{{}}'::jsonb, '{{}}'::jsonb, 4);
            """,
            stageId,
            competitionId).ConfigureAwait(false);
        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO groups (id, name, sort_order, stage_id)
            VALUES ({0}, 'A', 0, {1}), ({2}, 'B', 1, {1});
            """,
            groupA,
            stageId,
            groupB).ConfigureAwait(false);

        await migrator.MigrateAsync(TargetMigration).ConfigureAwait(false);

        (await GroupColumnsAsync(context).ConfigureAwait(false)).Should().Contain("capacity");
        (await StageColumnsAsync(context).ConfigureAwait(false)).Should().NotContain("places_per_group");
        (await CapacitiesAsync(context, stageId).ConfigureAwait(false)).Should().Equal(4, 4);

        await migrator.MigrateAsync(PreviousMigration).ConfigureAwait(false);
        (await StageColumnsAsync(context).ConfigureAwait(false)).Should().Contain("places_per_group");
        (await GroupColumnsAsync(context).ConfigureAwait(false)).Should().NotContain("capacity");
        (await PlacesPerGroupAsync(context, stageId).ConfigureAwait(false)).Should().Be(4);
    }

    private static Task<List<string>> GroupColumnsAsync(PlayUpDbContext context) =>
        context.Database.SqlQuery<string>(
            $"""
            SELECT column_name::text AS "Value"
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'groups'
            ORDER BY column_name
            """).ToListAsync();

    private static Task<List<string>> StageColumnsAsync(PlayUpDbContext context) =>
        context.Database.SqlQuery<string>(
            $"""
            SELECT column_name::text AS "Value"
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'stages'
            ORDER BY column_name
            """).ToListAsync();

    private static Task<List<int>> CapacitiesAsync(PlayUpDbContext context, Guid stageId) =>
        context.Database.SqlQuery<int>(
            $"""
            SELECT capacity AS "Value"
            FROM groups
            WHERE stage_id = {stageId}
            ORDER BY sort_order
            """).ToListAsync();

    private static Task<int> PlacesPerGroupAsync(PlayUpDbContext context, Guid stageId) =>
        context.Database.SqlQuery<int>(
            $"""
            SELECT places_per_group AS "Value"
            FROM stages
            WHERE id = {stageId}
            """).SingleAsync();

    private ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(_container.GetConnectionString());
        return services.BuildServiceProvider(validateScopes: true);
    }
}
