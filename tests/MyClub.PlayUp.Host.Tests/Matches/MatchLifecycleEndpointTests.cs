// -----------------------------------------------------------------------
// <copyright file="MatchLifecycleEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-2")]
[Trait("Category", "Integration")]
public sealed class MatchLifecycleEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 14, 19, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Start_returns_204_and_persists_LiveAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedScheduledMatchAsync(factory);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(StartUri(matchId), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId);
        loaded.Should().NotBeNull();
        loaded.Status.Should().Be(MatchStatus.Live);
        loaded.Result.Should().BeNull();
    }

    [IntegrationFact]
    public async Task Start_when_missing_returns_404_MatchNotFoundAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(StartUri(MatchId.New()), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(ApplicationErrorCodes.MatchNotFound);
    }

    [IntegrationFact]
    public async Task Start_when_already_Live_returns_409_InvalidTransitionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedLiveMatchAsync(factory);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(StartUri(matchId), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(MatchErrorCodes.InvalidTransition);

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId);
        loaded!.Status.Should().Be(MatchStatus.Live);
    }

    [IntegrationFact]
    public async Task Finish_returns_204_and_persists_Finished_with_resultAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedLiveMatchAsync(factory);
        var body = new FinishMatchRequest(ResultType.Played, HomeGoals: 2, AwayGoals: 1, ExpectedRunningScore: new RunningScoreRequest(0, 0));

        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync(FinishUri(matchId), body, HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId);
        loaded.Should().NotBeNull();
        loaded.Status.Should().Be(MatchStatus.Finished);
        loaded.Result.Should().NotBeNull();
        loaded.Result.Type.Should().Be(ResultType.Played);
        loaded.Result.Score.HomeGoals.Should().Be(2);
        loaded.Result.Score.AwayGoals.Should().Be(1);
        loaded.Result.ExtraTimePlayed.Should().BeFalse();
        loaded.Result.PenaltyShootoutScore.Should().BeNull();
    }

    [IntegrationFact]
    public async Task Finish_when_missing_returns_404_MatchNotFoundAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var body = new FinishMatchRequest(ResultType.Played, 1, 0);

        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync(FinishUri(MatchId.New()), body, HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(ApplicationErrorCodes.MatchNotFound);
    }

    [IntegrationFact]
    public async Task Finish_when_Cancelled_returns_409_InvalidTransitionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedCancelledMatchAsync(factory);
        var body = new FinishMatchRequest(ResultType.Played, 1, 0);

        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync(FinishUri(matchId), body, HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(MatchErrorCodes.InvalidTransition);

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId);
        loaded!.Status.Should().Be(MatchStatus.Cancelled);
        loaded.Result.Should().BeNull();
    }

    [IntegrationFact]
    public async Task Finish_when_shootout_on_unequal_score_returns_409_InvalidResultAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedLiveMatchAsync(factory);
        var body = new FinishMatchRequest(
            ResultType.Played,
            HomeGoals: 2,
            AwayGoals: 1,
            ExtraTimePlayed: false,
            PenaltyShootoutHomeGoals: 5,
            PenaltyShootoutAwayGoals: 4,
            ExpectedRunningScore: new RunningScoreRequest(0, 0));

        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync(FinishUri(matchId), body, HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(MatchErrorCodes.InvalidResult);

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId);
        loaded!.Status.Should().Be(MatchStatus.Live);
        loaded.Result.Should().BeNull();
    }

    [IntegrationFact]
    public async Task Start_then_finish_workflow_persists_Finished_resultAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedScheduledMatchAsync(factory);
        var body = new FinishMatchRequest(
            ResultType.Played,
            HomeGoals: 1,
            AwayGoals: 1,
            ExtraTimePlayed: true,
            PenaltyShootoutHomeGoals: 4,
            PenaltyShootoutAwayGoals: 3,
            ExpectedRunningScore: new RunningScoreRequest(0, 0));

        using var client = factory.CreateClient();

        using (var start = await client.PostAsync(StartUri(matchId), content: null))
        {
            start.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var scope = factory.Services.CreateScope())
        {
            var mid = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId);
            mid!.Status.Should().Be(MatchStatus.Live);
        }

        using (var finish = await client.PostAsJsonAsync(FinishUri(matchId), body, HostJson.Options))
        {
            finish.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var scope = factory.Services.CreateScope())
        {
            var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId);
            loaded!.Status.Should().Be(MatchStatus.Finished);
            loaded.Result.Should().NotBeNull();
            loaded.Result!.Score.Should().Be(new Score(1, 1));
            loaded.Result.ExtraTimePlayed.Should().BeTrue();
            loaded.Result.PenaltyShootoutScore.Should().Be(new PenaltyShootoutScore(4, 3));
        }
    }

    [IntegrationFact]
    public async Task Start_when_competition_completed_returns_409_MatchOperationNotAllowedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedMatchOnClosedCompetitionAsync(factory, archive: false);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(StartUri(matchId), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(ApplicationErrorCodes.MatchOperationNotAllowed);

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId);
        loaded!.Status.Should().Be(MatchStatus.Scheduled);
    }

    [IntegrationFact]
    public async Task Start_when_stage_ready_returns_409_StageExploitationNotOpenAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedMatchInStageStatusAsync(factory, StageStatus.Ready);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(StartUri(matchId), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(ApplicationErrorCodes.StageExploitationNotOpen);

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId);
        loaded!.Status.Should().Be(MatchStatus.Scheduled);
    }

    [IntegrationFact]
    public async Task Start_when_stage_completed_returns_409_StageExploitationClosedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedMatchInStageStatusAsync(factory, StageStatus.Completed);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(StartUri(matchId), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(ApplicationErrorCodes.StageExploitationClosed);
    }

    [IntegrationFact]
    public async Task Finish_when_stage_ready_returns_409_StageExploitationNotOpenAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedMatchInStageStatusAsync(factory, StageStatus.Ready, startMatch: true);

        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync(
            FinishUri(matchId),
            new FinishMatchRequest(ResultType.Played, 1, 0, ExpectedRunningScore: new RunningScoreRequest(0, 0)),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(ApplicationErrorCodes.StageExploitationNotOpen);

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId);
        loaded!.Status.Should().Be(MatchStatus.Live);
        loaded.Result.Should().BeNull();
    }

    [IntegrationFact]
    public async Task Finish_when_competition_archived_returns_409_MatchOperationNotAllowedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedMatchOnClosedCompetitionAsync(factory, archive: true, startMatch: true);

        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync(
            FinishUri(matchId),
            new FinishMatchRequest(ResultType.Played, 1, 0, ExpectedRunningScore: new RunningScoreRequest(0, 0)),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(ApplicationErrorCodes.MatchOperationNotAllowed);

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId);
        loaded!.Status.Should().Be(MatchStatus.Live);
        loaded.Result.Should().BeNull();
    }

    [IntegrationFact]
    public async Task List_detail_start_finish_exposes_optional_placement_and_persists_lifecycleAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedAttachedMatchWithPlacementAsync(factory);
        using var client = factory.CreateClient();

        using (var listed = await client.GetAsync($"/api/stages/{seed.StageId.Value}/matches"))
        {
            listed.StatusCode.Should().Be(HttpStatusCode.OK);
            var summaries = await listed.Content.ReadFromJsonAsync<MatchSummaryDto[]>(HostJson.Options);
            summaries.Should().ContainSingle();
            summaries[0].MatchId.Should().Be(seed.MatchId.Value);
            summaries[0].Status.Should().Be(MatchStatus.Scheduled);
            summaries[0].ScheduledAt.Should().Be(seed.Kickoff);
            summaries[0].ResourceId.Should().Be(seed.ResourceId.Value);
        }

        using (var detailBefore = await client.GetAsync($"/api/matches/{seed.MatchId.Value}"))
        {
            detailBefore.StatusCode.Should().Be(HttpStatusCode.OK);
            var detail = await detailBefore.Content.ReadFromJsonAsync<MatchDetailDto>(HostJson.Options);
            detail.Should().NotBeNull();
            detail.ScheduledAt.Should().Be(seed.Kickoff);
            detail.ResourceId.Should().Be(seed.ResourceId.Value);
            detail.Status.Should().Be(MatchStatus.Scheduled);
            detail.Result.Should().BeNull();
        }

        using (var start = await client.PostAsync(StartUri(seed.MatchId), content: null))
        {
            start.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var detailLive = await client.GetAsync($"/api/matches/{seed.MatchId.Value}"))
        {
            var detail = await detailLive.Content.ReadFromJsonAsync<MatchDetailDto>(HostJson.Options);
            detail!.Status.Should().Be(MatchStatus.Live);
            detail.ScheduledAt.Should().Be(seed.Kickoff);
        }

        using (var finish = await client.PostAsJsonAsync(
            FinishUri(seed.MatchId),
            new FinishMatchRequest(ResultType.Played, 2, 0, ExpectedRunningScore: new RunningScoreRequest(0, 0)),
            HostJson.Options))
        {
            finish.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var detailFinished = await client.GetAsync($"/api/matches/{seed.MatchId.Value}"))
        {
            var detail = await detailFinished.Content.ReadFromJsonAsync<MatchDetailDto>(HostJson.Options);
            detail!.Status.Should().Be(MatchStatus.Finished);
            detail.Result.Should().NotBeNull();
            detail.Result!.HomeGoals.Should().Be(2);
            detail.Result.AwayGoals.Should().Be(0);
            detail.ScheduledAt.Should().Be(seed.Kickoff);
        }
    }

    [IntegrationFact]
    public async Task Finish_rejects_extra_time_on_non_final_cup_leg_returns_409Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedTwoLegCupFirstLegLiveAsync(factory);
        var body = new FinishMatchRequest(
            ResultType.Played,
            HomeGoals: 1,
            AwayGoals: 1,
            ExtraTimePlayed: true,
            ExpectedRunningScore: new RunningScoreRequest(0, 0));

        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync(FinishUri(seed.FirstLegId), body, HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(ApplicationErrorCodes.ExtraTimeOrShootoutOnNonFinalLeg);

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
            .GetByIdForUpdateAsync(seed.FirstLegId);
        loaded!.Status.Should().Be(MatchStatus.Live);
        loaded.Result.Should().BeNull();
    }

    [IntegrationFact]
    public async Task Finish_rejects_extra_time_when_tie_format_forbids_it_returns_409Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedSingleLegCupLiveAsync(factory);
        var body = new FinishMatchRequest(
            ResultType.Played,
            HomeGoals: 1,
            AwayGoals: 1,
            ExtraTimePlayed: true,
            ExpectedRunningScore: new RunningScoreRequest(0, 0));

        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync(FinishUri(matchId), body, HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(ApplicationErrorCodes.ExtraTimeNotAllowedByTieFormat);
    }

    [IntegrationFact]
    public async Task Correct_rejects_shootout_when_tie_format_forbids_it_returns_409Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedSingleLegCupFinishedAsync(factory);
        var body = new FinishMatchRequest(
            ResultType.Played,
            HomeGoals: 1,
            AwayGoals: 1,
            PenaltyShootoutHomeGoals: 5,
            PenaltyShootoutAwayGoals: 4,
            ExpectedRunningScore: new RunningScoreRequest(0, 0));

        using var client = factory.CreateClient();
        using var response = await client.PutAsJsonAsync(ResultUri(matchId), await CorrectionRequests.OfCurrentAsync(client, matchId.Value, body), HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(ApplicationErrorCodes.PenaltyShootoutNotAllowedByTieFormat);
    }

    [IntegrationFact]
    public async Task Finish_allows_extra_time_on_final_cup_legAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedTwoLegCupFirstLegLiveAsync(
            factory,
            startSecondLeg: true,
            extraTimeRule: new ExtraTimeRule());
        var body = new FinishMatchRequest(
            ResultType.Played,
            HomeGoals: 0,
            AwayGoals: 0,
            ExtraTimePlayed: true,
            ExpectedRunningScore: new RunningScoreRequest(0, 0));

        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync(FinishUri(seed.SecondLegId), body, HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
            .GetByIdForUpdateAsync(seed.SecondLegId);
        loaded!.Status.Should().Be(MatchStatus.Finished);
        loaded.Result!.ExtraTimePlayed.Should().BeTrue();
    }

    [IntegrationFact]
    public async Task Correct_removing_illegal_extra_time_on_first_leg_is_acceptedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedTwoLegCupWithIllegalFirstLegResultAsync(factory);
        var body = new FinishMatchRequest(ResultType.Played, HomeGoals: 1, AwayGoals: 1, ExtraTimePlayed: false, ExpectedRunningScore: new RunningScoreRequest(0, 0));

        using var client = factory.CreateClient();
        using var response = await client.PutAsJsonAsync(ResultUri(seed.FirstLegId), await CorrectionRequests.OfCurrentAsync(client, seed.FirstLegId.Value, body), HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
            .GetByIdForUpdateAsync(seed.FirstLegId);
        loaded!.Result!.ExtraTimePlayed.Should().BeFalse();
        loaded.Result.PenaltyShootoutScore.Should().BeNull();
    }

    [IntegrationFact]
    public async Task Correct_with_an_omitted_member_returns_400_and_keeps_the_resultAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedSingleLegCupFinishedAsync(factory);

        using var client = factory.CreateClient();
        var expected = $"\"expectedResult\":{JsonSerializer.Serialize(await CorrectionRequests.ReadExpectedAsync(client, matchId.Value), HostJson.Options)}";
        foreach (var json in new[] { """{"type":"Played","home":3,"away":1,EXPECTED}""", """{"homeGoals":3,"awayGoals":1,EXPECTED}""", "{}" })
        {
            using var body = new StringContent(json.Replace("EXPECTED", expected, StringComparison.Ordinal), Encoding.UTF8, "application/json");
            using var response = await client.PutAsync(ResultUri(matchId), body);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, json);
        }

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId);
        loaded!.Result!.Score.Should().Be(new Score(1, 0));
    }

    [IntegrationFact]
    public async Task Finish_with_an_omitted_member_returns_400_and_keeps_the_match_liveAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedLiveMatchAsync(factory);

        using var client = factory.CreateClient();
        foreach (var json in new[] { """{"type":"Played","homeGoals":1}""", "{}" })
        {
            using var body = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await client.PostAsync(FinishUri(matchId), body);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, json);
        }

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId);
        loaded!.Status.Should().Be(MatchStatus.Live);
        loaded.Result.Should().BeNull();
    }

    [IntegrationTheory]
    [InlineData(3)]
    [InlineData(2)]
    public async Task Correct_based_on_an_outdated_result_returns_409_and_keeps_the_resultAsync(int requestedHomeGoals)
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedSingleLegCupFinishedAsync(factory);
        using var client = factory.CreateClient();
        var seen = await CorrectionRequests.ReadExpectedAsync(client, matchId.Value);

        using (var first = await client.PutAsJsonAsync(
                   ResultUri(matchId),
                   CorrectionRequests.Of(new FinishMatchRequest(ResultType.Played, 2, 0), seen),
                   HostJson.Options))
        {
            first.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var stale = await client.PutAsJsonAsync(
            ResultUri(matchId),
            CorrectionRequests.Of(new FinishMatchRequest(ResultType.Played, requestedHomeGoals, 0), seen),
            HostJson.Options);

        stale.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await stale.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.MatchResultChanged);
        await AssertScoreAsync(factory, matchId, new Score(2, 0));
    }

    [IntegrationFact]
    public async Task Correct_expecting_another_team_returns_409_and_keeps_the_resultAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedSingleLegCupFinishedAsync(factory);
        using var client = factory.CreateClient();
        var seen = await CorrectionRequests.ReadExpectedAsync(client, matchId.Value);

        using var response = await client.PutAsJsonAsync(
            ResultUri(matchId),
            CorrectionRequests.Of(
                new FinishMatchRequest(ResultType.Played, 2, 0),
                seen with { AwayEntryId = Guid.NewGuid() }),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.MatchResultChanged);
        await AssertScoreAsync(factory, matchId, new Score(1, 0));
    }

    [IntegrationFact]
    public async Task Correct_can_name_a_double_forfeit_as_the_expected_resultAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedSingleLegCupFinishedAsync(factory);
        using (var scope = factory.Services.CreateScope())
        {
            var match = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId);
            match!.CorrectMatchResult(ForfeitMatchResult.ForBothSides(), _clock);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        using var client = factory.CreateClient();
        using var response = await client.PutAsJsonAsync(
            ResultUri(matchId),
            await CorrectionRequests.OfCurrentAsync(client, matchId.Value, new FinishMatchRequest(ResultType.Forfeit, 3, 0)),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await AssertScoreAsync(factory, matchId, new Score(3, 0));
    }

    private static async Task AssertScoreAsync(PlayUpWebApplicationFactory factory, MatchId matchId, Score score)
    {
        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId);
        loaded!.Result!.Score.Should().Be(score);
    }

    private static Uri StartUri(MatchId matchId) =>
        new($"/api/matches/{matchId.Value}/start", UriKind.Relative);

    private static Uri FinishUri(MatchId matchId) =>
        new($"/api/matches/{matchId.Value}/finish", UriKind.Relative);

    private static Uri ResultUri(MatchId matchId) =>
        new($"/api/matches/{matchId.Value}/result", UriKind.Relative);

    private static string? GetCode(ProblemDetails problem) =>
        !problem.Extensions.TryGetValue("code", out var raw) || raw is null
            ? null
            : raw switch
            {
                string text => text,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
                _ => raw.ToString()
            };

    private Task<MatchId> SeedScheduledMatchAsync(PlayUpWebApplicationFactory factory) =>
        SeedMatchAsync(factory, start: false);

    private Task<MatchId> SeedLiveMatchAsync(PlayUpWebApplicationFactory factory) =>
        SeedMatchAsync(factory, start: true);

    private Task<MatchId> SeedCancelledMatchAsync(PlayUpWebApplicationFactory factory) =>
        SeedMatchAsync(factory, cancel: true);

    private async Task<MatchId> SeedMatchAsync(PlayUpWebApplicationFactory factory, bool start = false, bool cancel = false)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

        scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();
        scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Host Match League"), SampleRegulations.Standard(), _clock);
        competitions.Add(competition);

        var stage = Stage.Create(competition.Id, new StageName("Matchday 1"), SampleRegulations.Standard(), _clock);
        stage.AddMatchday(1, _clock);
        competition.AddStage(stage.Id, _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);
        stages.Add(stage);

        var match = Match.Create(competition.Id, stage.Id, EntryId.New(), EntryId.New(), _clock);
        if (start)
        {
            match.Start(_clock);
        }

        if (cancel)
        {
            match.Cancel(_clock);
        }

        matches.Add(match);
        await unitOfWork.SaveChangesAsync();
        return match.Id;
    }

    private async Task<MatchId> SeedMatchInStageStatusAsync(
        PlayUpWebApplicationFactory factory,
        StageStatus stageStatus,
        bool startMatch = false)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

        scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Stage Status League"), SampleRegulations.Standard(), _clock);
        competitions.Add(competition);

        var stage = Stage.Create(competition.Id, new StageName("Matchday 1"), SampleRegulations.Standard(), _clock);
        stage.AddMatchday(1, _clock);
        competition.AddStage(stage.Id, _clock);
        AdvanceStageToStatus(stage, stageStatus);
        stages.Add(stage);

        var match = Match.Create(competition.Id, stage.Id, EntryId.New(), EntryId.New(), _clock);
        if (startMatch)
        {
            match.Start(_clock);
        }

        matches.Add(match);
        await unitOfWork.SaveChangesAsync();
        return match.Id;
    }

    private void AdvanceStageToStatus(Stage stage, StageStatus targetStatus)
    {
        if (targetStatus == StageStatus.Draft)
        {
            return;
        }

        stage.Prepare(_clock);
        if (targetStatus == StageStatus.Ready)
        {
            return;
        }

        stage.Start(_clock, []);

        switch (targetStatus)
        {
            case StageStatus.Suspended:
                stage.Suspend(_clock);
                break;
            case StageStatus.Completed:
                stage.Complete(_clock);
                break;
        }
    }

    private async Task<MatchId> SeedMatchOnClosedCompetitionAsync(
        PlayUpWebApplicationFactory factory,
        bool archive,
        bool startMatch = false)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

        scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Closed Match League"), SampleRegulations.Standard(), _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        competitions.Add(competition);

        var stage = Stage.Create(competition.Id, new StageName("Matchday 1"), SampleRegulations.Standard(), _clock);
        stage.AddMatchday(1, _clock);
        competition.AddStage(stage.Id, _clock);
        stages.Add(stage);

        var match = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        if (startMatch)
        {
            match.Start(_clock);
        }

        matches.Add(match);

        competition.Prepare(_clock);
        competition.Start(_clock);
        competition.Complete(CompletionMode.Administrative, _clock);
        if (archive)
        {
            competition.Archive(_clock);
        }

        await unitOfWork.SaveChangesAsync();
        return match.Id;
    }

    private async Task<MatchId> SeedSingleLegCupLiveAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

        scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Single-leg cup"), SampleRegulations.Standard(), _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        competitions.Add(competition);

        var stage = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddRound("Final", new TieFormat(TieFormat.SingleLeg, aggregateScoring: false), _clock);
        stage.AddSlot("A");
        stage.AddSlot("B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "A", "B")]);
        var addFixture = stage.AddFixture(stage.Rounds[0].Id, _clock, "A", "B", "P1");
        stage.AddResolvedPopulationEntry(home.Id, _clock, ResolutionProvenance.Unverified());
        stage.AddResolvedPopulationEntry(away.Id, _clock, ResolutionProvenance.Unverified());
        stage.AssignEntryToSlot("A", home.Id, CompetitionInboundFeeds.For(stage, stage), _clock);
        stage.AssignEntryToSlot("B", away.Id, CompetitionInboundFeeds.For(stage, stage), _clock);
        var match = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        stage.AttachMatch(addFixture.Id, match.Id, legIndex: 1, _clock);
        stage.Prepare(_clock);
        stage.Start(
            _clock,
            [new MatchParticipantSnapshot(match.Id, match.HomeEntryId, match.AwayEntryId)]);
        competition.Prepare(_clock);
        competition.Start(_clock);
        match.Start(_clock);

        stages.Add(stage);
        matches.Add(match);
        await unitOfWork.SaveChangesAsync();
        return match.Id;
    }

    private async Task<MatchId> SeedSingleLegCupFinishedAsync(PlayUpWebApplicationFactory factory)
    {
        var matchId = await SeedSingleLegCupLiveAsync(factory);
        using var scope = factory.Services.CreateScope();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var match = await matches.GetByIdForUpdateAsync(matchId);
        match!.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        await unitOfWork.SaveChangesAsync();
        return matchId;
    }

    private async Task<(MatchId FirstLegId, MatchId SecondLegId)> SeedTwoLegCupFirstLegLiveAsync(
        PlayUpWebApplicationFactory factory,
        bool startSecondLeg = false,
        ExtraTimeRule? extraTimeRule = null)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

        scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Two-leg cup"), SampleRegulations.Standard(), _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        competitions.Add(competition);

        var stage = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddRound(
            "R1",
            new TieFormat(TieFormat.TwoLegs, aggregateScoring: true, extraTimeRule: extraTimeRule),
            _clock);
        stage.AddSlot("A");
        stage.AddSlot("B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "A", "B")]);
        var addFixture = stage.AddFixture(stage.Rounds[0].Id, _clock, "A", "B", "P1");
        stage.AddResolvedPopulationEntry(home.Id, _clock, ResolutionProvenance.Unverified());
        stage.AddResolvedPopulationEntry(away.Id, _clock, ResolutionProvenance.Unverified());
        stage.AssignEntryToSlot("A", home.Id, CompetitionInboundFeeds.For(stage, stage), _clock);
        stage.AssignEntryToSlot("B", away.Id, CompetitionInboundFeeds.For(stage, stage), _clock);
        var first = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        var second = Match.Create(competition.Id, stage.Id, away.Id, home.Id, _clock);
        stage.AttachMatch(addFixture.Id, first.Id, legIndex: 1, _clock);
        stage.AttachMatch(addFixture.Id, second.Id, legIndex: 2, _clock);
        stage.Prepare(_clock);
        StartCupStage(stage, first, second);
        competition.Prepare(_clock);
        competition.Start(_clock);
        first.Start(_clock);
        if (startSecondLeg)
        {
            second.Start(_clock);
        }

        stages.Add(stage);
        matches.Add(first);
        matches.Add(second);
        await unitOfWork.SaveChangesAsync();
        return (first.Id, second.Id);
    }

    private async Task<(MatchId FirstLegId, MatchId SecondLegId)> SeedTwoLegCupWithIllegalFirstLegResultAsync(
        PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

        scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Two-leg correction"), SampleRegulations.Standard(), _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        competitions.Add(competition);

        var stage = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddRound("R1", new TieFormat(TieFormat.TwoLegs, aggregateScoring: true), _clock);
        stage.AddSlot("A");
        stage.AddSlot("B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "A", "B")]);
        var addFixture = stage.AddFixture(stage.Rounds[0].Id, _clock, "A", "B", "P1");
        stage.AddResolvedPopulationEntry(home.Id, _clock, ResolutionProvenance.Unverified());
        stage.AddResolvedPopulationEntry(away.Id, _clock, ResolutionProvenance.Unverified());
        stage.AssignEntryToSlot("A", home.Id, CompetitionInboundFeeds.For(stage, stage), _clock);
        stage.AssignEntryToSlot("B", away.Id, CompetitionInboundFeeds.For(stage, stage), _clock);
        var first = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        var second = Match.Create(competition.Id, stage.Id, away.Id, home.Id, _clock);
        stage.AttachMatch(addFixture.Id, first.Id, legIndex: 1, _clock);
        stage.AttachMatch(addFixture.Id, second.Id, legIndex: 2, _clock);
        stage.Prepare(_clock);
        StartCupStage(stage, first, second);
        competition.Prepare(_clock);
        competition.Start(_clock);
        first.Start(_clock);
        first.Finish(
            new MatchResult(
                ResultType.Played,
                new Score(1, 1),
                extraTimePlayed: true,
                penaltyShootoutScore: new PenaltyShootoutScore(4, 3)),
            _clock);

        stages.Add(stage);
        matches.Add(first);
        matches.Add(second);
        await unitOfWork.SaveChangesAsync();
        return (first.Id, second.Id);
    }

    private async Task<(StageId StageId, MatchId MatchId, DateTimeOffset Kickoff, ResourceId ResourceId)>
        SeedAttachedMatchWithPlacementAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

        var stageSchedulesRepository = scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Placed Match League"), SampleRegulations.Standard(), _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        competitions.Add(competition);

        var stage = Stage.Create(competition.Id, new StageName("Matchday 1"), SampleRegulations.Standard(), _clock);
        var matchday = stage.AddMatchday(1, _clock);
        var addFixture = stage.AddFixture(matchday.Id, _clock);
        competition.AddStage(stage.Id, _clock);

        var match = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        stage.AttachMatch(addFixture.Id, match.Id, legIndex: 1, _clock);

        var kickoff = new DateTimeOffset(2026, 9, 12, 18, 30, 0, TimeSpan.Zero);
        var resourceId = ResourceId.New();
        stage.Prepare(_clock);
        var schedule = new StageSchedule(stage.Id);
        schedule.ApplyMatchPlacements([new MatchPlacement(match.Id, kickoff, resourceId)], [match.Id], stage.AttachedMatchIds);
        stage.Start(_clock, []);

        stages.Add(stage);
        stageSchedulesRepository.AddSchedule(schedule);
        matches.Add(match);
        await unitOfWork.SaveChangesAsync();
        return (stage.Id, match.Id, kickoff, resourceId);
    }

    private void StartCupStage(Stage stage, Match first, Match second) =>
        stage.Start(_clock, CupMatchSnapshots(first, second));

    private static MatchParticipantSnapshot[] CupMatchSnapshots(Match first, Match second) =>
    [
        new(first.Id, first.HomeEntryId, first.AwayEntryId),
        new(second.Id, second.HomeEntryId, second.AwayEntryId)
    ];
}
