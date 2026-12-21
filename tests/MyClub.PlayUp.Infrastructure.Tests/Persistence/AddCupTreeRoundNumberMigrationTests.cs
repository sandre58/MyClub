// -----------------------------------------------------------------------
// <copyright file="AddCupTreeRoundNumberMigrationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using Testcontainers.PostgreSql;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

[Trait("Category", "Integration")]
public sealed class AddCupTreeRoundNumberMigrationTests : IAsyncLifetime
{
    private const string MigrationBefore = "20261129203500_AddCupTreeShape";
    private const string TargetMigration = "20261129233550_AddCupTreeRoundNumber";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18")
        .Build();

    public async Task InitializeAsync() => await _container.StartAsync().ConfigureAwait(false);

    public async Task DisposeAsync() => await _container.DisposeAsync().ConfigureAwait(false);

    [IntegrationFact]
    public async Task Backfill_assigns_competitive_and_third_place_round_numbers_including_True_third_flagAsync()
    {
        var competitionId = Guid.CreateVersion7();
        var thirdEnabledStageId = Guid.CreateVersion7();
        var noThirdStageId = Guid.CreateVersion7();
        var noShapeStageId = Guid.CreateVersion7();
        var roundIdsThird = Enumerable.Range(0, 4).Select(_ => Guid.CreateVersion7()).ToArray();
        var roundIdsNoThird = Enumerable.Range(0, 2).Select(_ => Guid.CreateVersion7()).ToArray();
        var roundIdNoShape = Guid.CreateVersion7();
        const string regulation = """{"MatchRules":{},"TieFormat":{"Format":0,"AggregateScoring":false}}""";
        const string defaults = """{"MatchRulesBound":true,"StandingRulesBound":false,"TieFormatBound":false}""";

        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(_container.GetConnectionString());
        await using var provider = services.BuildServiceProvider(validateScopes: true);

        using (var scope = provider.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            var migrator = context.Database.GetService<IMigrator>();
            await migrator.MigrateAsync(MigrationBefore).ConfigureAwait(false);

            await context.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO competitions (id, name, regulation, status)
                VALUES ({competitionId}, 'Migration', {regulation}::jsonb, 0);
                INSERT INTO stages (
                    id, competition_id, name, status, match_generation_format, stage_regulation, defaults_binding, cup_shape)
                VALUES
                    ({thirdEnabledStageId}, {competitionId}, 'With third', 0, 0, {regulation}::jsonb, {defaults}::jsonb, '4:3:True'),
                    ({noThirdStageId}, {competitionId}, 'No third', 0, 0, {regulation}::jsonb, {defaults}::jsonb, '4:2:False'),
                    ({noShapeStageId}, {competitionId}, 'Mono', 0, 0, {regulation}::jsonb, {defaults}::jsonb, NULL);
                INSERT INTO rounds (id, stage_id, name, sort_order)
                VALUES
                    ({roundIdsThird[0]}, {thirdEnabledStageId}, 'R1', 0),
                    ({roundIdsThird[1]}, {thirdEnabledStageId}, 'R2', 1),
                    ({roundIdsThird[2]}, {thirdEnabledStageId}, 'R3', 2),
                    ({roundIdsThird[3]}, {thirdEnabledStageId}, 'Petite', 3),
                    ({roundIdsNoThird[0]}, {noThirdStageId}, 'SF', 0),
                    ({roundIdsNoThird[1]}, {noThirdStageId}, 'F', 1),
                    ({roundIdNoShape}, {noShapeStageId}, 'Only', 0);
                """).ConfigureAwait(false);
        }

        using (var scope = provider.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            var migrator = context.Database.GetService<IMigrator>();
            await migrator.MigrateAsync(TargetMigration).ConfigureAwait(false);
        }

        using (var scope = provider.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            var rows = await context.Database
                .SqlQueryRaw<CupTreeRoundRow>(
                    """
                    SELECT id AS "RoundId", cup_tree_round_number AS "CupTreeRoundNumber"
                    FROM rounds
                    WHERE stage_id = ANY({0})
                    ORDER BY stage_id, sort_order
                    """,
                    new[] { thirdEnabledStageId, noThirdStageId, noShapeStageId })
                .ToListAsync()
                .ConfigureAwait(false);

            rows.Where(row => row.RoundId == roundIdsThird[0]).Should().ContainSingle().Which.CupTreeRoundNumber.Should().Be(1);
            rows.Where(row => row.RoundId == roundIdsThird[1]).Should().ContainSingle().Which.CupTreeRoundNumber.Should().Be(2);
            rows.Where(row => row.RoundId == roundIdsThird[2]).Should().ContainSingle().Which.CupTreeRoundNumber.Should().Be(3);
            rows.Where(row => row.RoundId == roundIdsThird[3]).Should().ContainSingle().Which.CupTreeRoundNumber
                .Should().Be(CupShape.ThirdPlaceRoundNumber);
            rows.Where(row => row.RoundId == roundIdsNoThird[0]).Should().ContainSingle().Which.CupTreeRoundNumber.Should().Be(1);
            rows.Where(row => row.RoundId == roundIdsNoThird[1]).Should().ContainSingle().Which.CupTreeRoundNumber.Should().Be(2);
            rows.Where(row => row.RoundId == roundIdNoShape).Should().ContainSingle().Which.CupTreeRoundNumber.Should().BeNull();
        }
    }

    [SuppressMessage("ReSharper", "ClassNeverInstantiated.Local", Justification = "SQL registration")]
    private sealed record CupTreeRoundRow(Guid RoundId, int? CupTreeRoundNumber);
}
