// -----------------------------------------------------------------------
// <copyright file="StageSaveRowSyncQueryCountPersistenceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Data.Common;
using FluentAssertions;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

/// <summary>
/// SaveChanges syncs fixture_attachments for every fixture of a tracked stage: one SELECT for the whole stage, not one
/// per fixture (every write that tracked a cup stage paid one query per fixture).
/// </summary>
[Collection("postgres")]
[Trait("Category", "Integration")]
public sealed class StageSaveRowSyncQueryCountPersistenceTests(PostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Saving_a_tracked_cup_stage_loads_its_fixture_attachments_in_one_queryAsync()
    {
        var stageId = await SeedMaterializedCupAsync();
        var counter = new SqlTextRecorder();

        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(fixture.ConnectionString, options => options.AddInterceptors(counter));
        using var scope = services.BuildServiceProvider(validateScopes: true).CreateScope();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId);
        stage.Should().NotBeNull();
        stage.Rounds.SelectMany(round => round.Fixtures).Should().HaveCountGreaterThanOrEqualTo(4);

        counter.Texts.Clear();
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

        counter.Texts.Count(text => text.Contains("FROM fixture_attachments", StringComparison.Ordinal))
            .Should().Be(1, "the interceptor syncs every stored fixture of the stage from a single query");
        counter.Texts.Count(text => text.Contains("FROM group_entries", StringComparison.Ordinal))
            .Should().Be(0, "a cup stage has no groups to sync");
    }

    private async Task<StageId> SeedMaterializedCupAsync()
    {
        using var scope = fixture.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Attachment sync"), SampleRegulations.Standard(), _clock);
        foreach (var name in new[] { "A", "B", "C", "D", "E", "F", "G", "H" })
        {
            AddEntry.Execute(competition, name, _clock);
        }

        competitions.Add(competition);
        var (stage, _, _) = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(8), _clock, [], new Dictionary<StageId, StageDraws>());
        stages.Add(stage);
        var entries = competition.Entries.Select(entry => entry.Id).ToArray();
        for (var index = 0; index < entries.Length; index++)
        {
            stage.ApplyResolvedEntry(stage.Slots[index].SlotKey, entries[index], _clock, ResolutionProvenance.NonVerifiee());
        }

        await unitOfWork.SaveChangesAsync();

        stage.Prepare(_clock);
        var materialized = MaterializeCupFromOccupiedSlots.Execute(competition, stage, new StageDraws(stage.Id), [], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>(), planEntireRound: true);
        foreach (var match in materialized.CreatedMatches)
        {
            matches.Add(match);
        }

        await unitOfWork.SaveChangesAsync();
        return stage.Id;
    }

    private sealed class SqlTextRecorder : DbCommandInterceptor
    {
        public List<string> Texts { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Texts.Add(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result)
        {
            Texts.Add(command.CommandText);
            return base.ReaderExecuting(command, eventData, result);
        }
    }
}
