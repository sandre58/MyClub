// -----------------------------------------------------------------------
// <copyright file="CrossPhaseGuardPersistenceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.Tests.Common;
using Testcontainers.PostgreSql;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

[Trait("Category", "Integration")]
public sealed class CrossPhaseGuardPersistenceTests : IAsyncLifetime
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 29, 23, 45, 0, TimeSpan.Zero));

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18")
        .Build();

    public async Task InitializeAsync() => await _container.StartAsync().ConfigureAwait(false);

    public async Task DisposeAsync() => await _container.DisposeAsync().ConfigureAwait(false);

    [IntegrationFact]
    public async Task AssignEntryToSlot_after_reload_refuses_fed_slot_via_application_pipelineAsync()
    {
        var (_, _, downstreamId, entryId) = await SeedCrossPhaseProgressionAsync().ConfigureAwait(false);

        using var scope = CreateScope();
        var executor = CreateExecutor(scope);

        var act = async () => await executor
            .AssignEntryToSlotAsync(downstreamId, "SF1-A", entryId, null)
            .ConfigureAwait(false);

        var assertion = await act.Should().ThrowAsync<DomainException>().ConfigureAwait(false);
        assertion.Which.Code.Should().Be(StageErrorCodes.SlotFeedConflict);
    }

    [IntegrationFact]
    public async Task AssignEntryToSlot_after_reload_allows_unfed_slot_with_full_competition_contextAsync()
    {
        var (_, _, downstreamId, entryA) = await SeedCrossPhaseProgressionAsync().ConfigureAwait(false);
        var entryB = EntryId.New();

        using (var scope = CreateScope())
        {
            var stageRepository = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var downstream = await stageRepository.GetByIdForUpdateAsync(downstreamId).ConfigureAwait(false);
            downstream!.ReplaceManualEntries([entryA, entryB], _clock);
            await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
        }

        using var assignScope = CreateScope();
        var executor = CreateExecutor(assignScope);

        await executor
            .AssignEntryToSlotAsync(downstreamId, "SF1-B", entryB, null)
            .ConfigureAwait(false);

        using var verifyScope = CreateScope();
        var stageRepositoryReloaded = verifyScope.ServiceProvider.GetRequiredService<IStageRepository>();
        var reloaded = await stageRepositoryReloaded.GetByIdForUpdateAsync(downstreamId).ConfigureAwait(false);
        reloaded!.FindSlot("SF1-B")!.EntryId.Should().Be(entryB);
    }

    [IntegrationFact]
    public async Task RemoveSlot_after_reload_refuses_inbound_via_peer_rules_after_executor_progression_replaceAsync()
    {
        var (competitionId, sourceId, downstreamId, _) = await SeedCrossPhaseProgressionAsync().ConfigureAwait(false);

        using (var pipelineScope = CreateScope())
        {
            var executor = CreateExecutor(pipelineScope);
            await executor
                .ReplaceStageProgressionRulesAsync(
                    sourceId,
                    [
                        new ProgressionPathSpec(
                            "P1",
                            ProgressionOutcome.Winner,
                            downstreamId,
                            "SF1-A")
                    ])
                .ConfigureAwait(false);
        }

        using var scope = CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stageRepository = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var competition = await competitions.GetByIdForUpdateAsync(competitionId).ConfigureAwait(false);
        competition.Should().NotBeNull();
        var reloaded = await stageRepository.GetByIdsForUpdateAsync(competition.StageIds).ConfigureAwait(false);
        reloaded.Should().HaveCount(2);

        var act = () => reloaded.First(stage => stage.Id == downstreamId)
            .RemoveSlot("SF1-A", CompetitionStructureFixture.For(reloaded.First(stage => stage.Id == downstreamId), reloaded));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.SlotReferenced);
    }

    private async Task<(CompetitionId CompetitionId, StageId SourceId, StageId DownstreamId, EntryId EntryId)>
        SeedCrossPhaseProgressionAsync()
    {
        using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        await context.Database.MigrateAsync().ConfigureAwait(false);

        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stageRepository = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Cross-phase"), SampleRegulations.Standard(), _clock);
        var source = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        source.AddRound("QF", _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        source.AddFixture(source.Rounds[0].Id, _clock, "KO-A", "KO-B", "P1");

        var downstream = Stage.Create(competition.Id, new StageName("SF"), SampleRegulations.Standard(), _clock);
        downstream.AddSlot("SF1-A");
        downstream.AddSlot("SF1-B");
        var entryId = EntryId.New();
        downstream.ReplaceManualEntries([entryId], _clock);
        competition.AddStage(source.Id, _clock);
        competition.AddStage(downstream.Id, _clock);

        var competitionStages = new List<Stage> { source, downstream };
        CompetitionStructureFixture.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            competitionStages);

        competitions.Add(competition);
        stageRepository.Add(source);
        stageRepository.Add(downstream);
        await unitOfWork.SaveChangesAsync().ConfigureAwait(false);

        return (competition.Id, source.Id, downstream.Id, entryId);
    }

    private IServiceScope CreateScope()
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(_container.GetConnectionString());
        var provider = services.BuildServiceProvider(true);
        return provider.CreateScope();
    }

    private UseCaseExecutor CreateExecutor(IServiceScope scope) =>
        new(
            scope.ServiceProvider.GetRequiredService<IStageRepository>(),
            scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>(),
            scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>(),
            scope.ServiceProvider.GetRequiredService<IStageStandingPenaltiesRepository>(),
            scope.ServiceProvider.GetRequiredService<IMatchRepository>(),
            scope.ServiceProvider.GetRequiredService<ICompetitionRepository>(),
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
            _clock,
            new PermissiveMediaReferenceChecker(),
            VersionSevenIdentityGenerator.Instance,
            new SystemRandomSource(),
            NullLogger<UseCaseExecutor>.Instance);

    private sealed class PermissiveMediaReferenceChecker : IMediaReferenceChecker
    {
        [SuppressMessage("ReSharper", "UnusedParameter.Local", Justification = "Permissive test double.")]
        public Task<bool> ExistsAsync(Guid mediaId, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }
}
