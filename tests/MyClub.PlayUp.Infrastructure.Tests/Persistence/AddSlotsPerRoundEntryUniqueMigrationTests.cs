// -----------------------------------------------------------------------
// <copyright file="AddSlotsPerRoundEntryUniqueMigrationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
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
public sealed class AddSlotsPerRoundEntryUniqueMigrationTests : IAsyncLifetime
{
    private const string SchemaBeforePerRound = "20261129233550_AddCupTreeRoundNumber";

    private const string PerRoundMigration = "20261130181000_SlotsPerRoundEntryUnique";

    private const string CurrentEfModelMigration = "20261222231001_RenameStageRegulationPlacementAwardRulesToFinalRankingRules";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18")
        .Build();

    public async Task InitializeAsync() => await _container.StartAsync().ConfigureAwait(false);

    public async Task DisposeAsync() => await _container.DisposeAsync().ConfigureAwait(false);

    [IntegrationFact]
    public async Task Up_replaces_stage_wide_unique_with_per_group_constraintAsync()
    {
        await MigrateToAsync(PerRoundMigration).ConfigureAwait(false);

        using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();

        var rows = await context.Database
            .SqlQueryRaw<ConstraintRow>(
                """
                SELECT
                    c.conname AS "Name",
                    c.condeferrable AS "Deferrable",
                    c.condeferred AS "Deferred",
                    array_to_string(ARRAY_AGG(a.attname ORDER BY u.ordinality), ',') AS "Columns"
                FROM pg_constraint AS c
                JOIN pg_class AS rel ON rel.oid = c.conrelid
                JOIN unnest(c.conkey) WITH ORDINALITY AS u(attnum, ordinality) ON true
                JOIN pg_attribute AS a ON a.attrelid = c.conrelid AND a.attnum = u.attnum
                WHERE rel.relname = 'slots'
                  AND c.contype = 'u'
                  AND c.conname = 'AK_slots_stage_entry_group'
                GROUP BY c.conname, c.condeferrable, c.condeferred
                """)
            .ToListAsync()
            .ConfigureAwait(false);

        rows.Should().ContainSingle();
        rows[0].Columns.Should().Be("stage_id,entry_uniqueness_group,entry_id");
        rows[0].Deferrable.Should().BeTrue();

        var legacy = await context.Database
            .SqlQueryRaw<ConstraintCountRow>(
                """
                SELECT COUNT(*)::int AS "Count"
                FROM pg_constraint AS c
                JOIN pg_class AS rel ON rel.oid = c.conrelid
                WHERE rel.relname = 'slots'
                  AND c.conname = 'AK_slots_stage_id_entry_id'
                """)
            .SingleAsync()
            .ConfigureAwait(false);
        legacy.Count.Should().Be(0);
    }

    [IntegrationFact]
    public async Task Down_restores_stage_wide_uniqueAsync()
    {
        await MigrateToAsync(PerRoundMigration).ConfigureAwait(false);
        using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var migrator = context.Database.GetService<IMigrator>();
        await migrator.MigrateAsync(SchemaBeforePerRound).ConfigureAwait(false);

        var restored = await context.Database
            .SqlQueryRaw<ConstraintRow>(
                """
                SELECT
                    c.conname AS "Name",
                    c.condeferrable AS "Deferrable",
                    c.condeferred AS "Deferred",
                    array_to_string(ARRAY_AGG(a.attname ORDER BY u.ordinality), ',') AS "Columns"
                FROM pg_constraint AS c
                JOIN pg_class AS rel ON rel.oid = c.conrelid
                JOIN unnest(c.conkey) WITH ORDINALITY AS u(attnum, ordinality) ON true
                JOIN pg_attribute AS a ON a.attrelid = c.conrelid AND a.attnum = u.attnum
                WHERE rel.relname = 'slots'
                  AND c.contype = 'u'
                  AND c.conname = 'AK_slots_stage_id_entry_id'
                GROUP BY c.conname, c.condeferrable, c.condeferred
                """)
            .ToListAsync()
            .ConfigureAwait(false);

        restored.Should().ContainSingle();
        restored[0].Columns.Should().Be("stage_id,entry_id");
    }

