// -----------------------------------------------------------------------
// <copyright file="CompleteStageUnfillableMatchEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text.Json;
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

[Collection("host-postgres-1")]
[Trait("Category", "Integration")]
public sealed class CompleteStageUnfillableMatchEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 20, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Complete_cancels_a_match_left_without_opponent_by_another_phaseAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        Guid competitionId;
        StageId destinationId;
        MatchId waitingId;
        using (var scope = factory.Services.CreateScope())
        {
            var situation = TestCompetition.Create("Unfillable final", _clock).WithTeams("Home", "Away", "Waiting", "D", "E");
            var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
            var source = situation.AddKnockoutStage("SF", "R1", ["SF-A", "SF-B"], seedBracketPairs: false);
            var destination = situation.AddKnockoutStage("Final", "R1", ["E-A", "E-B"], seedBracketPairs: false);
            destination.ApplyResolvedEntry("E-A", entries[3], _clock, ResolutionProvenance.Unverified());
            destination.ApplyResolvedEntry("E-B", entries[4], _clock, ResolutionProvenance.Unverified());
            var openingFixture = destination.AddFixture(destination.Rounds[0].Id, _clock, "E-A", "E-B");
            var opening = Match.Create(situation.Competition.Id, destination.Id, entries[3], entries[4], _clock);
            destination.AttachMatch(openingFixture.Id, opening.Id, 1, _clock);
            opening.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
            situation.TrackMatch(opening);
            var lastRound = destination.AddRound("R2", _clock);
            destination.AddSlot("F-A");
            destination.AddSlot("F-B");

            source.ReplaceBracketPairs([new BracketPair("P1", "SF-A", "SF-B")]);
            source.ApplyResolvedEntry("SF-A", entries[0], _clock, ResolutionProvenance.Unverified());
            source.ApplyResolvedEntry("SF-B", entries[1], _clock, ResolutionProvenance.Unverified());
            var sourceFixture = source.AddFixture(source.Rounds[0].Id, _clock, "SF-A", "SF-B", "P1");
            var played = Match.Create(situation.Competition.Id, source.Id, entries[0], entries[1], _clock);
            source.AttachMatch(sourceFixture.Id, played.Id, 1, _clock);
            played.Finish(new MatchResult(ResultType.Forfeit, new Score(0, 0)), _clock);
            situation.TrackMatch(played);
            situation.WithProgressionPaths(
                source,
                new ProgressionPathSpec("P1", ProgressionOutcome.Winner, destination.Id, "F-A"));

            destination.ApplyResolvedEntry("F-B", entries[2], _clock, ResolutionProvenance.Unverified());
            var pendingFixture = destination.AddFixture(lastRound.Id, _clock, "F-A", "F-B");
            var waiting = Match.Create(situation.Competition.Id, destination.Id, null, entries[2], _clock);
            destination.AttachMatch(pendingFixture.Id, waiting.Id, 1, _clock);
            situation.TrackMatch(waiting);

            source.Prepare(_clock);
            source.Start(_clock, [new MatchParticipantSnapshot(played.Id, played.HomeEntryId, played.AwayEntryId)]);
            destination.Prepare(_clock);
            destination.Start(_clock, [new MatchParticipantSnapshot(opening.Id, opening.HomeEntryId, opening.AwayEntryId)]);
            situation.Competition.Prepare(_clock);
            situation.Competition.Start(_clock);
            await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);

            competitionId = situation.Competition.Id.Value;
            destinationId = destination.Id;
            waitingId = waiting.Id;
        }

        using var client = factory.CreateClient();
        (await ReadCanCompleteAsync(client, competitionId, destinationId.Value)).Should().BeTrue();

        using var response = await client.PostAsync(
            new Uri($"/api/stages/{destinationId.Value}/complete", UriKind.Relative),
            null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var verification = factory.Services.CreateScope();
        var matches = verification.ServiceProvider.GetRequiredService<IMatchRepository>();
        var match = await matches.GetByIdForUpdateAsync(waitingId);
        match.Should().NotBeNull();
        match.Status.Should().Be(MatchStatus.Cancelled);
        var stages = verification.ServiceProvider.GetRequiredService<IStageRepository>();
        (await stages.GetByIdForUpdateAsync(destinationId))!.Status.Should().Be(StageStatus.Completed);
    }

    private static async Task<bool> ReadCanCompleteAsync(HttpClient client, Guid competitionId, Guid stageId)
    {
        using var response = await client.GetAsync(
            new Uri($"/api/competitions/{competitionId}/structure", UriKind.Relative));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("stages").EnumerateArray()
            .Single(stage => stage.GetProperty("stageId").GetGuid() == stageId)
            .GetProperty("lifecycle")
            .GetProperty("matchProgress")
            .GetProperty("canComplete")
            .GetBoolean();
    }
}
