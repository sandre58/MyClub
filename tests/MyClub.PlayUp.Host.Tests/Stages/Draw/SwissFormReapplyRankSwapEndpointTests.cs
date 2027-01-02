// -----------------------------------------------------------------------
// <copyright file="SwissFormReapplyRankSwapEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-3")]
[Trait("Category", "Integration")]
public sealed class SwissFormReapplyRankSwapEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 11, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Apply_after_a_corrected_result_keeps_both_teams_in_the_swiss_phaseAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (leagueId, swissId, matchId, alpha, beta) = await SeedAsync(factory);
        var apply = new Uri($"/api/stages/{leagueId.Value}/qualification/apply", UriKind.Relative);

        using var first = await client.PostAsync(apply, content: null);
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        using var correction = await client.PutAsJsonAsync(
            new Uri($"/api/matches/{matchId.Value}/result", UriKind.Relative),
            await CorrectionRequests.OfCurrentAsync(client, matchId.Value, new FinishMatchRequest(ResultType.Played, HomeGoals: 0, AwayGoals: 1)),
            HostJson.Options);
        correction.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var second = await client.PostAsync(apply, content: null);
        second.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = factory.Services.CreateScope();
        var swiss = await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(swissId);
        swiss!.CompositionEntries.Select(entry => entry.EntryId).Should().BeEquivalentTo([alpha, beta]);
        swiss.FormPathResolutions.Select(row => row.EntryId).Should().BeEquivalentTo([alpha, beta]);
    }

    private async Task<(StageId LeagueId, StageId SwissId, MatchId MatchId, EntryId Alpha, EntryId Beta)> SeedAsync(
        PlayUpWebApplicationFactory factory)
    {
        var competition = CreateCompetition.Execute($"swiss-swap-{Guid.NewGuid():N}", _clock);
        var alpha = competition.AddEntry(TeamId.New(), "Alpha", _clock).Id;
        var beta = competition.AddEntry(TeamId.New(), "Beta", _clock).Id;

        var league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        var matchday = league.AddMatchday(1, _clock);
        competition.AddStage(league.Id, _clock);
        var swiss = AddCompetitionStage.Execute(competition, StructureIntent.Swiss(3, 4), _clock);

        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                .. Enumerable.Range(1, 2).Select(position => new QualificationPath(
                    position,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, position),
                    PathDestination.ForForm(swiss.Id)))
            ]),
            _clock);

        league.ReplaceManualEntries([alpha, beta], _clock);
        var fixtureId = league.AddFixture(matchday.Id, _clock).Id;
        var match = Match.Create(competition.Id, league.Id, alpha, beta, _clock);
        league.AttachMatch(fixtureId, match.Id, legIndex: 1, _clock);

        // Correcting a result needs a running phase.
        league.Prepare(_clock);
        competition.Prepare(_clock);
        competition.Start(_clock);
        league.Start(_clock, [new MatchParticipantSnapshot(match.Id, alpha, beta)]);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);

        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().Add(competition);
        scope.ServiceProvider.GetRequiredService<IMatchRepository>().Add(match);
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        stages.Add(league);
        stages.Add(swiss);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        return (league.Id, swiss.Id, match.Id, alpha, beta);
    }
}
