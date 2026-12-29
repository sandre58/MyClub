// -----------------------------------------------------------------------
// <copyright file="OverviewApplyQualificationEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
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
public sealed class OverviewApplyQualificationEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 29, 9, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Overview_apply_qualification_uses_the_source_stage_and_places_qualified_teamsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsIntoCupAsync(factory);
        using var client = factory.CreateClient();

        using var overviewResponse = await client.GetAsync($"/api/competitions/{seed.CompetitionId.Value}/overview");
        overviewResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var overview = await overviewResponse.Content.ReadFromJsonAsync<OverviewViewDto>(HostJson.Options);
        var action = overview!.AvailableActions.Should()
            .ContainSingle(item => item.Code == OverviewAssembler.ActionApplyQualification)
            .Subject;
        action.StageId.Should().Be(seed.GroupsId.Value);
        action.StageId.Should().NotBe(seed.CupId.Value);

        using var applyResponse = await client.PostAsync(
            $"/api/stages/{action.StageId}/qualification/apply",
            content: null);
        applyResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = factory.Services.CreateScope();
        var cup = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(seed.CupId);
        cup!.FindSlot("S1")!.EntryId.Should().Be(seed.WinnerId);
        cup.FindSlot("S2")!.EntryId.Should().Be(seed.RunnerUpId);
    }

    private async Task<Seed> SeedGroupsIntoCupAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Overview Qualif"), SampleRegulations.Standard(), _clock);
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
        cup.AddSlot("S2");
        competition.AddStage(cup.Id, _clock);

        groups.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(cup.Id, "S1")),
                new QualificationPath(
                    2,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Position, 2),
                    PathDestination.ForSlot(cup.Id, "S2"))
            ]),
            _clock);

        var fixture = groups.AddFixture(matchday.Id, _clock);
        var match = Match.Create(competition.Id, groups.Id, winner.Id, runnerUp.Id, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        groups.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);
        matches.Add(match);
        stages.Add(groups);
        stages.Add(cup);
        competition.Prepare(_clock);
        competition.Start(_clock);

        await unitOfWork.SaveChangesAsync();
        return new Seed(competition.Id, groups.Id, cup.Id, winner.Id, runnerUp.Id);
    }

    private sealed record Seed(
        CompetitionId CompetitionId,
        StageId GroupsId,
        StageId CupId,
        EntryId WinnerId,
        EntryId RunnerUpId);
}
