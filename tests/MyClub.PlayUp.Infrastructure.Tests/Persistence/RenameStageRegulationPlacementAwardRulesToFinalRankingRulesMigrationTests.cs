// -----------------------------------------------------------------------
// <copyright file="RenameStageRegulationPlacementAwardRulesToFinalRankingRulesMigrationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.Persistence.Converters;
using MyClub.PlayUp.Infrastructure.Tests.Common;
using Testcontainers.PostgreSql;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

[Trait("Category", "Integration")]
public sealed class RenameStageRegulationPlacementAwardRulesToFinalRankingRulesMigrationTests : IAsyncLifetime
{
    private const string MigrationBefore = "20261222222423_RenameStageAffectationToManualEntries";

    private const string TargetMigration =
        "20261222231001_RenameStageRegulationPlacementAwardRulesToFinalRankingRules";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18")
        .Build();

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 22, 23, 0, 0, TimeSpan.Zero));

    public async Task InitializeAsync() => await _container.StartAsync().ConfigureAwait(false);

    public async Task DisposeAsync() => await _container.DisposeAsync().ConfigureAwait(false);

    [IntegrationFact]
    public async Task Up_renames_legacy_key_preserves_payload_and_other_familiesAsync()
    {
        Guid stageId;
        FinalRankingRules expectedAwardRules;

        await using (var provider = CreateProvider())
        {
            using var scope = provider.CreateScope();
            await MigrateAsync(scope, MigrationBefore).ConfigureAwait(false);

            var (id, awardRules, drawRulesPresent) = await SeedStageWithLegacyJsonAsync(scope).ConfigureAwait(false);
            stageId = id;
            expectedAwardRules = awardRules;
            drawRulesPresent.Should().BeTrue();

            await MigrateAsync(scope, TargetMigration).ConfigureAwait(false);

            var json = await ReadStageRegulationJsonAsync(scope, stageId).ConfigureAwait(false);
            json.TryGetProperty("FinalRankingRules", out _).Should().BeTrue();
            json.TryGetProperty("PlacementAwardRules", out _).Should().BeFalse();
            json.TryGetProperty("DrawRules", out _).Should().BeTrue();
            json.TryGetProperty("MatchRules", out _).Should().BeTrue();

            var restored = StageRegulationJson.Deserialize(json.GetRawText());
            restored.FinalRankingRules.Should().Be(expectedAwardRules);
            restored.DrawRules.Should().NotBeNull();

            await MigrateAsync(scope, TargetMigration).ConfigureAwait(false);

            var afterSecondUp = await ReadStageRegulationJsonAsync(scope, stageId).ConfigureAwait(false);
            Assert.Equal(json.GetRawText(), afterSecondUp.GetRawText());
        }
    }

    [IntegrationFact]
    public async Task Up_is_no_op_when_legacy_key_is_absentAsync()
    {
        Guid stageId;

        await using (var provider = CreateProvider())
        {
            using var scope = provider.CreateScope();
            await MigrateAsync(scope, MigrationBefore).ConfigureAwait(false);

            stageId = await SeedStageWithoutAwardRulesAsync(scope).ConfigureAwait(false);
            var before = await ReadStageRegulationJsonAsync(scope, stageId).ConfigureAwait(false);

            await MigrateAsync(scope, TargetMigration).ConfigureAwait(false);

            var after = await ReadStageRegulationJsonAsync(scope, stageId).ConfigureAwait(false);
            Assert.Equal(before.GetRawText(), after.GetRawText());
            after.TryGetProperty("PlacementAwardRules", out _).Should().BeFalse();
            after.TryGetProperty("FinalRankingRules", out _).Should().BeFalse();
        }
    }

    [IntegrationFact]
    public async Task Down_restores_legacy_key_and_removes_renamed_keyAsync()
    {
        Guid stageId;

        await using (var provider = CreateProvider())
        {
            using var scope = provider.CreateScope();
            await MigrateAsync(scope, MigrationBefore).ConfigureAwait(false);

            var (id, _, _) = await SeedStageWithLegacyJsonAsync(scope).ConfigureAwait(false);
            stageId = id;

            await MigrateAsync(scope, TargetMigration).ConfigureAwait(false);
            await MigrateAsync(scope, MigrationBefore).ConfigureAwait(false);

            var json = await ReadStageRegulationJsonAsync(scope, stageId).ConfigureAwait(false);
            json.TryGetProperty("PlacementAwardRules", out _).Should().BeTrue();
            json.TryGetProperty("FinalRankingRules", out _).Should().BeFalse();
        }
    }

    private static async Task MigrateAsync(IServiceScope scope, string migrationId)
    {
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var migrator = context.Database.GetService<IMigrator>();
        await migrator.MigrateAsync(migrationId).ConfigureAwait(false);
    }

    private static async Task<JsonElement> ReadStageRegulationJsonAsync(IServiceScope scope, Guid stageId)
    {
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var rows = await context.Database
            .SqlQueryRaw<StageRegulationRow>(
                """
                SELECT stage_regulation::text AS "Json"
                FROM stages
                WHERE id = {0}
                """,
                stageId)
            .ToListAsync()
            .ConfigureAwait(false);

        rows.Should().ContainSingle();
        using var document = JsonDocument.Parse(rows[0].Json);
        return document.RootElement.Clone();
    }

    private ServiceProvider CreateProvider()
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(_container.GetConnectionString());
        return services.BuildServiceProvider(validateScopes: true);
    }

    private async Task<(Guid StageId, FinalRankingRules AwardRules, bool DrawRulesPresent)> SeedStageWithLegacyJsonAsync(
        IServiceScope scope)
    {
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();

        var competition = Competition.Create(new CompetitionName("Legacy awards"), SampleRegulations.Standard(), _clock);
        var regulation = StageRegulation.MaterializeFrom(SampleRegulations.Standard())
            .WithDrawRules(new DrawRules(DrawMode.Random, new SeedingRules(4), new PotRules(2)))
            .WithFinalRankingRules(
                new FinalRankingRules(
                [
                    new FinalRankingPath("FINAL", ProgressionOutcome.Winner, 1),
                    new FinalRankingPath("FINAL", ProgressionOutcome.Loser, 2)
                ]));

        var stage = Stage.Create(competition.Id, new StageName("Final"), regulation, _clock);
        competition.AddStage(stage.Id, _clock);
        competitions.Add(competition);
        stages.Add(stage);
        await unitOfWork.SaveChangesAsync().ConfigureAwait(false);

        var modernJson = StageRegulationJson.Serialize(regulation);
        var legacyJson = modernJson.Replace(
            "\"FinalRankingRules\"",
            "\"PlacementAwardRules\"",
            StringComparison.Ordinal);

        await context.Database.ExecuteSqlRawAsync(
            """
            UPDATE stages
            SET stage_regulation = {0}::jsonb
            WHERE id = {1}
            """,
            legacyJson,
            stage.Id.Value).ConfigureAwait(false);

        using var document = JsonDocument.Parse(legacyJson);
        return (
            stage.Id.Value,
            regulation.FinalRankingRules!,
            document.RootElement.TryGetProperty("DrawRules", out _));
    }

    private async Task<Guid> SeedStageWithoutAwardRulesAsync(IServiceScope scope)
    {
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("No awards"), SampleRegulations.Standard(), _clock);
        var stage = Stage.Create(
            competition.Id,
            new StageName("Groups"),
            StageRegulation.MaterializeFrom(SampleRegulations.Standard()),
            _clock);
        competition.AddStage(stage.Id, _clock);
        competitions.Add(competition);
        stages.Add(stage);
        await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
        return stage.Id.Value;
    }

    private sealed record StageRegulationRow(string Json);
}
