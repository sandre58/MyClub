// -----------------------------------------------------------------------
// <copyright file="CupMultiRoundPlaceableDrawHostEndpointTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class CupMultiRoundPlaceableDrawHostEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 5, 11, 30, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Cup_tree_draw_publish_and_apply_via_http_counts_eight_placeable_slotsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (stageId, competitionId) = await SeedCupTreeWithDrawRulesAsync(factory, teamCount: 8);

        using var client = factory.CreateClient();
        using var createDraw = await client.PostAsJsonAsync(
            $"/stages/{stageId.Value}/draws",
            new CreateDrawRequest("Slot"));
        createDraw.StatusCode.Should().Be(HttpStatusCode.Created);
        var summary = await createDraw.Content.ReadFromJsonAsync<DrawSummaryDto>(HostJson.Options);
        var drawId = summary!.DrawId;

        using var inputs = await client.PostAsJsonAsync(
            $"/stages/{stageId.Value}/draws/{drawId}/inputs",
            new ConfigureDrawInputsRequest());
        inputs.EnsureSuccessStatusCode();

        using var generate = await client.PostAsync(
            $"/stages/{stageId.Value}/draws/{drawId}/generate",
            content: null);
        generate.StatusCode.Should().Be(HttpStatusCode.OK);

        using var publish = await client.PostAsync(
            $"/stages/{stageId.Value}/draws/{drawId}/publish",
            content: null);
        publish.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var apply = await client.PostAsync(
            $"/stages/{stageId.Value}/draws/{drawId}/apply",
            content: null);
        apply.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var schematicResponse = await client.GetAsync($"/stages/{stageId.Value}/schematic");
        schematicResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var schematic = await schematicResponse.Content.ReadFromJsonAsync<StageSchematicDto>(HostJson.Options);
        schematic!.Cases.Should().Contain(place =>
            place.FormPosition.SlotKey == "T2-S1" && place.Placeable == false);

        using var overviewResponse = await client.GetAsync($"/stages/{stageId.Value}");
        overviewResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var overview = await overviewResponse.Content.ReadFromJsonAsync<StageOverviewDto>(HostJson.Options);
        overview!.Slots.Should().Contain(slot =>
            slot.SlotKey == "T2-S1" && slot.Placeable == false);
        overview.SlotDrawDisplayMetrics!.PlaceCount.Should().Be(8);

        using var structureResponse = await client.GetAsync($"/competitions/{competitionId}/structure");
        structureResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var structure = await structureResponse.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        structure!.Stages.Should().ContainSingle(stage => stage.StageId == stageId.Value)
            .Which.SlotCount.Should().Be(8);
    }

    [IntegrationFact]
    public async Task Put_qualification_rules_to_round_two_slot_returns_409_CupBeyondEntryRoundSlotAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (cupStageId, groupsStageId, _) = await SeedGroupsToCupTreeAsync(factory);

        using var client = factory.CreateClient();
        using var response = await client.PutAsJsonAsync(
            $"/stages/{groupsStageId.Value}/qualification-rules",
            new ReplaceStageQualificationRulesRequest(
            [
                new QualificationIntentRequest(
                    Guid.NewGuid(),
                    1,
                    QualificationIntentSourceKind.Overall,
                    1,
                    1,
                    cupStageId.Value,
                    DestinationSlotKeys: ["T2-S1"])
            ]),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    [IntegrationFact]
    public async Task Put_qualification_rules_to_third_place_slot_returns_409_CupBeyondEntryRoundSlotAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (cupStageId, groupsStageId, _) = await SeedGroupsToCupTreeAsync(factory, thirdPlace: true);

        using var client = factory.CreateClient();
        using var response = await client.PutAsJsonAsync(
            $"/stages/{groupsStageId.Value}/qualification-rules",
            new ReplaceStageQualificationRulesRequest(
            [
                new QualificationIntentRequest(
                    Guid.NewGuid(),
                    1,
                    QualificationIntentSourceKind.Overall,
                    1,
                    1,
                    cupStageId.Value,
                    DestinationSlotKeys: ["PF-S1"])
            ]),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    private async Task<(StageId StageId, Guid CompetitionId)> SeedCupTreeWithDrawRulesAsync(
        PlayUpWebApplicationFactory factory,
        int teamCount)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Cup placeable draw", _clock)
            .WithTeams(teamCount)
            .WithStructure(StructureIntent.CupTree(4, 3, thirdPlaceEnabled: false));
        var stage = situation.RequirePrimaryStage();
        stage.ReplaceAffectationAuthoring(
            situation.Competition.Entries.Select(entry => entry.Id).ToArray(),
            _clock);
        ReplaceStageDrawRules.Execute(
            stage,
            situation.Competition,
            new DrawRules(DrawMode.Random),
            _clock);
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return (stage.Id, situation.Competition.Id.Value);
    }

    private async Task<(StageId CupStageId, StageId GroupsStageId, Guid CompetitionId)> SeedGroupsToCupTreeAsync(
        PlayUpWebApplicationFactory factory,
        bool thirdPlace = false)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Cup feed guard", _clock).WithTeams(8);
        situation.WithStructure(StructureIntent.CupTree(4, 3, thirdPlaceEnabled: thirdPlace));
        var cup = situation.RequirePrimaryStage();
        cup.ReplaceAffectationAuthoring(
            situation.Competition.Entries.Select(entry => entry.Id).ToArray(),
            _clock);
        var groups = AddCompetitionStage.Execute(
            situation.Competition,
            StructureIntent.Groups(2, 4),
            _clock);
        groups.ReplaceAffectationAuthoring(
            situation.Competition.Entries.Select(entry => entry.Id).ToArray(),
            _clock);

        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        competitions.Add(situation.Competition);
        stages.Add(cup);
        stages.Add(groups);
        await unitOfWork.SaveChangesAsync();
        return (cup.Id, groups.Id, situation.Competition.Id.Value);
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
}
