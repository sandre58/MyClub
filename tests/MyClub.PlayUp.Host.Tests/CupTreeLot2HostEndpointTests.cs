// -----------------------------------------------------------------------
// <copyright file="CupTreeLot2HostEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class CupTreeLot2HostEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 30, 19, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Cup_tree_materialize_apply_progression_and_start_persistAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedCupTreeAsync(factory);
        using var client = factory.CreateClient();

        await HostSeedCupTreeEntriesAsync(factory, stageId);

        using (var prepare = await client.PostAsync(HostUris.Prepare(stageId), content: null))
        {
            prepare.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var materialize = await client.PostAsJsonAsync(
                   HostUris.MaterializeFromSlots(stageId),
                   new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true)))
        {
            materialize.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var start = await client.PostAsync(HostUris.Start(stageId), content: null))
        {
            start.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        FixtureId fixtureId;
        using (var scope = factory.Services.CreateScope())
        {
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var stage = await stages.GetByIdForUpdateAsync(stageId);
            stage!.Status.Should().Be(StageStatus.Running);
            var fixture = stage.FindFixtureByBracketPairKey("P1")!;
            fixtureId = fixture.Id;
            var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
                .ListByStageForUpdateAsync(stageId);
            var match = matches.Single(matchCandidate => fixture.MatchIds.Contains(matchCandidate.Id));
            match.Start(_clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
            ApplyProgressionOutcome.Execute(
                stage,
                fixtureId,
                [match],
                [stage],
                scope.ServiceProvider.GetRequiredService<IClock>());
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        using (var scope = factory.Services.CreateScope())
        {
            var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
                .GetByIdForUpdateAsync(stageId);
            stage!.FindSlot("T2-S1")!.EntryId.Should().NotBeNull();
            stage.Status.Should().Be(StageStatus.Running);
        }
    }

    private async Task<StageId> SeedCupTreeAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Cup tree lot2", _clock).WithTeams(8);
        situation.WithStructure(StructureIntent.CupTree(4, 2, thirdPlaceEnabled: false));
        var stage = situation.RequirePrimaryStage();
        stage.ReplaceRegulation(
            stage.Regulation.WithTieFormat(new TieFormat(TieFormat.SingleLeg, aggregateScoring: false)),
            _clock);
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return stage.Id;
    }

    private static async Task HostSeedCupTreeEntriesAsync(PlayUpWebApplicationFactory factory, StageId stageId)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var stage = (await stages.GetByIdForUpdateAsync(stageId))!;
        var competition = (await competitions.GetByIdForUpdateAsync(stage.CompetitionId))!;
        var entries = competition.Entries.ToArray();
        stage.ReplaceAffectationAuthoring(entries.Select(entry => entry.Id).ToArray(), clock);
        for (var i = 0; i < 8; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i].Id, clock);
        }

        await unitOfWork.SaveChangesAsync();
    }

    private static class HostUris
    {
        public static Uri Prepare(StageId stageId) =>
            new($"/stages/{stageId.Value}/prepare", UriKind.Relative);

        public static Uri MaterializeFromSlots(StageId stageId) =>
            new($"/stages/{stageId.Value}/matches/materialize-from-slots", UriKind.Relative);

        public static Uri Start(StageId stageId) =>
            new($"/stages/{stageId.Value}/start", UriKind.Relative);
    }
}