    [IntegrationFact]
    public async Task Up_backfills_entry_uniqueness_groups_from_cup_shape_without_manual_sqlAsync()
    {
        var seed = await SeedLegacyStagesBeforePerRoundMigrationAsync().ConfigureAwait(false);

        using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var groups = await context.Database
            .SqlQueryRaw<SlotGroupRow>(
                """
                SELECT st.name AS "StageName", s.slot_key AS "SlotKey", s.entry_uniqueness_group AS "EntryUniquenessGroup"
                FROM slots AS s
                INNER JOIN stages AS st ON st.id = s.stage_id
                WHERE s.stage_id IN ({0}, {1}, {2})
                ORDER BY st.name, s.slot_key
                """,
                seed.TreeStageId.Value,
                seed.TreeWithThirdStageId.Value,
                seed.NonTreeStageId.Value)
            .ToListAsync()
            .ConfigureAwait(false);

        groups.Should().Contain(row => row.StageName == "Tree" && row.SlotKey == "S1" && row.EntryUniquenessGroup == 1);
        groups.Should().Contain(row =>
            row.StageName == "Tree" && row.SlotKey == "T2-S1" && row.EntryUniquenessGroup == 2);
        groups.Should().Contain(row =>
            row.StageName == "Tree" && row.SlotKey == "T3-S1" && row.EntryUniquenessGroup == 3);
        groups.Should().Contain(row =>
            row.StageName == "Tree3P" && row.SlotKey == "PF-S1" && row.EntryUniquenessGroup == 0);
        groups.Should().Contain(row =>
            row.StageName == "Mono" && row.SlotKey == "MONO-A" && row.EntryUniquenessGroup == -1);
        groups.Should().Contain(row =>
            row.StageName == "Mono" && row.SlotKey == "MONO-B" && row.EntryUniquenessGroup == -1);
    }

