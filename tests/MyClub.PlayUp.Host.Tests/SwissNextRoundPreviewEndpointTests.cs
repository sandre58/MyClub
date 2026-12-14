// -----------------------------------------------------------------------
// <copyright file="SwissNextRoundPreviewEndpointTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class SwissNextRoundPreviewEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 26, 15, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Preview_then_generate_with_fingerprint_creates_roundAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedRunningSwissAsync(factory, participantCount: 4);

        using var client = factory.CreateClient();
        using var previewResponse = await client.GetAsync(PreviewUri(stageId));
        previewResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var preview = await previewResponse.Content.ReadFromJsonAsync<SwissNextRoundPreviewDto>(HostJson.Options);
        preview.Should().NotBeNull();
        preview!.Ready.Should().BeTrue();
        preview.Pairs.Should().HaveCount(2);
        preview.PreviewFingerprint.Should().NotBeNullOrEmpty();

        var matchdayCountBefore = await CountMatchdaysAsync(factory, stageId);
        using var generateResponse = await client.PostAsJsonAsync(
            GenerateNextRoundUri(stageId),
            new GenerateNextRoundRequest(preview.PreviewFingerprint));
        generateResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var matchdayCountAfter = await CountMatchdaysAsync(factory, stageId);
        matchdayCountAfter.Should().Be(matchdayCountBefore + 1);
    }

    [IntegrationFact]
    public async Task Preview_json_omits_standings_on_first_round_and_includes_camelCase_after_resultsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedRunningSwissAsync(factory, participantCount: 4);

        using var client = factory.CreateClient();
        using var roundOnePreview = await client.GetAsync(PreviewUri(stageId));
        roundOnePreview.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var roundOneDoc = JsonDocument.Parse(await roundOnePreview.Content.ReadAsStringAsync()))
        {
            roundOneDoc.RootElement.TryGetProperty("standings", out _).Should().BeFalse();
            roundOneDoc.RootElement.GetProperty("ready").GetBoolean().Should().BeTrue();
        }

        using var roundOne = await client.PostAsync(GenerateNextRoundUri(stageId), content: null);
        roundOne.StatusCode.Should().Be(HttpStatusCode.OK);
        await FinishRoundOneAsync(factory, stageId);

        using var roundTwoPreview = await client.GetAsync(PreviewUri(stageId));
        roundTwoPreview.StatusCode.Should().Be(HttpStatusCode.OK);
        using var roundTwoDoc = JsonDocument.Parse(await roundTwoPreview.Content.ReadAsStringAsync());
        var standings = roundTwoDoc.RootElement.GetProperty("standings");
        standings.ValueKind.Should().Be(JsonValueKind.Array);
        standings.GetArrayLength().Should().Be(4);
        var first = standings[0];
        first.TryGetProperty("entryId", out var entryId).Should().BeTrue();
        entryId.GetString().Should().NotBeNullOrEmpty();
        first.GetProperty("rank").GetInt32().Should().BeGreaterThan(0);
        first.GetProperty("points").GetInt32().Should().BeGreaterThanOrEqualTo(0);
        roundTwoDoc.RootElement.GetProperty("previewFingerprint").GetString().Should().NotBeNullOrEmpty();
    }

    [IntegrationFact]
    public async Task Preview_alone_persists_nothingAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedRunningSwissAsync(factory, participantCount: 3);

        using var client = factory.CreateClient();
        using var previewResponse = await client.GetAsync(PreviewUri(stageId));
        previewResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var matches = await ListMatchesAsync(factory, stageId);
        matches.Should().BeEmpty();
        (await CountMatchdaysAsync(factory, stageId)).Should().Be(0);
    }

    [IntegrationFact]
    public async Task Generate_with_stale_fingerprint_returns_conflict_without_writeAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedRunningSwissAsync(factory, participantCount: 4);

        using var client = factory.CreateClient();
        using var roundOne = await client.PostAsync(GenerateNextRoundUri(stageId), content: null);
        roundOne.StatusCode.Should().Be(HttpStatusCode.OK);

        await FinishRoundOneAsync(factory, stageId);

        using var previewResponse = await client.GetAsync(PreviewUri(stageId));
        var preview = await previewResponse.Content.ReadFromJsonAsync<SwissNextRoundPreviewDto>(HostJson.Options);

        using var scope = factory.Services.CreateScope();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var loaded = await matches.ListByStageForUpdateAsync(stageId);
        loaded[0].CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 2)), _clock);
        await unitOfWork.SaveChangesAsync();

        using var generateResponse = await client.PostAsJsonAsync(
            GenerateNextRoundUri(stageId),
            new GenerateNextRoundRequest(preview!.PreviewFingerprint));
        generateResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await generateResponse.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem!.Extensions["code"]!.ToString().Should().Be(ApplicationErrorCodes.SwissRoundPreviewStale);

        (await CountMatchdaysAsync(factory, stageId)).Should().Be(1);
    }

    private async Task FinishRoundOneAsync(PlayUpWebApplicationFactory factory, StageId stageId)
    {
        using var scope = factory.Services.CreateScope();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var loaded = await matches.ListByStageForUpdateAsync(stageId);
        foreach (var match in loaded)
        {
            match.Start(_clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        }

        await unitOfWork.SaveChangesAsync();
    }

    private static Uri PreviewUri(StageId stageId) =>
        new($"/stages/{stageId.Value}/swiss/next-round-preview", UriKind.Relative);

    private static Uri GenerateNextRoundUri(StageId stageId) =>
        new($"/stages/{stageId.Value}/swiss/generate-next-round", UriKind.Relative);

    private async Task<StageId> SeedRunningSwissAsync(PlayUpWebApplicationFactory factory, int participantCount)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = CreateCompetition.Execute("Swiss Host", _clock);
        for (var i = 0; i < participantCount; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3));
        competition.AddStage(stage.Id, _clock);
        StageLifecycleTestSupport.EnsureReadyForMaterialize(competition, stage, [stage], _clock);
        stage.Start(_clock, []);
        competition.Prepare(_clock);
        competition.Start(_clock);

        competitions.Add(competition);
        stages.Add(stage);
        await unitOfWork.SaveChangesAsync();
        return stage.Id;
    }

    private static async Task<int> CountMatchdaysAsync(PlayUpWebApplicationFactory factory, StageId stageId)
    {
        using var scope = factory.Services.CreateScope();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var stage = await stages.GetByIdForUpdateAsync(stageId);
        return stage!.Matchdays.Count;
    }

    private static async Task<IReadOnlyList<Match>> ListMatchesAsync(
        PlayUpWebApplicationFactory factory,
        StageId stageId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
            .ListByStageForUpdateAsync(stageId);
    }
}
