// -----------------------------------------------------------------------
// <copyright file="WithdrawalDeferredOpponentEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-3")]
[Trait("Category", "Integration")]
public sealed class WithdrawalDeferredOpponentEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Progression_settles_a_postponed_match_with_the_destination_policyAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        Guid competitionId;
        Guid withdrawn;
        StageId sourceId;
        FixtureId sourceFixtureId;
        MatchId pendingId;
        using (var scope = factory.Services.CreateScope())
        {
            var situation = TestCompetition.Create("Deferred progression", _clock).WithTeams("Home", "Away", "Waiting");
            var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
            var quarter = situation.AddKnockoutStage("QF", "R1", ["QF1-A", "QF1-B"], seedBracketPairs: false);
            var semi = situation.AddKnockoutStage("SF", "R1", ["SF1-A", "SF1-B"], seedBracketPairs: false);
            semi.ReplaceMatchRules(
                new MatchRules(semi.Regulation.MatchRules.Duration, new AdministrativeResultPolicy(5, 0)),
                _clock);

            quarter.ReplaceBracketPairs([new BracketPair("P1", "QF1-A", "QF1-B")]);
            var sourceFixture = quarter.AddFixture(quarter.Rounds[0].Id, _clock, "QF1-A", "QF1-B", "P1");
            var played = Match.Create(situation.Competition.Id, quarter.Id, entries[0], entries[1], _clock);
            quarter.AttachMatch(sourceFixture.Id, played.Id, 1, _clock);
            played.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
            situation.TrackMatch(played);
            situation.WithProgressionPaths(
                quarter,
                new ProgressionPathSpec("P1", ProgressionOutcome.Winner, semi.Id, "SF1-A"));

            semi.ApplyResolvedEntry("SF1-B", entries[2], _clock, ResolutionProvenance.Unverified());
            var pendingFixture = semi.AddFixture(semi.Rounds[0].Id, _clock, "SF1-A", "SF1-B");
            var pending = Match.Create(situation.Competition.Id, semi.Id, null, entries[2], _clock);
            semi.AttachMatch(pendingFixture.Id, pending.Id, 1, _clock);
            pending.Postpone(_clock);
            situation.TrackMatch(pending);

            situation.Competition.Prepare(_clock);
            situation.Competition.Start(_clock);
            await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);

            competitionId = situation.Competition.Id.Value;
            withdrawn = entries[2].Value;
            sourceId = quarter.Id;
            sourceFixtureId = sourceFixture.Id;
            pendingId = pending.Id;
        }

        using var client = factory.CreateClient();
        await WithdrawAsync(client, competitionId, withdrawn);
        (await ReadMatchAsync(factory, pendingId)).Status.Should().Be(MatchStatus.Postponed);

        using var response = await client.PostAsync(
            new Uri($"/api/stages/{sourceId.Value}/fixtures/{sourceFixtureId.Value}/apply-progression", UriKind.Relative),
            null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var settled = await ReadMatchAsync(factory, pendingId);
        settled.Status.Should().Be(MatchStatus.Finished);
        settled.Result!.Type.Should().Be(ResultType.Forfeit);
        settled.Result.Score.Should().Be(new Score(5, 0));
    }

    [IntegrationFact]
    public async Task Qualification_settles_the_waiting_matchAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        Guid competitionId;
        Guid withdrawn;
        StageId leagueId;
        MatchId pendingId;
        using (var scope = factory.Services.CreateScope())
        {
            var situation = TestCompetition.Create("Deferred qualification", _clock).WithTeams("A", "B", "Waiting");
            var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
            var league = situation.AddBareStage("League");
            var matchday = league.AddMatchday(1, _clock);
            var final = situation.AddKnockoutStage("Final", "R1", ["F-A", "F-B"], seedBracketPairs: false);
            situation.WithQualificationIntents(
                league,
                new QualificationIntentSpec(
                    Guid.NewGuid(), 1, QualificationIntentSourceKind.Overall, 1, 1, final.Id.Value, DestinationSlotKeys: ["F-A"]));

            var leagueFixture = league.AddFixture(matchday.Id, _clock);
            var played = Match.Create(situation.Competition.Id, league.Id, entries[0], entries[1], _clock);
            league.AttachMatch(leagueFixture.Id, played.Id, 1, _clock);
            played.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
            situation.TrackMatch(played);

            final.ApplyResolvedEntry("F-B", entries[2], _clock, ResolutionProvenance.Unverified());
            var pendingFixture = final.AddFixture(final.Rounds[0].Id, _clock, "F-A", "F-B");
            var pending = Match.Create(situation.Competition.Id, final.Id, null, entries[2], _clock);
            final.AttachMatch(pendingFixture.Id, pending.Id, 1, _clock);
            situation.TrackMatch(pending);

            situation.Competition.Prepare(_clock);
            situation.Competition.Start(_clock);
            await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);

            competitionId = situation.Competition.Id.Value;
            withdrawn = entries[2].Value;
            leagueId = league.Id;
            pendingId = pending.Id;
        }

        using var client = factory.CreateClient();
        await WithdrawAsync(client, competitionId, withdrawn);

        using var response = await client.PostAsync(
            new Uri($"/api/stages/{leagueId.Value}/qualification/apply", UriKind.Relative),
            null);

        response.IsSuccessStatusCode.Should().BeTrue();
        var settled = await ReadMatchAsync(factory, pendingId);
        settled.Status.Should().Be(MatchStatus.Finished);
        settled.Result!.Type.Should().Be(ResultType.Forfeit);
        settled.Result.Score.Should().Be(new Score(3, 0));
    }

    private static async Task WithdrawAsync(HttpClient client, Guid competitionId, Guid entryId)
    {
        using var response = await client.PostAsync(
            new Uri($"/api/competitions/{competitionId}/entries/{entryId}/withdraw", UriKind.Relative),
            null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task<Match> ReadMatchAsync(PlayUpWebApplicationFactory factory, MatchId matchId)
    {
        using var scope = factory.Services.CreateScope();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var match = await matches.GetByIdForUpdateAsync(matchId);
        match.Should().NotBeNull();
        return match;
    }
}
