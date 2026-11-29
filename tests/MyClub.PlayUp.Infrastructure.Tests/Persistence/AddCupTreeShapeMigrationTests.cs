// -----------------------------------------------------------------------
// <copyright file="AddCupTreeShapeMigrationTests.cs" company="Stéphane ANDRE">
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
public sealed class AddCupTreeShapeMigrationTests : IAsyncLifetime
{
    private const string MigrationBefore = "20261127212737_BackfillMaterializedRoundTieFormat";
    private const string TargetMigration = "20261129203500_AddCupTreeShape";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18")
        .Build();

    public async Task InitializeAsync() => await _container.StartAsync().ConfigureAwait(false);

    public async Task DisposeAsync() => await _container.DisposeAsync().ConfigureAwait(false);

    [IntegrationFact]
    public async Task AddCupTreeShape_up_adds_columns_and_down_removes_themAsync()
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(_container.GetConnectionString());
        await using var provider = services.BuildServiceProvider(validateScopes: true);

        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var migrator = context.Database.GetService<IMigrator>();
        await migrator.MigrateAsync(MigrationBefore).ConfigureAwait(false);

        var beforeColumns = await ColumnNamesAsync(context, "stages").ConfigureAwait(false);
        beforeColumns.Should().NotContain("cup_shape");

        await migrator.MigrateAsync(TargetMigration).ConfigureAwait(false);

        var afterUp = await ColumnNamesAsync(context, "stages").ConfigureAwait(false);
        afterUp.Should().Contain("cup_shape");

        var pairColumns = await ColumnNamesAsync(context, "stage_bracket_pairs").ConfigureAwait(false);
        pairColumns.Should().Contain("round_number");
        pairColumns.Should().Contain("is_third_place");
        pairColumns.Should().Contain("slot_a_feed");
        pairColumns.Should().Contain("slot_b_feed");

        await migrator.MigrateAsync(MigrationBefore).ConfigureAwait(false);

        var afterDown = await ColumnNamesAsync(context, "stages").ConfigureAwait(false);
        afterDown.Should().NotContain("cup_shape");
    }

    private static async Task<HashSet<string>> ColumnNamesAsync(PlayUpDbContext context, string table)
    {
        var rows = await context.Database
            .SqlQueryRaw<string>(
                """
                SELECT column_name AS "Value"
                FROM information_schema.columns
                WHERE table_schema = 'public' AND table_name = {0}
                """,
                table)
            .ToListAsync()
            .ConfigureAwait(false);
        return rows.ToHashSet(StringComparer.Ordinal);
    }
}
