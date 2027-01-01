// -----------------------------------------------------------------------
// <copyright file="ProgressionFromDestinationEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-1")]
[Trait("Category", "Integration")]
public sealed class ProgressionFromDestinationEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 29, 10, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Structure_and_overview_apply_progression_toward_populationAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedCupIntoPopulationAsync(factory);
        using var client = factory.CreateClient();

        using var structure = await client.GetAsync($"/api/competitions/{seed.CompetitionId.Value}/structure");
        structure.StatusCode.Should().Be(HttpStatusCode.OK);
        var view = await structure.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        var destination = view!.Stages.Should().ContainSingle(stage => stage.StageId == seed.DestinationId.Value).Subject;
        destination.ApplicableProgressionSources.Should().ContainSingle()
            .Which.FixtureIds.Should().Equal(seed.FixtureId.Value);

        using var overview = await client.GetAsync($"/api/competitions/{seed.CompetitionId.Value}/overview");
        overview.StatusCode.Should().Be(HttpStatusCode.OK);
        var overviewView = await overview.Content.ReadFromJsonAsync<OverviewViewDto>(HostJson.Options);
        overviewView!.AvailableActions.Should().Contain(action =>
            action.Code == OverviewAssembler.ActionApplyProgression
            && action.FixtureId == seed.FixtureId.Value
            && action.MatchId == seed.Match.Id.Value);

        using var applied = await client.PostAsync(
            $"/api/stages/{seed.SourceId.Value}/fixtures/{seed.FixtureId.Value}/apply-progression",
            content: null);
        applied.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var after = await client.GetAsync($"/api/competitions/{seed.CompetitionId.Value}/structure");
        var afterView = await after.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        afterView!.Stages.Should().ContainSingle(stage => stage.StageId == seed.DestinationId.Value)
            .Which.ApplicableProgressionSources.Should().BeNullOrEmpty();
    }

    [IntegrationFact]
    public async Task Structure_applies_progression_toward_groupAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedCupIntoGroupAsync(factory);
        using var client = factory.CreateClient();

        using var structure = await client.GetAsync($"/api/competitions/{seed.CompetitionId.Value}/structure");
        var view = await structure.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        view!.Stages.Should().ContainSingle(stage => stage.StageId == seed.DestinationId.Value)
            .Which.ApplicableProgressionSources.Should().ContainSingle();

        using var applied = await client.PostAsync(
            $"/api/stages/{seed.SourceId.Value}/fixtures/{seed.FixtureId.Value}/apply-progression",
            content: null);
        applied.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [IntegrationFact]
    public async Task Completed_destination_refuses_progressionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedCupIntoPopulationAsync(factory);
        using (var scope = factory.Services.CreateScope())
        {
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var destination = await stages.GetByIdForUpdateAsync(seed.DestinationId);
            destination!.Prepare(_clock);
            destination.Start(_clock, []);
            destination.Complete(_clock);
            await unitOfWork.SaveChangesAsync();
        }

        using var client = factory.CreateClient();
        using var structure = await client.GetAsync($"/api/competitions/{seed.CompetitionId.Value}/structure");
        var view = await structure.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        view!.Stages.Should().ContainSingle(stage => stage.StageId == seed.DestinationId.Value)
            .Which.ApplicableProgressionSources.Should().BeNullOrEmpty();

        using var refused = await client.PostAsync(
            $"/api/stages/{seed.SourceId.Value}/fixtures/{seed.FixtureId.Value}/apply-progression",
            content: null);
        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    private async Task<Seed> SeedCupIntoPopulationAsync(PlayUpWebApplicationFactory factory) =>
        await SeedCupAsync(factory, group: false);

    private async Task<Seed> SeedCupIntoGroupAsync(PlayUpWebApplicationFactory factory) =>
        await SeedCupAsync(factory, group: true);

    private async Task<Seed> SeedCupAsync(PlayUpWebApplicationFactory factory, bool group)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName(group ? "Dest Group" : "Dest Population"), SampleRegulations.Standard(), _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        competitions.Add(competition);

        var source = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        source.AddRound("First round", _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        competition.AddStage(source.Id, _clock);

        var destination = Stage.Create(competition.Id, new StageName("Next"), SampleRegulations.Standard(), _clock);
        destination.AddMatchday(1, _clock);
        GroupId? groupId = null;
        if (group)
        {
            groupId = destination.AddGroup("A", _clock).Id;
        }

        competition.AddStage(destination.Id, _clock);
        source.ApplyResolvedEntry("KO-A", home.Id, _clock, ResolutionProvenance.Unverified());
        source.ApplyResolvedEntry("KO-B", away.Id, _clock, ResolutionProvenance.Unverified());
        var destinationPath = group
            ? PathDestination.ForGroup(destination.Id, groupId!.Value)
            : PathDestination.ForPopulation(destination.Id);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1", ProgressionOutcome.Winner, destinationPath)
            ]),
            _clock,
            [source, destination]);
        var fixture = source.AddFixture(source.Rounds[0].Id, _clock, "KO-A", "KO-B", "P1");
        var match = Match.Create(competition.Id, source.Id, home.Id, away.Id, _clock);
        source.AttachMatch(fixture.Id, match.Id, 1, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        matches.Add(match);
        stages.Add(source);
        stages.Add(destination);
        competition.Prepare(_clock);
        competition.Start(_clock);
        await unitOfWork.SaveChangesAsync();
        return new Seed(competition.Id, source.Id, destination.Id, fixture.Id, match);
    }

    private sealed record Seed(
        CompetitionId CompetitionId,
        StageId SourceId,
        StageId DestinationId,
        FixtureId FixtureId,
        Match Match);
}
