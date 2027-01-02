// -----------------------------------------------------------------------
// <copyright file="CompetitionJourneyClient.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Host.Contracts;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// Drives one competition through public HTTP routes only, naming teams instead of ids.
/// </summary>
internal sealed class CompetitionJourneyClient
{
    private readonly Dictionary<Guid, string> _names = [];
    private readonly Dictionary<string, Guid> _ids = new(StringComparer.Ordinal);

    private CompetitionJourneyClient(HttpClient client, Guid competitionId)
    {
        Client = client;
        CompetitionId = competitionId;
    }

    public HttpClient Client { get; }

    public Guid CompetitionId { get; }

    public static async Task<CompetitionJourneyClient> CreateAsync(HttpClient client, string name, params string[] teams)
    {
        using var created = await client.PostAsJsonAsync(
            "/api/competitions",
            new CreateCompetitionRequest($"{name} {Guid.CreateVersion7():N}"),
            HostJson.Options);
        var workspace = await ReadAsync<WorkspaceSummaryDto>(created, HttpStatusCode.Created);
        var journey = new CompetitionJourneyClient(client, workspace.Id);

        foreach (var team in teams)
        {
            using var added = await client.PostAsJsonAsync(
                $"/api/competitions/{journey.CompetitionId}/entries",
                new AddEntryRequest(team),
                HostJson.Options);
            var view = await ReadAsync<StructureViewDto>(added);
            var entryId = view.Participants.Entries.Single(entry => entry.DisplayName == team).EntryId;
            journey._ids.Add(team, entryId);
            journey._names.Add(entryId, team);
        }

        return journey;
    }

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        await ExpectAsync(response, expected);
        var body = await response.Content.ReadFromJsonAsync<T>(HostJson.Options);
        return body!;
    }

    public static async Task ExpectAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(
            expected,
            "{0} {1} answered {2}",
            response.RequestMessage!.Method,
            response.RequestMessage.RequestUri,
            body);
    }

    public Guid Id(string team) => _ids[team];

    public string Name(Guid entryId) => _names[entryId];

    public async Task PostAsync(string path, HttpStatusCode expected = HttpStatusCode.NoContent)
    {
        using var response = await Client.PostAsync(path, content: null);
        await ExpectAsync(response, expected);
    }

    public async Task PostAsync<TBody>(string path, TBody body, HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var response = await Client.PostAsJsonAsync(path, body, HostJson.Options);
        await ExpectAsync(response, expected);
    }

    public async Task PutAsync<TBody>(string path, TBody body, HttpStatusCode expected = HttpStatusCode.NoContent)
    {
        using var response = await Client.PutAsJsonAsync(path, body, HostJson.Options);
        await ExpectAsync(response, expected);
    }

    public async Task<T> GetAsync<T>(string path)
    {
        using var response = await Client.GetAsync(path);
        return await ReadAsync<T>(response);
    }

    public async Task<Guid> ConfigureStructureAsync(ConfigureStructureRequest request)
    {
        using var response = await Client.PostAsJsonAsync(
            $"/api/competitions/{CompetitionId}/structure",
            request,
            HostJson.Options);
        var body = await ReadAsync<ConfigureStructureResponse>(response);
        return body.Structure.Format.PrimaryStageId!.Value;
    }

    public async Task<Guid> AddStageAsync(AddCompetitionStageRequest request)
    {
        using var response = await Client.PostAsJsonAsync(
            $"/api/competitions/{CompetitionId}/stages",
            request,
            HostJson.Options);
        var body = await ReadAsync<AddCompetitionStageResponse>(response, HttpStatusCode.Created);
        return body.StageId;
    }

    public Task SetEveryTeamAsManualEntryAsync(Guid stageId) =>
        PutAsync($"/api/stages/{stageId}/manual-entries", new ReplaceStageManualEntriesRequest([.. _ids.Values], []));

    public Task<StageOverviewDto> StageAsync(Guid stageId) => GetAsync<StageOverviewDto>($"/api/stages/{stageId}");

    public Task<List<MatchSummaryDto>> MatchesAsync(Guid stageId) =>
        GetAsync<List<MatchSummaryDto>>($"/api/stages/{stageId}/matches");

    /// <summary>
    /// Starts then finishes every match of the list with the score written for its two teams.
    /// </summary>
    public async Task PlayAsync(IEnumerable<MatchSummaryDto> matches, params PlannedScore[] scores)
    {
        var remaining = scores.ToList();
        foreach (var match in matches)
        {
            var home = match.Home.DisplayName!;
            var away = match.Away.DisplayName!;
            var score = remaining.Single(planned => planned.IsBetween(home, away));
            remaining.Remove(score);
            await PlayAsync(match.MatchId, score.ToRequest(home));
        }

        remaining.Should().BeEmpty("every planned score belongs to a generated match");
    }

    public async Task PlayAsync(Guid matchId, FinishMatchRequest result)
    {
        await PostAsync($"/api/matches/{matchId}/start");
        var seen = result with { ExpectedRunningScore = new RunningScoreRequest(0, 0) };
        await PostAsync($"/api/matches/{matchId}/finish", seen, HttpStatusCode.NoContent);
    }

    public Task CompleteStageAsync(Guid stageId) => PostAsync($"/api/stages/{stageId}/complete");

    public Task CompleteCompetitionAsync() =>
        PostAsync(
            $"/api/competitions/{CompetitionId}/complete",
            new CompleteCompetitionRequest(CompletionMode.Normal),
            HttpStatusCode.NoContent);

    public Task<OverviewViewDto> OverviewAsync() =>
        GetAsync<OverviewViewDto>($"/api/competitions/{CompetitionId}/overview");

    public Task<ConsultationViewDto> ConsultationAsync() =>
        GetAsync<ConsultationViewDto>($"/api/competitions/{CompetitionId}/consultation");

    /// <summary>
    /// A score written from the first team's point of view, whichever side the product gives it.
    /// </summary>
    internal sealed record PlannedScore(
        string First,
        int FirstGoals,
        int SecondGoals,
        string Second,
        ResultType Type = ResultType.Played)
    {
        public bool IsBetween(string home, string away) =>
            (home == First && away == Second) || (home == Second && away == First);

        public FinishMatchRequest ToRequest(string home) =>
            home == First
                ? new FinishMatchRequest(Type, FirstGoals, SecondGoals)
                : new FinishMatchRequest(Type, SecondGoals, FirstGoals);
    }
}
