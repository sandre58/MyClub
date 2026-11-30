// -----------------------------------------------------------------------
// <copyright file="CrossPhaseGuardPersistenceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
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
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18")
        .Build();

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 29, 23, 45, 0, TimeSpan.Zero));

    public async Task InitializeAsync() => await _container.StartAsync().ConfigureAwait(false);

    public async Task DisposeAsync() => await _container.DisposeAsync().ConfigureAwait(false);

    [IntegrationFact]
    public async Task RemoveSlot_after_reload_fails_closed_with_incomplete_competition_stagesAsync()
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(_container.GetConnectionString());
        await using var provider = services.BuildServiceProvider(validateScopes: true);

        var competitionId = CompetitionId.New();
        var downstreamId = StageId.New();
        StageId sourceId = StageId.New();

        using (var scope = provider.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            await context.Database.MigrateAsync().ConfigureAwait(false);

            var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var competition = Competition.Create(new CompetitionName("Cross-phase"), SampleRegulations.Standard(), _clock);
            competitionId = competition.Id;
            var source = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), sourceId, _clock);
            source.AddRound("QF", _clock);
            source.AddSlot("KO-A");
            source.AddSlot("KO-B");
            source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
            source.AddFixture(source.Rounds[0].Id, _clock, "KO-A", "KO-B", "P1");

            var downstream = Stage.Create(competition.Id, new StageName("SF"), SampleRegulations.Standard(), downstreamId, _clock);
            downstream.AddSlot("SF1-A");
            competition.AddStage(source.Id, _clock);
            competition.AddStage(downstream.Id, _clock);
            downstreamId = downstream.Id;
            source.ReplaceProgressionRules(
                new ProgressionRules(
                [
                    new ProgressionPath(
                        "P1",
                        ProgressionOutcome.Winner,
                        new ProgressionDestination(downstream.Id, "SF1-A"))
                ]),
                _clock,
                [source, downstream]);

            competitions.Add(competition);
            stages.Add(source);
            stages.Add(downstream);
            await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
        }

        using (var scope = provider.CreateScope())
        {
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var reloadedSource = await stages.GetByIdForUpdateAsync(sourceId).ConfigureAwait(false);
            var reloaded = await stages.GetByIdForUpdateAsync(downstreamId).ConfigureAwait(false);
            reloadedSource.Should().NotBeNull();
            reloaded.Should().NotBeNull();
            Stage.SyncInboundProgressionRegistries([reloadedSource!, reloaded!]);

            var act = () => reloaded!.RemoveSlot("SF1-A", [reloaded]);

            act.Should().Throw<DomainException>()
                .Which.Code.Should().Be(StageErrorCodes.InvalidConfiguration);
        }
    }
}
