// -----------------------------------------------------------------------
// <copyright file="QualificationFromDestinationEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
public sealed class QualificationFromDestinationEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 29, 10, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Structure_apply_refuses_open_matches_then_places_the_slotAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsIntoCupAsync(factory, finish: false);
        using var client = factory.CreateClient();

        using var before = await client.GetAsync($"/api/competitions/{seed.CompetitionId.Value}/structure");
        before.StatusCode.Should().Be(HttpStatusCode.OK);
        var beforeView = await before.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        var cupBefore = beforeView!.Stages.Should().ContainSingle(stage => stage.StageId == seed.CupId.Value).Subject;
        cupBefore.ApplicableQualificationSources.Should().BeNullOrEmpty();

        using var refused = await client.PostAsync(
            $"/api/stages/{seed.GroupsId.Value}/qualification/apply",
            content: null);
        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(refused))
            .Should().Be(ApplicationErrorCodes.QualificationMatchesRequired);

        await FinishMatchAsync(factory, seed.Match);
        using var ready = await client.GetAsync($"/api/competitions/{seed.CompetitionId.Value}/structure");
        var readyView = await ready.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        var cupReady = readyView!.Stages.Should().ContainSingle(stage => stage.StageId == seed.CupId.Value).Subject;
        cupReady.ApplicableQualificationSources.Should().ContainSingle()
            .Which.StageId.Should().Be(seed.GroupsId.Value);

        using var applied = await client.PostAsync(
            $"/api/stages/{seed.GroupsId.Value}/qualification/apply",
            content: null);
        applied.StatusCode.Should().Be(HttpStatusCode.OK);

        using var structure = await client.GetAsync($"/api/competitions/{seed.CompetitionId.Value}/structure");
        structure.StatusCode.Should().Be(HttpStatusCode.OK);
        var view = await structure.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        var cup = view!.Stages.Should().ContainSingle(stage => stage.StageId == seed.CupId.Value).Subject;
        cup.ApplicableQualificationSources.Should().BeNullOrEmpty();
    }

    [IntegrationFact]
    public async Task Structure_announces_the_expected_team_only_once_the_source_is_finishedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsIntoCupAsync(factory, finish: false);
        using var client = factory.CreateClient();

        var waiting = await ReadInboundAsync(client, seed);
        waiting.GetProperty("rules")[0].GetProperty("arrival").ValueKind.Should().Be(JsonValueKind.Null);
        var progress = waiting.GetProperty("sources")[0];
        progress.GetProperty("stageId").GetGuid().Should().Be(seed.GroupsId.Value);
        progress.GetProperty("finishedMatches").GetInt32().Should().Be(0);
        progress.GetProperty("plannedMatches").GetInt32().Should().Be(1);

        await FinishMatchAsync(factory, seed.Match);

        var ready = await ReadInboundAsync(client, seed);
        var arrival = ready.GetProperty("rules")[0].GetProperty("arrival");
        arrival.GetProperty("displayName").GetString().Should().Be("Winner");
        arrival.GetProperty("state").GetString().Should().Be("ToApply");
        ready.GetProperty("resolvedCount").GetInt32().Should().Be(0);
    }

    [IntegrationFact]
    public async Task Population_reapply_is_refused_after_the_expected_team_changesAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedLeagueIntoPopulationAsync(factory);
        using var client = factory.CreateClient();

        using var first = await client.PostAsync(
            $"/api/stages/{seed.LeagueId.Value}/qualification/apply",
            content: null);
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        await CorrectMatchAsync(factory, seed.Match);
        using var second = await client.PostAsync(
            $"/api/stages/{seed.LeagueId.Value}/qualification/apply",
            content: null);
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(second))
            .Should().Be(ApplicationErrorCodes.QualificationAlreadyApplied);
    }

    [IntegrationFact]
    public async Task Swiss_population_reapply_replaces_the_previous_teamAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedLeagueIntoSwissPopulationAsync(factory);
        using var client = factory.CreateClient();

        using var first = await client.PostAsync(
            $"/api/stages/{seed.LeagueId.Value}/qualification/apply",
            content: null);
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        await CorrectMatchAsync(factory, seed.Match);
        using var structure = await client.GetAsync($"/api/competitions/{seed.CompetitionId.Value}/structure");
        var view = await structure.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        var swiss = view!.Stages.Should().ContainSingle(stage => stage.StageId == seed.CupId.Value).Subject;
        swiss.ApplicableQualificationSources.Should().ContainSingle()
            .Which.StageId.Should().Be(seed.LeagueId.Value);

        using var second = await client.PostAsync(
            $"/api/stages/{seed.LeagueId.Value}/qualification/apply",
            content: null);
        second.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [IntegrationFact]
    public async Task Completed_destination_refuses_the_whole_sourceAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedLeagueIntoTwoCupsAsync(factory);
        using (var scope = factory.Services.CreateScope())
        {
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var done = await stages.GetByIdForUpdateAsync(seed.CupId);
            done!.Prepare(_clock);
            done.Start(_clock, []);
            done.Complete(_clock);
            await unitOfWork.SaveChangesAsync();
        }

        using var client = factory.CreateClient();
        using var structure = await client.GetAsync($"/api/competitions/{seed.CompetitionId.Value}/structure");
        var view = await structure.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        var open = view!.Stages.Should().ContainSingle(stage => stage.StageId == seed.GroupsId.Value).Subject;
        open.ApplicableQualificationSources.Should().BeNullOrEmpty();
        open.BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().Contain(reason => reason.Code == "DestinationCompleted");

        using var overviewResponse = await client.GetAsync($"/api/competitions/{seed.CompetitionId.Value}/overview");
        var overview = await overviewResponse.Content.ReadFromJsonAsync<OverviewViewDto>(HostJson.Options);
        overview!.AvailableActions.Should().NotContain(action =>
            action.Code == OverviewAssembler.ActionApplyQualification);

        using var refused = await client.PostAsync(
            $"/api/stages/{seed.LeagueId.Value}/qualification/apply",
            content: null);
        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    private async Task<Seed> SeedGroupsIntoCupAsync(PlayUpWebApplicationFactory factory, bool finish)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Dest Qualif"), SampleRegulations.Standard(), _clock);
        var winner = competition.AddEntry(TeamId.New(), "Winner", _clock);
        var runnerUp = competition.AddEntry(TeamId.New(), "RunnerUp", _clock);
        competitions.Add(competition);

        var groups = Stage.Create(competition.Id, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var group = groups.AddGroup("A", _clock);
        groups.AssignEntryToGroup(group.Id, winner.Id);
        groups.AssignEntryToGroup(group.Id, runnerUp.Id);
        var matchday = groups.AddMatchday(1, _clock);
        competition.AddStage(groups.Id, _clock);

        var cup = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        cup.AddRound("First round", _clock);
        cup.AddSlot("S1");
        competition.AddStage(cup.Id, _clock);
        groups.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(cup.Id, "S1"))
            ]),
            _clock);

        var fixture = groups.AddFixture(matchday.Id, _clock);
        var match = Match.Create(competition.Id, groups.Id, winner.Id, runnerUp.Id, _clock);
        if (finish)
        {
            match.Start(_clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        }

        groups.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);
        matches.Add(match);
        stages.Add(groups);
        stages.Add(cup);
        competition.Prepare(_clock);
        competition.Start(_clock);
        await unitOfWork.SaveChangesAsync();
        return new Seed(competition.Id, groups.Id, cup.Id, StageId.New(), match);
    }

    private async Task<Seed> SeedLeagueIntoPopulationAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Dest Population"), SampleRegulations.Standard(), _clock);
        var first = competition.AddEntry(TeamId.New(), "First", _clock);
        var second = competition.AddEntry(TeamId.New(), "Second", _clock);
        competitions.Add(competition);

        var league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        league.AddMatchday(1, _clock);
        competition.AddStage(league.Id, _clock);
        var population = Stage.Create(competition.Id, new StageName("Next"), SampleRegulations.Standard(), _clock);
        competition.AddStage(population.Id, _clock);
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(population.Id))
            ]),
            _clock);
        var match = Match.Create(competition.Id, league.Id, first.Id, second.Id, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        matches.Add(match);
        stages.Add(league);
        stages.Add(population);
        competition.Prepare(_clock);
        competition.Start(_clock);
        await unitOfWork.SaveChangesAsync();
        return new Seed(competition.Id, league.Id, population.Id, league.Id, match);
    }

    private async Task<Seed> SeedLeagueIntoSwissPopulationAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Dest Swiss"), SampleRegulations.Standard(), _clock);
        var first = competition.AddEntry(TeamId.New(), "First", _clock);
        var second = competition.AddEntry(TeamId.New(), "Second", _clock);
        competitions.Add(competition);

        var league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        league.AddMatchday(1, _clock);
        competition.AddStage(league.Id, _clock);
        var swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(3, 4), competition.Regulation.EntryRules);
        competition.AddStage(swiss.Id, _clock);
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(swiss.Id))
            ]),
            _clock);
        var match = Match.Create(competition.Id, league.Id, first.Id, second.Id, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        matches.Add(match);
        stages.Add(league);
        stages.Add(swiss);
        competition.Prepare(_clock);
        competition.Start(_clock);
        await unitOfWork.SaveChangesAsync();
        return new Seed(competition.Id, league.Id, swiss.Id, league.Id, match);
    }

    private async Task<Seed> SeedLeagueIntoTwoCupsAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Dest Two Cups"), SampleRegulations.Standard(), _clock);
        var first = competition.AddEntry(TeamId.New(), "First", _clock);
        var second = competition.AddEntry(TeamId.New(), "Second", _clock);
        competitions.Add(competition);

        var league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        league.AddMatchday(1, _clock);
        competition.AddStage(league.Id, _clock);
        var open = Stage.Create(competition.Id, new StageName("Open"), SampleRegulations.Standard(), _clock);
        open.AddRound("First round", _clock);
        open.AddSlot("S1");
        competition.AddStage(open.Id, _clock);
        var done = Stage.Create(competition.Id, new StageName("Done"), SampleRegulations.Standard(), _clock);
        done.AddRound("First round", _clock);
        done.AddSlot("S2");
        competition.AddStage(done.Id, _clock);
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(open.Id, "S1")),
                new QualificationPath(
                    2,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 2),
                    PathDestination.ForSlot(done.Id, "S2"))
            ]),
            _clock);
        var match = Match.Create(competition.Id, league.Id, first.Id, second.Id, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        matches.Add(match);
        stages.Add(league);
        stages.Add(open);
        stages.Add(done);
        competition.Prepare(_clock);
        competition.Start(_clock);
        await unitOfWork.SaveChangesAsync();
        return new Seed(competition.Id, open.Id, done.Id, league.Id, match);
    }

    private static async Task<JsonElement> ReadInboundAsync(HttpClient client, Seed seed)
    {
        var view = await client.GetFromJsonAsync<JsonElement>(
            $"/api/competitions/{seed.CompetitionId.Value}/structure");
        return view.GetProperty("stages").EnumerateArray()
            .Single(stage => stage.GetProperty("stageId").GetGuid() == seed.CupId.Value)
            .GetProperty("inboundComposition");
    }

    private static async Task FinishMatchAsync(PlayUpWebApplicationFactory factory, Match match)
    {
        using var scope = factory.Services.CreateScope();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var loaded = await matches.GetByIdForUpdateAsync(match.Id);
        loaded!.Start(new FakeClock(DateTimeOffset.UtcNow));
        loaded.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), new FakeClock(DateTimeOffset.UtcNow));
        await unitOfWork.SaveChangesAsync();
    }

    private static async Task CorrectMatchAsync(PlayUpWebApplicationFactory factory, Match match)
    {
        using var scope = factory.Services.CreateScope();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var loaded = await matches.GetByIdForUpdateAsync(match.Id);
        loaded!.CorrectMatchResult(
            new MatchResult(ResultType.Played, new Score(0, 3)),
            new FakeClock(DateTimeOffset.UtcNow));
        await unitOfWork.SaveChangesAsync();
    }

    private sealed record Seed(
        CompetitionId CompetitionId,
        StageId GroupsId,
        StageId CupId,
        StageId LeagueId,
        Match Match);
}
