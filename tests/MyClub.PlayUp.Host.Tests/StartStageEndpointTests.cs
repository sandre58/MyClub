// -----------------------------------------------------------------------
// <copyright file="StartStageEndpointTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class StartStageEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 15, 12, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Start_returns_204_and_persists_RunningAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedReadyChampionshipAsync(factory);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(StartUri(stageId), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var scope = factory.Services.CreateScope();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var loaded = await stages.GetByIdForUpdateAsync(stageId);
        loaded.Should().NotBeNull();
        loaded.Status.Should().Be(StageStatus.Running);
    }

    [IntegrationFact]
    public async Task Start_when_missing_returns_404_ProblemDetailsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var missingId = StageId.New();

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(StartUri(missingId), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(ApplicationErrorCodes.StageNotFound);
    }

    [IntegrationFact]
    public async Task Start_when_unmaterialized_returns_400_StartBlockedUnmaterializedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedReadyUnmaterializedChampionshipAsync(factory);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(StartUri(stageId), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.StartBlockedUnmaterialized);
    }

    [IntegrationFact]
    public async Task Start_when_cup_materialized_entry_match_incomplete_returns_400_StartBlockedIncompleteEntryRoundAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedReadyCupWithPartialMaterializedEntryMatchAsync(factory);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(StartUri(stageId), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.StartBlockedIncompleteEntryRound);
    }

    [IntegrationFact]
    public async Task Start_when_cup_entry_round_incomplete_returns_400_StartBlockedIncompleteEntryRoundAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedReadyCupWithEmptyEntrySlotsAsync(factory);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(StartUri(stageId), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.StartBlockedIncompleteEntryRound);
    }

    [IntegrationFact]
    public async Task Start_when_Draft_returns_409_ProblemDetailsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedDraftChampionshipAsync(factory);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(StartUri(stageId), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(StageErrorCodes.InvalidTransition);
    }

    private static Uri StartUri(StageId stageId) => new($"/stages/{stageId.Value}/start", UriKind.Relative);

    private static string? GetCode(ProblemDetails problem) =>
        !problem.Extensions.TryGetValue("code", out var raw) || raw is null
            ? null
            : raw switch
            {
                string text => text,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
                _ => raw.ToString()
            };

    private async Task<StageId> SeedDraftChampionshipAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Championnat Start Draft", _clock)
            .WithStructure(StructureIntent.Championship(stageName: "League"));
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return situation.RequirePrimaryStage().Id;
    }

    private async Task<StageId> SeedReadyChampionshipAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Championnat Start Ready", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Championship(stageName: "League"))
            .PreparePrimaryStage();
        var stage = situation.RequirePrimaryStage();
        var materialized = MaterializeMatches.Execute(situation.Competition, stage, new StageDraws(stage.Id), [], _clock, situation.Stages);
        foreach (var match in materialized.CreatedMatches)
        {
            situation.TrackMatch(match);
        }

        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return stage.Id;
    }

    private async Task<StageId> SeedReadyCupWithPartialMaterializedEntryMatchAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Coupe Start Partial Match", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ReplaceAffectationAuthoring(entries, _clock);
        for (var i = 0; i < entries.Length; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i], _clock, ResolutionProvenance.NonVerifiee());
        }

        var pair = stage.BracketPairs[0];
        var addFixture = stage.AddFixture(stage.Rounds[0].Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
        var away = stage.FindSlot(pair.SlotBKey)!.EntryId!.Value;
        var match = Domain.Matches.Match.Create(
            situation.Competition.Id,
            stage.Id,
            null,
            away,
            _clock);
        stage.AttachMatch(addFixture.Id, match.Id, legIndex: 1, _clock);
        situation.TrackMatch(match);
        situation.PreparePrimaryStage();

        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return stage.Id;
    }

    private async Task<StageId> SeedReadyCupWithEmptyEntrySlotsAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Coupe Start Incomplete", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4))
            .PreparePrimaryStage();
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return situation.RequirePrimaryStage().Id;
    }

    private async Task<StageId> SeedReadyUnmaterializedChampionshipAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Championnat Start Blocked", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Championship(stageName: "League"))
            .PreparePrimaryStage();
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return situation.RequirePrimaryStage().Id;
    }
}
