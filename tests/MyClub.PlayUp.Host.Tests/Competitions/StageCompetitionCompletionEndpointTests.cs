// -----------------------------------------------------------------------
// <copyright file="StageCompetitionCompletionEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-2")]
[Trait("Category", "Integration")]
public sealed class StageCompetitionCompletionEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Complete_cup_without_final_returns_409_with_missing_planned_matchesAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await SeedCupSemisPlayedWithoutFinalAsync(client);

        using var response = await client.PostAsync($"/api/stages/{stageId}/complete", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.StageCompletionBlocked);
        GetReasons(problem!).Should().Contain(CompleteStage.ReasonMissingPlannedMatches);
    }

    [IntegrationFact]
    public async Task Complete_normal_with_draft_championship_never_generated_returns_409Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var competitionId = await SeedDraftChampionshipNeverGeneratedAsync(factory);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId.Value}/complete",
            new { mode = "Normal" },
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.CompletionNotAllowed);
        GetReasons(problem!).Should().Contain(CompletionAnalyzer.ReasonMissingPlannedMatches);
    }

    [IntegrationFact]
    public async Task Complete_normal_leaves_no_running_or_suspended_stageAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var competitionId = await SeedFinishedRunningChampionshipAsync(factory);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId.Value}/complete",
            new { mode = "Normal" },
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var structureResponse = await client.GetAsync($"/api/competitions/{competitionId.Value}/structure");
        structureResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var structure = await structureResponse.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        structure!.Stages.Should().OnlyContain(stage =>
            stage.Status != StageStatus.Running && stage.Status != StageStatus.Suspended);
        structure.Stages.Should().ContainSingle(stage => stage.Status == StageStatus.Completed);
    }

    [IntegrationFact]
    public async Task Complete_administrative_keeps_open_matches_and_reads_succeedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedRunningChampionshipWithOpenMatchAsync(factory);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{seed.CompetitionId.Value}/complete",
            new { mode = "Administrative" },
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var structureResponse = await client.GetAsync($"/api/competitions/{seed.CompetitionId.Value}/structure");
        structureResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var structure = await structureResponse.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        structure!.Stages.Should().ContainSingle(stage => stage.Status == StageStatus.Completed);

        using var matchResponse = await client.GetAsync($"/api/matches/{seed.MatchId.Value}");
        matchResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        using var overviewResponse = await client.GetAsync($"/api/competitions/{seed.CompetitionId.Value}/overview");
        overviewResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = factory.Services.CreateScope();
        var match = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
            .GetByIdForUpdateAsync(seed.MatchId);
        match!.Status.Should().Be(MatchStatus.Scheduled);

        using var qualification = await client.PostAsync(
            $"/api/stages/{seed.StageId.Value}/qualification/apply",
            content: null);
        qualification.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await qualification.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.ConsequenceOperationNotAllowed);
    }

    private static async Task<Guid> SeedCupSemisPlayedWithoutFinalAsync(HttpClient client)
    {
        using var created = await client.PostAsJsonAsync("/api/competitions", new { name = "Cup complete Host" }, HostJson.Options);
        created.EnsureSuccessStatusCode();
        var competition = await created.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options);
        var competitionId = competition!.Id;

        var entryIds = new List<Guid>();
        for (var index = 0; index < 4; index++)
        {
            using var entryResponse = await client.PostAsJsonAsync(
                $"/api/competitions/{competitionId}/entries",
                new { displayName = $"T{index}", shortName = $"T{index}" },
                HostJson.Options);
            entryResponse.EnsureSuccessStatusCode();
            var entry = await entryResponse.Content.ReadFromJsonAsync<JsonElement>(HostJson.Options);
            var createdEntry = entry.GetProperty("participants").GetProperty("entries")
                .EnumerateArray()
                .Single(row => row.GetProperty("displayName").GetString() == $"T{index}");
            entryIds.Add(createdEntry.GetProperty("entryId").GetGuid());
        }

        using var structureResponse = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new
            {
                format = "Cup",
                stageName = "Tableau",
                firstRoundConfrontations = 2,
                roundCount = 2,
                thirdPlace = false
            },
            HostJson.Options);
        structureResponse.EnsureSuccessStatusCode();
        var structure = await structureResponse.Content.ReadFromJsonAsync<JsonElement>(HostJson.Options);
        var stageId = structure.GetProperty("structure").GetProperty("format").GetProperty("primaryStageId").GetGuid();

        using var manual = await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/manual-entries",
            new { entryIds, expectedEntryIds = Array.Empty<Guid>() },
            HostJson.Options);
        manual.EnsureSuccessStatusCode();
        for (var index = 0; index < entryIds.Count; index++)
        {
            using var assigned = await client.PutAsJsonAsync(
                $"/api/stages/{stageId}/slots/S{index + 1}/assignment",
                new { entryId = entryIds[index], expectedEntryId = (Guid?)null },
                HostJson.Options);
            assigned.EnsureSuccessStatusCode();
        }

        (await client.PostAsync($"/api/stages/{stageId}/prepare", content: null)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/competitions/{competitionId}/prepare", content: null)).EnsureSuccessStatusCode();
        using var materialized = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/matches/materialize-from-slots",
            new { planEntireRound = true },
            HostJson.Options);
        materialized.EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/stages/{stageId}/start", content: null)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/competitions/{competitionId}/start", content: null)).EnsureSuccessStatusCode();

        using var overviewResponse = await client.GetAsync($"/api/stages/{stageId}");
        overviewResponse.EnsureSuccessStatusCode();
        var overview = await overviewResponse.Content.ReadFromJsonAsync<StageOverviewDto>(HostJson.Options);
        foreach (var pair in overview!.BracketPairs.Where(pair => pair.RoundNumber == 1))
        {
            var fixture = overview.Rounds
                .SelectMany(round => round.Fixtures)
                .Single(row => row.SlotAKey == pair.SlotAKey && row.SlotBKey == pair.SlotBKey);
            var matchId = fixture.Attachments.Single().MatchId;
            (await client.PostAsync($"/api/matches/{matchId}/start", content: null)).EnsureSuccessStatusCode();
            using var finished = await client.PostAsJsonAsync(
                $"/api/matches/{matchId}/finish",
                new { type = "Played", homeGoals = 1, awayGoals = 0, expectedRunningScore = new { homeGoals = 0, awayGoals = 0 } },
                HostJson.Options);
            finished.EnsureSuccessStatusCode();
            (await client.PostAsync(
                $"/api/stages/{stageId}/fixtures/{fixture.Id}/apply-progression",
                content: null)).EnsureSuccessStatusCode();
        }

        return stageId;
    }

    private async Task<CompetitionId> SeedDraftChampionshipNeverGeneratedAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Draft never generated", _clock)
            .WithTeams(2)
            .WithStructure(StructureIntent.Championship("League"));
        situation.RequirePrimaryStage().ReplaceManualEntries(
            [.. situation.Competition.Entries.Select(entry => entry.Id)],
            _clock);
        situation.PrepareCompetition().StartCompetition();
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return situation.Competition.Id;
    }

    private async Task<CompetitionId> SeedFinishedRunningChampionshipAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = await PersistChampionshipAsync(scope.ServiceProvider, finishMatches: true);
        return situation.Situation.Competition.Id;
    }

    private async Task<(CompetitionId CompetitionId, StageId StageId, MatchId MatchId)>
        SeedRunningChampionshipWithOpenMatchAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = await PersistChampionshipAsync(scope.ServiceProvider, finishMatches: false);
        return (situation.Situation.Competition.Id, situation.Stage.Id, situation.MatchId);
    }

    private async Task<(TestCompetition Situation, Stage Stage, MatchId MatchId)> PersistChampionshipAsync(
        IServiceProvider services,
        bool finishMatches)
    {
        var situation = TestCompetition.Create(finishMatches ? "Finished running" : "Admin open Host", _clock)
            .WithTeams(2)
            .WithStructure(StructureIntent.Championship("League"));
        var stage = situation.RequirePrimaryStage();
        stage.ReplaceManualEntries([.. situation.Competition.Entries.Select(entry => entry.Id)], _clock);
        situation.PreparePrimaryStage();
        var draws = situation.DrawsByStage.GetValueOrDefault(stage.Id) ?? new StageDraws(stage.Id);
        var created = MaterializeMatches.Execute(
            situation.Competition,
            stage,
            draws,
            [],
            _clock,
            situation.Stages);
        foreach (var match in created.CreatedMatches)
        {
            situation.TrackMatch(match);
            if (finishMatches)
            {
                match.Start(_clock);
                match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
            }
        }

        situation.PrepareCompetition().StartCompetition().StartPrimaryStage();
        await HostTestPersist.PersistAsync(services, situation);
        return (situation, stage, created.CreatedMatches[0].Id);
    }

    private static string? GetCode(ProblemDetails problem) =>
        !problem.Extensions.TryGetValue("code", out var raw) || raw is null
            ? null
            : raw switch
            {
                string text => text,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
                _ => raw.ToString()
            };

    private static IReadOnlyList<string> GetReasons(ProblemDetails problem) =>
        !problem.Extensions.TryGetValue("reasons", out var raw) || raw is null
            ? []
            : raw switch
            {
                JsonElement { ValueKind: JsonValueKind.Array } element => [
                    .. element.EnumerateArray().Select(item => item.GetString()!)
                ]!,
                IEnumerable<string> texts => [.. texts],
                _ => []
            };
}
