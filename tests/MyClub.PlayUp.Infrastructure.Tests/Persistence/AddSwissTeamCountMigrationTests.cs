// -----------------------------------------------------------------------
// <copyright file="AddSwissTeamCountMigrationTests.cs" company="Stéphane ANDRE">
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
public sealed class AddSwissTeamCountMigrationTests : IAsyncLifetime
{
    private const string PreviousMigration = "20261130181000_SlotsPerRoundEntryUnique";
    private const string TargetMigration = "20261215083852_AddSwissTeamCount";
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    public async Task InitializeAsync() => await _container.StartAsync().ConfigureAwait(false);

    public async Task DisposeAsync() => await _container.DisposeAsync().ConfigureAwait(false);

    [IntegrationFact]
    public async Task Up_then_down_on_an_empty_database_restores_the_previous_schemaAsync()
    {
        await using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var migrator = context.Database.GetService<IMigrator>();

        await migrator.MigrateAsync(PreviousMigration).ConfigureAwait(false);
        var before = await StageColumnsAsync(context).ConfigureAwait(false);

        await migrator.MigrateAsync(TargetMigration).ConfigureAwait(false);
        (await StageColumnsAsync(context).ConfigureAwait(false)).Should().Contain("swiss_team_count");

        await migrator.MigrateAsync(PreviousMigration).ConfigureAwait(false);
        (await StageColumnsAsync(context).ConfigureAwait(false)).Should().Equal(before);
        (await CountAsync(context, $"SELECT count(*)::bigint AS \"Value\" FROM stages")).Should().Be(0);
    }

