// -----------------------------------------------------------------------
// <copyright file="MatchSheetEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-4")]
[Trait("Category", "Integration")]
public sealed class MatchSheetEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 31, 9, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Match_sheet_live_and_facts_flow_persists_and_surfaces_in_detailAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedScheduledMatchWithRosterAsync(factory);
        using var client = factory.CreateClient();

        using (var addStarter = await client.PostAsJsonAsync(
            AddParticipationUri(seed.MatchId),
            new AddDeclaredParticipationRequest(
                seed.DupontId.Value,
                Side.Home,
                CompositionStatus.Starter,
                JerseyNumber: 9),
            HostJson.Options))
        {
            addStarter.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var addBench = await client.PostAsJsonAsync(
            AddParticipationUri(seed.MatchId),
            new AddDeclaredParticipationRequest(
                seed.MartinId.Value,
                Side.Home,
                CompositionStatus.Bench),
            HostJson.Options))
        {
            addBench.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var addAway = await client.PostAsJsonAsync(
            AddParticipationUri(seed.MatchId),
            new AddDeclaredParticipationRequest(
                seed.RivalId.Value,
                Side.Away,
                CompositionStatus.Starter),
            HostJson.Options))
        {
            addAway.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var start = await client.PostAsync(StartUri(seed.MatchId), content: null))
        {
            start.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var runningScore = await client.PutAsJsonAsync(
            RunningScoreUri(seed.MatchId),
            new SetRunningScoreRequest(2, 0, new RunningScoreRequest(0, 0)),
            HostJson.Options))
        {
            runningScore.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var goal = await client.PostAsJsonAsync(
            RecordedGoalsUri(seed.MatchId),
            new RecordGoalRequest(seed.DupontId.Value, Side.Home, [], seed.MartinId.Value),
            HostJson.Options))
        {
            goal.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var substitution = await client.PostAsJsonAsync(
            RecordedSubstitutionsUri(seed.MatchId),
            new RecordSubstitutionRequest(seed.DupontId.Value, seed.MartinId.Value, Side.Home),
            HostJson.Options))
        {
            substitution.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var disciplinary = await client.PostAsJsonAsync(
            RecordedDisciplinaryEventsUri(seed.MatchId),
            new RecordDisciplinaryEventRequest(seed.RivalId.Value, DisciplinaryType.Yellow),
            HostJson.Options))
        {
            disciplinary.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var detailResponse = await client.GetAsync($"/api/matches/{seed.MatchId.Value}");
        detailResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var detail = await detailResponse.Content.ReadFromJsonAsync<MatchDetailDto>(HostJson.Options);
        detail.Should().NotBeNull();
        detail.HasObservedLive.Should().BeTrue();
        detail.RunningScore.Should().Be(new MatchScoreDto(2, 0));
        detail.DeclaredParticipations.Should().HaveCount(3);
        detail.RecordedGoals.Should().ContainSingle();
        detail.RecordedGoals[0].ScorerDisplayName.Should().Be("Dupont");
        detail.RecordedGoals[0].AssisterDisplayName.Should().Be("Martin");
        detail.RecordedSubstitutions.Should().ContainSingle();
        detail.RecordedDisciplinaryEvents.Should().ContainSingle();
        detail.RecordedDisciplinaryEvents[0].MemberDisplayName.Should().Be("Rival");

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(seed.MatchId);
        loaded!.DeclaredParticipations.Should().HaveCount(3);
        loaded.RecordedGoals.Should().ContainSingle();
        loaded.RecordedSubstitutions.Should().ContainSingle();
        loaded.RecordedDisciplinaryEvents.Should().ContainSingle();
        loaded.RunningScore.Should().Be(new RunningScore(2, 0));
    }

    [IntegrationFact]
    public async Task Running_score_with_a_misspelled_member_returns_400_and_keeps_the_scoreAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedLiveMatchWithSheetAsync(factory);
        using var client = factory.CreateClient();
        using var set = await client.PutAsJsonAsync(RunningScoreUri(seed.MatchId), new SetRunningScoreRequest(2, 1, new RunningScoreRequest(0, 0)), HostJson.Options);
        set.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var response = await client.PutAsJsonAsync(
            RunningScoreUri(seed.MatchId),
            new { homeGoals = 3, away = 1, expectedRunningScore = new { homeGoals = 2, awayGoals = 1 } },
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReloadAsync(factory, seed.MatchId)).RunningScore.Should().Be(new RunningScore(2, 1));
    }

    [IntegrationFact]
    public async Task Jersey_number_is_cleared_by_null_and_kept_when_the_member_is_omittedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedScheduledMatchWithSheetAsync(factory);
        using var client = factory.CreateClient();
        var uri = new Uri(
            $"/api/matches/{seed.MatchId.Value}/declared-participations/{seed.DupontId.Value}/jersey-number",
            UriKind.Relative);
        using var set = await client.PutAsJsonAsync(uri, new SetDeclaredParticipationJerseyNumberRequest(9), HostJson.Options);
        set.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var omitted = await client.PutAsJsonAsync(uri, new { }, HostJson.Options);

        omitted.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReloadAsync(factory, seed.MatchId)).DeclaredParticipations
            .Single(p => p.Id == seed.DupontId).JerseyNumber.Should().NotBeNull();

        using var cleared = await client.PutAsJsonAsync(uri, new SetDeclaredParticipationJerseyNumberRequest(null), HostJson.Options);

        cleared.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ReloadAsync(factory, seed.MatchId)).DeclaredParticipations
            .Single(p => p.Id == seed.DupontId).JerseyNumber.Should().BeNull();
    }

    [IntegrationFact]
    public async Task AddDeclaredParticipation_when_match_missing_returns_404_MatchNotFoundAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            AddParticipationUri(MatchId.New()),
            new AddDeclaredParticipationRequest(
                Guid.CreateVersion7(),
                Side.Home,
                CompositionStatus.Starter),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem).Should().Be(ApplicationErrorCodes.MatchNotFound);
    }

    [IntegrationFact]
    public async Task AddDeclaredParticipation_when_member_not_eligible_returns_409_ParticipationNotEligibleAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedScheduledMatchWithRosterAsync(factory);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            AddParticipationUri(seed.MatchId),
            new AddDeclaredParticipationRequest(
                Guid.CreateVersion7(),
                Side.Home,
                CompositionStatus.Starter),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem).Should().Be(ApplicationErrorCodes.ParticipationNotEligible);
    }

    [IntegrationFact]
    public async Task SetRunningScore_when_scheduled_returns_409_InvalidTransitionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedScheduledMatchWithRosterAsync(factory);
        using var client = factory.CreateClient();

        using var response = await client.PutAsJsonAsync(
            RunningScoreUri(seed.MatchId),
            new SetRunningScoreRequest(1, 0, new RunningScoreRequest(0, 0)),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem).Should().Be(MatchErrorCodes.RunningScoreImmutable);
    }

    [IntegrationFact]
    public async Task RemoveRecordedGoal_on_live_match_persistsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedLiveMatchWithSheetAsync(factory);
        using var client = factory.CreateClient();

        GoalId goalId;
        using (var scope = factory.Services.CreateScope())
        {
            var loaded = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(seed.MatchId);
            goalId = loaded!.RecordedGoals.Single().Id;
        }

        using (var removeGoal = await client.DeleteAsync(RecordedGoalUri(seed.MatchId, goalId)))
        {
            removeGoal.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var detailResponse = await client.GetAsync($"/api/matches/{seed.MatchId.Value}");
        var detail = await detailResponse.Content.ReadFromJsonAsync<MatchDetailDto>(HostJson.Options);
        detail!.RecordedGoals.Should().BeEmpty();
    }

    [IntegrationFact]
    public async Task DeclaredParticipation_mutations_on_scheduled_match_persistAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedScheduledMatchWithSheetAsync(factory);
        using var client = factory.CreateClient();

        using (var removeParticipation = await client.DeleteAsync(
            ParticipationUri(seed.MatchId, seed.MartinId)))
        {
            removeParticipation.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var changeStatus = await client.PutAsJsonAsync(
            CompositionStatusUri(seed.MatchId, seed.DupontId),
            new ChangeDeclaredParticipationCompositionStatusRequest(CompositionStatus.Bench),
            HostJson.Options))
        {
            changeStatus.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var jersey = await client.PutAsJsonAsync(
            JerseyNumberUri(seed.MatchId, seed.DupontId),
            new SetDeclaredParticipationJerseyNumberRequest(10),
            HostJson.Options))
        {
            jersey.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var detailResponse = await client.GetAsync($"/api/matches/{seed.MatchId.Value}");
        var detail = await detailResponse.Content.ReadFromJsonAsync<MatchDetailDto>(HostJson.Options);
        detail!.DeclaredParticipations.Should().HaveCount(2);
        detail.DeclaredParticipations.Should().NotContain(p => p.MemberId == seed.MartinId.Value);
        detail.DeclaredParticipations.Should().ContainSingle(p =>
            p.MemberId == seed.DupontId.Value
            && p.CompositionStatus == CompositionStatus.Bench
            && p.JerseyNumber == 10);
    }

    [IntegrationFact]
    public async Task Running_score_write_based_on_an_outdated_score_is_refusedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedLiveMatchWithSheetAsync(factory);
        using var client = factory.CreateClient();
        var expected = new RunningScoreRequest(0, 0);
        using var homeGoal = await client.PutAsJsonAsync(
            RunningScoreUri(seed.MatchId), new SetRunningScoreRequest(1, 0, expected), HostJson.Options);
        homeGoal.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var awayGoal = await client.PutAsJsonAsync(
            RunningScoreUri(seed.MatchId), new SetRunningScoreRequest(0, 1, expected), HostJson.Options);
        using var sameAsStored = await client.PutAsJsonAsync(
            RunningScoreUri(seed.MatchId), new SetRunningScoreRequest(1, 0, expected), HostJson.Options);

        foreach (var refused in new[] { awayGoal, sameAsStored })
        {
            refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
            var problem = await refused.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
            GetCode(problem).Should().Be(ApplicationErrorCodes.RunningScoreChanged);
        }

        (await ReloadAsync(factory, seed.MatchId)).RunningScore.Should().Be(new RunningScore(1, 0));
    }

    [IntegrationFact]
    public async Task Concurrent_running_score_writes_from_the_same_score_apply_only_onceAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedLiveMatchWithSheetAsync(factory);
        using var client = factory.CreateClient();
        var expected = new RunningScoreRequest(0, 0);

        var responses = await Task.WhenAll(
            client.PutAsJsonAsync(RunningScoreUri(seed.MatchId), new SetRunningScoreRequest(1, 0, expected), HostJson.Options),
            client.PutAsJsonAsync(RunningScoreUri(seed.MatchId), new SetRunningScoreRequest(0, 1, expected), HostJson.Options));

        responses.Select(response => response.StatusCode).Should()
            .BeEquivalentTo([HttpStatusCode.NoContent, HttpStatusCode.Conflict]);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [IntegrationFact]
    public async Task Running_score_write_without_the_expected_score_returns_400Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedLiveMatchWithSheetAsync(factory);
        using var client = factory.CreateClient();

        using var response = await client.PutAsJsonAsync(
            RunningScoreUri(seed.MatchId), new { homeGoals = 1, awayGoals = 0 }, HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReloadAsync(factory, seed.MatchId)).RunningScore.Should().Be(new RunningScore(0, 0));
    }

    [IntegrationFact]
    public async Task Finish_based_on_an_outdated_running_score_is_refusedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedLiveMatchWithSheetAsync(factory);
        using var client = factory.CreateClient();
        var finishUri = new Uri($"/api/matches/{seed.MatchId.Value}/finish", UriKind.Relative);
        using var goal = await client.PutAsJsonAsync(
            RunningScoreUri(seed.MatchId),
            new SetRunningScoreRequest(1, 0, new RunningScoreRequest(0, 0)),
            HostJson.Options);
        goal.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var outdated = await client.PostAsJsonAsync(
            finishUri,
            new FinishMatchRequest(ResultType.Played, 0, 0, ExpectedRunningScore: new RunningScoreRequest(0, 0)),
            HostJson.Options);
        using var unaware = await client.PostAsJsonAsync(
            finishUri, new FinishMatchRequest(ResultType.Played, 0, 0), HostJson.Options);

        outdated.StatusCode.Should().Be(HttpStatusCode.Conflict);
        unaware.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReloadAsync(factory, seed.MatchId)).Status.Should().Be(MatchStatus.Live);

        // The result itself may still differ from the running score the caller saw.
        using var current = await client.PostAsJsonAsync(
            finishUri,
            new FinishMatchRequest(ResultType.Played, 2, 0, ExpectedRunningScore: new RunningScoreRequest(1, 0)),
            HostJson.Options);

        current.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ReloadAsync(factory, seed.MatchId)).Status.Should().Be(MatchStatus.Finished);
    }

    [IntegrationFact]
    public async Task Goal_is_refused_when_the_match_holds_one_the_caller_has_not_seenAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedLiveMatchWithSheetAsync(factory);
        using var client = factory.CreateClient();
        var seeded = (await ReloadAsync(factory, seed.MatchId)).RecordedGoals.Single().Id.Value;
        var unaware = new RecordGoalRequest(seed.DupontId.Value, Side.Home, [seeded]);
        using var first = await client.PostAsJsonAsync(RecordedGoalsUri(seed.MatchId), unaware, HostJson.Options);
        first.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var refused = await client.PostAsJsonAsync(RecordedGoalsUri(seed.MatchId), unaware, HostJson.Options);

        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await refused.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem).Should().Be(ApplicationErrorCodes.RecordedGoalsChanged);
        var stored = (await ReloadAsync(factory, seed.MatchId)).RecordedGoals;
        stored.Should().HaveCount(2);

        // A second goal by the same scorer is accepted once the first one has been seen.
        // The other listed identity stands for a goal removed in the meantime.
        using var second = await client.PostAsJsonAsync(
            RecordedGoalsUri(seed.MatchId),
            new RecordGoalRequest(seed.DupontId.Value, Side.Home, [.. stored.Select(goal => goal.Id.Value), Guid.NewGuid()]),
            HostJson.Options);
        second.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ReloadAsync(factory, seed.MatchId)).RecordedGoals.Should().HaveCount(3);
    }

    [IntegrationFact]
    public async Task Concurrent_goals_from_the_same_list_are_recorded_only_onceAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedLiveMatchWithSheetAsync(factory);
        using var client = factory.CreateClient();
        var seeded = (await ReloadAsync(factory, seed.MatchId)).RecordedGoals.Single().Id.Value;
        var request = new RecordGoalRequest(seed.DupontId.Value, Side.Home, [seeded]);

        var responses = await Task.WhenAll(
            client.PostAsJsonAsync(RecordedGoalsUri(seed.MatchId), request, HostJson.Options),
            client.PostAsJsonAsync(RecordedGoalsUri(seed.MatchId), request, HostJson.Options));

        responses.Select(response => response.StatusCode).Should()
            .BeEquivalentTo([HttpStatusCode.NoContent, HttpStatusCode.Conflict]);
        foreach (var response in responses)
        {
            response.Dispose();
        }

        (await ReloadAsync(factory, seed.MatchId)).RecordedGoals.Should().HaveCount(2);
    }

    private static Uri StartUri(MatchId matchId) =>
        new($"/api/matches/{matchId.Value}/start", UriKind.Relative);

    private static Uri AddParticipationUri(MatchId matchId) =>
        new($"/api/matches/{matchId.Value}/declared-participations", UriKind.Relative);

    private static Uri ParticipationUri(MatchId matchId, MemberId memberId) =>
        new($"/api/matches/{matchId.Value}/declared-participations/{memberId.Value}", UriKind.Relative);

    private static Uri CompositionStatusUri(MatchId matchId, MemberId memberId) =>
        new($"/api/matches/{matchId.Value}/declared-participations/{memberId.Value}/composition-status", UriKind.Relative);

    private static Uri JerseyNumberUri(MatchId matchId, MemberId memberId) =>
        new($"/api/matches/{matchId.Value}/declared-participations/{memberId.Value}/jersey-number", UriKind.Relative);

    private static Uri RunningScoreUri(MatchId matchId) =>
        new($"/api/matches/{matchId.Value}/running-score", UriKind.Relative);

    private static Uri RecordedGoalsUri(MatchId matchId) =>
        new($"/api/matches/{matchId.Value}/recorded-goals", UriKind.Relative);

    private static Uri RecordedGoalUri(MatchId matchId, GoalId goalId) =>
        new($"/api/matches/{matchId.Value}/recorded-goals/{goalId.Value}", UriKind.Relative);

    private static Uri RecordedSubstitutionsUri(MatchId matchId) =>
        new($"/api/matches/{matchId.Value}/recorded-substitutions", UriKind.Relative);

    private static Uri RecordedDisciplinaryEventsUri(MatchId matchId) =>
        new($"/api/matches/{matchId.Value}/recorded-disciplinary-events", UriKind.Relative);

    private static string? GetCode(ProblemDetails? problem) =>
        problem is null || !problem.Extensions.TryGetValue("code", out var raw) || raw is null
            ? null
            : raw switch
            {
                string text => text,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
                _ => raw.ToString()
            };

    private async Task<MatchSeed> SeedScheduledMatchWithRosterAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var standard = SampleRegulations.Standard();
        var regulation = new Regulation(
            standard.EntryRules,
            standard.MatchRules,
            standard.StandingRules,
            new DisciplinaryRules([DisciplinaryType.Yellow, DisciplinaryType.Red]));
        var competition = Competition.Create(new CompetitionName("Sheet Host Cup"), regulation, _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        var dupont = competition.AddDeclaredMember(home.Id, "Dupont", DeclaredMemberRole.Player, _clock);
        var martin = competition.AddDeclaredMember(home.Id, "Martin", DeclaredMemberRole.Player, _clock);
        var rival = competition.AddDeclaredMember(away.Id, "Rival", DeclaredMemberRole.Player, _clock);
        competitions.Add(competition);

        var stage = Stage.Create(competition.Id, new StageName("Stage 1"), regulation, _clock);
        stage.AddMatchday(1, _clock);
        competition.AddStage(stage.Id, _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);
        stages.Add(stage);

        var match = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        matches.Add(match);
        await unitOfWork.SaveChangesAsync();

        return new MatchSeed(match.Id, dupont.Id, martin.Id, rival.Id);
    }

    private static async Task<Match> ReloadAsync(PlayUpWebApplicationFactory factory, MatchId matchId)
    {
        using var scope = factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(matchId))!;
    }

    private async Task<MatchSeed> SeedScheduledMatchWithSheetAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var standard = SampleRegulations.Standard();
        var regulation = new Regulation(
            standard.EntryRules,
            standard.MatchRules,
            standard.StandingRules,
            DisciplinaryRules.None);
        var competition = Competition.Create(new CompetitionName("Scheduled Sheet Cup"), regulation, _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        var dupont = competition.AddDeclaredMember(home.Id, "Dupont", DeclaredMemberRole.Player, _clock);
        var martin = competition.AddDeclaredMember(home.Id, "Martin", DeclaredMemberRole.Player, _clock);
        var rival = competition.AddDeclaredMember(away.Id, "Rival", DeclaredMemberRole.Player, _clock);
        competitions.Add(competition);

        var stage = Stage.Create(competition.Id, new StageName("Stage 1"), regulation, _clock);
        stage.AddMatchday(1, _clock);
        competition.AddStage(stage.Id, _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);
        stages.Add(stage);

        var match = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        match.AddDeclaredParticipation(dupont.Id, Side.Home, CompositionStatus.Starter, _clock);
        match.AddDeclaredParticipation(martin.Id, Side.Home, CompositionStatus.Bench, _clock);
        match.AddDeclaredParticipation(rival.Id, Side.Away, CompositionStatus.Starter, _clock);
        matches.Add(match);
        await unitOfWork.SaveChangesAsync();

        return new MatchSeed(match.Id, dupont.Id, martin.Id, rival.Id);
    }

    private async Task<MatchSeed> SeedLiveMatchWithSheetAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var standard = SampleRegulations.Standard();
        var regulation = new Regulation(
            standard.EntryRules,
            standard.MatchRules,
            standard.StandingRules,
            new DisciplinaryRules([DisciplinaryType.Yellow]));
        var competition = Competition.Create(new CompetitionName("Mutation Host Cup"), regulation, _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        var dupont = competition.AddDeclaredMember(home.Id, "Dupont", DeclaredMemberRole.Player, _clock);
        var martin = competition.AddDeclaredMember(home.Id, "Martin", DeclaredMemberRole.Player, _clock);
        var rival = competition.AddDeclaredMember(away.Id, "Rival", DeclaredMemberRole.Player, _clock);
        competitions.Add(competition);

        var stage = Stage.Create(competition.Id, new StageName("Stage 1"), regulation, _clock);
        stage.AddMatchday(1, _clock);
        competition.AddStage(stage.Id, _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);
        stages.Add(stage);

        var match = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        match.AddDeclaredParticipation(dupont.Id, Side.Home, CompositionStatus.Starter, _clock);
        match.AddDeclaredParticipation(martin.Id, Side.Home, CompositionStatus.Bench, _clock);
        match.AddDeclaredParticipation(rival.Id, Side.Away, CompositionStatus.Starter, _clock);
        match.Start(_clock);
        match.RecordGoal(dupont.Id, Side.Home, _clock);
        matches.Add(match);
        await unitOfWork.SaveChangesAsync();

        return new MatchSeed(match.Id, dupont.Id, martin.Id, rival.Id);
    }

    private sealed record MatchSeed(MatchId MatchId, MemberId DupontId, MemberId MartinId, MemberId RivalId);
}