    [IntegrationFact]
    public async Task Up_allows_same_entry_on_different_round_groups_on_cup_treeAsync()
    {
        var (stageId, entryId) = await SeedLegacyCupTreeSlotsBeforePerRoundMigrationAsync().ConfigureAwait(false);

        using var scope = CreateScope();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var clock = new FakeClock(new DateTimeOffset(2026, 11, 30, 8, 30, 0, TimeSpan.Zero));
        var stage = (await stages.GetByIdForUpdateAsync(stageId).ConfigureAwait(false))!;
        stage.AddResolvedPopulationEntry(entryId, clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("S1", entryId, clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("T2-S1", entryId, clock, ResolutionProvenance.Unverified());
        await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
    }

    [IntegrationFact]
    public async Task Up_refuses_same_entry_twice_in_one_round_groupAsync()
    {
        var (stageId, entryId) = await SeedLegacyCupTreeSlotsBeforePerRoundMigrationAsync().ConfigureAwait(false);

        using var scope = CreateScope();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var clock = new FakeClock(new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero));
        var stage = (await stages.GetByIdForUpdateAsync(stageId).ConfigureAwait(false))!;
        stage.AddResolvedPopulationEntry(entryId, clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("S1", entryId, clock, ResolutionProvenance.Unverified());

        var act = () => stage.AssignEntryToSlot("S2", entryId, CompetitionStructureFixture.For(stage, [stage]), clock);
        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.DuplicateEntry);
    }

    [IntegrationFact]
    public async Task Up_refuses_same_entry_twice_in_one_round_group_at_persistenceAsync()
    {
        var (stageId, entryId) = await SeedLegacyCupTreeSlotsBeforePerRoundMigrationAsync().ConfigureAwait(false);

        using var scope = CreateScope();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var stage = (await stages.GetByIdForUpdateAsync(stageId).ConfigureAwait(false))!;
        var s1 = stage.FindSlot("S1")!;
        var s2 = stage.FindSlot("S2")!;
        context.Entry(s1).Property(nameof(Slot.EntryId)).CurrentValue = entryId;
        context.Entry(s2).Property(nameof(Slot.EntryId)).CurrentValue = entryId;

        var act = async () => await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
        await act.Should().ThrowAsync<ApplicationFailureException>()
            .Where(exception => exception.Code == ApplicationErrorCodes.SlotEntryUniqueConflict)
            .ConfigureAwait(false);
    }

    private async Task<(StageId StageId, EntryId EntryId)> SeedLegacyCupTreeSlotsBeforePerRoundMigrationAsync()
    {
        var seed = await SeedLegacyStagesBeforePerRoundMigrationAsync().ConfigureAwait(false);
        return (seed.TreeStageId, EntryId.New());
    }

    private async Task<LegacyStageSeed> SeedLegacyStagesBeforePerRoundMigrationAsync()
    {
        await MigrateToAsync(SchemaBeforePerRound).ConfigureAwait(false);

        var treeStageId = StageId.New();
        var treeWithThirdStageId = StageId.New();
        var nonTreeStageId = StageId.New();
        var competitionId = CompetitionId.New();
        using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var regulationJson = RegulationJson.Serialize(SampleRegulations.Standard());
        var stageRegulationJson = StageRegulationJson.Serialize(
            StageRegulation.MaterializeFrom(SampleRegulations.Standard(), false));
        var defaultsJson = DefaultsBindingJson.Serialize(DefaultsBinding.AllBound(false));
        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO competitions (id, name, regulation, status)
            VALUES ({0}, 'Legacy', {1}::jsonb, 0);
            INSERT INTO stages (
                id, competition_id, name, status, match_generation_format, stage_regulation, defaults_binding, cup_shape)
            VALUES
                ({2}, {0}, 'Tree', 0, 0, {4}::jsonb, {5}::jsonb, '12:3:False'),
                ({3}, {0}, 'Tree3P', 0, 0, {4}::jsonb, {5}::jsonb, '4:3:True'),
                ({6}, {0}, 'Mono', 0, 0, {4}::jsonb, {5}::jsonb, NULL);
            INSERT INTO slots (stage_id, slot_key)
            VALUES
                ({2}, 'S1'),
                ({2}, 'S2'),
                ({2}, 'T2-S1'),
                ({2}, 'T3-S1'),
                ({3}, 'S1'),
                ({3}, 'PF-S1'),
                ({6}, 'MONO-A'),
                ({6}, 'MONO-B');
            """,
            competitionId.Value,
            regulationJson,
            treeStageId.Value,
            treeWithThirdStageId.Value,
            stageRegulationJson,
            defaultsJson,
            nonTreeStageId.Value).ConfigureAwait(false);

        await MigrateToAsync(PerRoundMigration).ConfigureAwait(false);
        await MigrateToAsync(CurrentEfModelMigration).ConfigureAwait(false);

        return new LegacyStageSeed(treeStageId, treeWithThirdStageId, nonTreeStageId);
    }

    private async Task MigrateToAsync(string targetMigration)
    {
        using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var migrator = context.Database.GetService<IMigrator>();
        await migrator.MigrateAsync(targetMigration).ConfigureAwait(false);
    }

    private IServiceScope CreateScope()
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(_container.GetConnectionString());
        return services.BuildServiceProvider(true).CreateScope();
    }

    [SuppressMessage("Performance", "CA1812", Justification = "Query projection")]
    [SuppressMessage("ReSharper", "ClassNeverInstantiated.Local", Justification = "Query projection.")]
    [SuppressMessage("ReSharper", "UnusedAutoPropertyAccessor.Local", Justification = "Query projection.")]
    [SuppressMessage("ReSharper", "UnusedMember.Local", Justification = "Query projection.")]
    [SuppressMessage("ReSharper", "AutoPropertyCanBeMadeGetOnly.Local", Justification = "Query projection.")]
    private sealed class ConstraintRow
    {
        public string Name { get; init; } = string.Empty;

        public bool Deferrable { get; init; }

        public bool Deferred { get; init; }

        public string Columns { get; init; } = string.Empty;
    }

    [SuppressMessage("Performance", "CA1812", Justification = "Query projecton")]
    [SuppressMessage("ReSharper", "ClassNeverInstantiated.Local", Justification = "Query projection.")]
    [SuppressMessage("ReSharper", "UnusedAutoPropertyAccessor.Local", Justification = "Query projection.")]
    private sealed class ConstraintCountRow
    {
        public int Count { get; init; }
    }

    [SuppressMessage("Performance", "CA1812", Justification = "Query projection")]
    [SuppressMessage("ReSharper", "ClassNeverInstantiated.Local", Justification = "Query projection.")]
    [SuppressMessage("ReSharper", "UnusedAutoPropertyAccessor.Local", Justification = "Query projection.")]
    [SuppressMessage("ReSharper", "AutoPropertyCanBeMadeGetOnly.Local", Justification = "Query projection.")]
    private sealed class SlotGroupRow
    {
        public string StageName { get; init; } = string.Empty;

        public string SlotKey { get; init; } = string.Empty;

        public int EntryUniquenessGroup { get; init; }
    }

    [SuppressMessage("ReSharper", "NotAccessedPositionalProperty.Local", Justification = "Migration seed shape.")]
    private readonly record struct LegacyStageSeed(
        StageId TreeStageId,
        StageId TreeWithThirdStageId,
        StageId NonTreeStageId);
}