    [IntegrationFact]
    public async Task Down_removes_swiss_cases_and_leaves_cup_and_groupsAsync()
    {
        await using var provider = BuildProvider();
        Guid cupStageId;
        Guid groupStageId;
        Guid swissStageId;
        Guid cupDrawId;
        List<string> columnsBefore;

        using (var scope = provider.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            var migrator = context.Database.GetService<IMigrator>();
            await migrator.MigrateAsync(TargetMigration).ConfigureAwait(false);
            await context.Database.MigrateAsync().ConfigureAwait(false);

            var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var competition = Competition.Create(new CompetitionName("Mixte"), SampleRegulations.Standard(), _clock);
            competition.AddEntry(TeamId.New(), "Alpha", _clock);
            competition.AddEntry(TeamId.New(), "Beta", _clock);

            var cup = Stage.Create(competition.Id, new StageName("Coupe"), SampleRegulations.Standard(), _clock);
            cup.AddRound("Tour 1", _clock);
            cup.AddSlot("S1");
            cup.AddSlot("S2");
            cup.SeedEntryRoundBracketPairs();
            competition.AddStage(cup.Id, _clock);

            var groups = Stage.Create(competition.Id, new StageName("Groupes"), SampleRegulations.Standard(), _clock);
            groups.AddGroup("A", _clock);
            competition.AddStage(groups.Id, _clock);

            var swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
            swiss.SetSwissSettings(new SwissSettings(3));
            competition.AddStage(swiss.Id, _clock);

            competitions.Add(competition);
            stages.Add(cup);
            stages.Add(groups);
            stages.Add(swiss);
            await unitOfWork.SaveChangesAsync().ConfigureAwait(false);

            cupStageId = cup.Id.Value;
            groupStageId = groups.Id.Value;
            swissStageId = swiss.Id.Value;
            cupDrawId = Guid.CreateVersion7();
            await InsertDrawsOwnerAsync(context, cupStageId).ConfigureAwait(false);
            await InsertDrawAsync(context, cupDrawId, cupStageId, 0).ConfigureAwait(false);

            await migrator.MigrateAsync(PreviousMigration).ConfigureAwait(false);
            await InsertDrawAsync(context, Guid.CreateVersion7(), swissStageId, 2).ConfigureAwait(false);
            columnsBefore = await StageColumnsAsync(context).ConfigureAwait(false);
        }

        using (var scope = provider.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            var migrator = context.Database.GetService<IMigrator>();
            await migrator.MigrateAsync(TargetMigration).ConfigureAwait(false);
            await context.Database.MigrateAsync().ConfigureAwait(false);

            (await CountAsync(context, $"SELECT count(*)::bigint AS \"Value\" FROM draws WHERE kind = 2")).Should()
                .Be(0);
            (await CountAsync(context, $"SELECT count(*)::bigint AS \"Value\" FROM draws WHERE kind = 0")).Should()
                .Be(1);

            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var swiss = await stages.GetByIdForUpdateAsync(new StageId(swissStageId)).ConfigureAwait(false);
            swiss.Should().NotBeNull();
            var matchday = swiss.AddMatchday(1, _clock);
            var fixture = swiss.AddFixture(matchday.Id, _clock);
            var competition = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var loadedCompetition = await competition.GetByIdForUpdateAsync(swiss.CompetitionId).ConfigureAwait(false);
            var alpha = loadedCompetition!.Entries[0].Id;
            var beta = loadedCompetition.Entries[1].Id;
            swiss.ReplaceAffectationAuthoring([alpha, beta], _clock);
            swiss.InstallSwissEntryRound(
                2,
                new Dictionary<string, EntryId> { ["S1"] = alpha, ["S2"] = beta },
                [new SwissEntryRoundFixtureLink(fixture.Id, "P1")]);
            swiss.AssignEntryToSlot("S1", alpha, CompetitionStructureFixture.For(swiss, [swiss]), _clock);
            swiss.SwissSettings!.TeamCount.Should().Be(2);
            var swissDrawId = Guid.CreateVersion7();
            await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
            await InsertDrawsOwnerAsync(context, swissStageId).ConfigureAwait(false);
            await InsertDrawAsync(context, swissDrawId, swissStageId, 0).ConfigureAwait(false);
            (await CountAsync(context,
                $"SELECT swiss_team_count::bigint AS \"Value\" FROM stages WHERE id = {swissStageId}")).Should().Be(2);
        }

        using (var scope = provider.CreateScope())
        {
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var reloaded = await stages.GetByIdForUpdateAsync(new StageId(swissStageId)).ConfigureAwait(false);
            reloaded!.SwissSettings!.TeamCount.Should().Be(2);
            reloaded.Slots.Should().HaveCount(2);
            reloaded.BracketPairs.Should().ContainSingle();
            reloaded.DirectAssignments.Should().ContainSingle();
            reloaded.Matchdays.Should().ContainSingle();
            reloaded.Matchdays[0].Fixtures.Should().ContainSingle(fixture => fixture.BracketPairKey == "P1");
        }

        using (var scope = provider.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            var migrator = context.Database.GetService<IMigrator>();
            await migrator.MigrateAsync(PreviousMigration).ConfigureAwait(false);

            (await StageColumnsAsync(context).ConfigureAwait(false)).Should().Equal(columnsBefore);
            (await CountAsync(context,
                $"SELECT count(*)::bigint AS \"Value\" FROM slots WHERE stage_id = {swissStageId}")).Should().Be(0);
            (await CountAsync(context,
                    $"SELECT count(*)::bigint AS \"Value\" FROM stage_bracket_pairs WHERE stage_id = {swissStageId}"))
                .Should().Be(0);
            (await CountAsync(context,
                    $"SELECT count(*)::bigint AS \"Value\" FROM stage_direct_assignments WHERE stage_id = {swissStageId}"))
                .Should().Be(0);
            (await CountAsync(context,
                $"SELECT count(*)::bigint AS \"Value\" FROM draws WHERE stage_id = {swissStageId}")).Should().Be(0);
            (await CountAsync(
                context,
                $"""
                 SELECT count(*)::bigint AS "Value" FROM fixtures
                 WHERE matchday_id IN (SELECT id FROM matchdays WHERE stage_id = {swissStageId})
                   AND bracket_pair_key IS NOT NULL
                 """)).Should().Be(0);

            (await CountAsync(context,
                $"SELECT count(*)::bigint AS \"Value\" FROM slots WHERE stage_id = {cupStageId}")).Should().Be(2);
            (await CountAsync(context,
                    $"SELECT count(*)::bigint AS \"Value\" FROM stage_bracket_pairs WHERE stage_id = {cupStageId}"))
                .Should().Be(1);
            (await CountAsync(context, $"SELECT count(*)::bigint AS \"Value\" FROM draws WHERE id = {cupDrawId}"))
                .Should().Be(1);
            (await CountAsync(context,
                $"SELECT count(*)::bigint AS \"Value\" FROM groups WHERE stage_id = {groupStageId}")).Should().Be(1);

            (await CountAsync(context, $"SELECT count(*)::bigint AS \"Value\" FROM stages")).Should().Be(3);
            (await CountAsync(context,
                    $"SELECT count(*)::bigint AS \"Value\" FROM stages WHERE swiss_round_count IS NOT NULL")).Should()
                .Be(1);
        }
    }

    private static async Task InsertDrawsOwnerAsync(PlayUpDbContext context, Guid stageId) =>
        await context.Database.ExecuteSqlRawAsync("INSERT INTO stage_draws (stage_id) VALUES ({0})", stageId)
            .ConfigureAwait(false);

    private static async Task InsertDrawAsync(PlayUpDbContext context, Guid drawId, Guid stageId, int kind) =>
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO draws (id, stage_id, kind, status, resolution, sort_order, inputs_intent) VALUES ({0}, {1}, {2}, 0, '{{}}'::jsonb, 0, 0)",
            drawId,
            stageId,
            kind).ConfigureAwait(false);

    private static Task<long> CountAsync(PlayUpDbContext context, FormattableString sql) =>
        context.Database.SqlQuery<long>(sql).SingleAsync();

    private static Task<List<string>> StageColumnsAsync(PlayUpDbContext context) =>
        context.Database.SqlQuery<string>(
            $"""
             SELECT column_name::text AS "Value"
             FROM information_schema.columns
             WHERE table_schema = 'public' AND table_name = 'stages'
             ORDER BY column_name
             """).ToListAsync();

    private ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(_container.GetConnectionString());
        return services.BuildServiceProvider(true);
    }
}
