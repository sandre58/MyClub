// -----------------------------------------------------------------------
// <copyright file="CompetitionStructureStageOrderEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Tests.Support;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-3")]
[Trait("Category", "Integration")]
public sealed class CompetitionStructureStageOrderEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Insert_positions_append_and_reorder_roundtripAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);

        var anchor = await AppendGroupsStageAsync(client, competitionId, "C");
        var first = await InsertGroupsStageAsync(client, competitionId, "A", anchor.StageId, StageInsertPosition.Before);
        var middle = await InsertGroupsStageAsync(client, competitionId, "B", anchor.StageId, StageInsertPosition.Before);
        var after = await InsertGroupsStageAsync(client, competitionId, "D", anchor.StageId, StageInsertPosition.After);
        var appended = await AppendGroupsStageAsync(client, competitionId, "E");

        first.Structure.Stages.Select(stage => stage.Name).Should().Equal("A", "C");
        middle.Structure.Stages.Select(stage => stage.Name).Should().Equal("A", "B", "C");
        after.Structure.Stages.Select(stage => stage.Name).Should().Equal("A", "B", "C", "D");
        appended.Structure.Stages.Select(stage => stage.Name).Should().Equal("A", "B", "C", "D", "E");

        var ids = appended.Structure.Stages.ToDictionary(stage => stage.Name, stage => stage.StageId);
        using var reorder = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/stages/order",
            new SetCompetitionStageOrderRequest([ids["E"], ids["A"], ids["B"], ids["C"], ids["D"]]),
            HostJson.Options);
        reorder.StatusCode.Should().Be(HttpStatusCode.OK);
        var reordered = await reorder.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        reordered!.Stages.Select(stage => stage.Name).Should().Equal("E", "A", "B", "C", "D");

        var reread = await GetStructureAsync(client, competitionId);
        reread.Stages.Select(stage => stage.StageId).Should().Equal(
            ids["E"],
            ids["A"],
            ids["B"],
            ids["C"],
            ids["D"]);
    }

    [IntegrationFact]
    public async Task Insert_unknown_anchor_persists_no_stageAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);
        await AppendChampionshipAsync(client, competitionId, "A");

        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/stages/insert",
            new InsertCompetitionStageRequest(
                StructureFormatKind.Championship,
                "Ghost",
                Guid.CreateVersion7(),
                StageInsertPosition.Before),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.StageNotInCompetition);

        var structure = await GetStructureAsync(client, competitionId);
        structure.Stages.Select(stage => stage.Name).Should().Equal("A");
    }

    [IntegrationFact]
    public async Task Insert_unknown_position_returns_invalid_intentAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);
        var anchor = await AppendChampionshipAsync(client, competitionId, "A");

        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/stages/insert",
            new
            {
                format = "Championship",
                name = "B",
                anchorStageId = anchor.StageId,
                position = "Beside"
            },
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.InvalidStructureIntent);

        var structure = await GetStructureAsync(client, competitionId);
        structure.Stages.Select(stage => stage.Name).Should().Equal("A");
    }

    [IntegrationFact]
    public async Task Insert_and_reorder_are_refused_while_runningAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);
        using (var alpha = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/entries",
            new AddEntryRequest("Alpha"),
            HostJson.Options))
        {
            alpha.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var bravo = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/entries",
            new AddEntryRequest("Bravo"),
            HostJson.Options))
        {
            bravo.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var only = await AppendChampionshipAsync(client, competitionId, "Only");
        using (var prepare = await client.PostAsync($"/api/competitions/{competitionId}/prepare", content: null))
        {
            prepare.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var start = await client.PostAsync($"/api/competitions/{competitionId}/start", content: null))
        {
            start.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var insert = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/stages/insert",
            new InsertCompetitionStageRequest(StructureFormatKind.Championship, "Late", only.StageId, StageInsertPosition.After),
            HostJson.Options);
        insert.StatusCode.Should().Be(HttpStatusCode.Conflict);
        GetCode((await insert.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options))!)
            .Should().Be(ApplicationErrorCodes.StructureNotMutable);

        using var reorder = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/stages/order",
            new SetCompetitionStageOrderRequest([only.StageId]),
            HostJson.Options);
        reorder.StatusCode.Should().Be(HttpStatusCode.Conflict);
        GetCode((await reorder.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options))!)
            .Should().Be(ApplicationErrorCodes.StructureNotMutable);

        var structure = await GetStructureAsync(client, competitionId);
        structure.Stages.Select(stage => stage.Name).Should().Equal("Only");
        structure.Status.Should().Be(CompetitionStatus.Running);
    }

    [IntegrationFact]
    public async Task Reorder_leaves_qualification_intents_unchangedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);

        using var groupsResponse = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/stages",
            new AddCompetitionStageRequest(StructureFormatKind.Groups, "Groups", GroupCount: 2, ParticipantsPerGroup: 2),
            HostJson.Options);
        groupsResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var groups = (await groupsResponse.Content.ReadFromJsonAsync<AddCompetitionStageResponse>(HostJson.Options))!;

        var final = await AppendChampionshipAsync(client, competitionId, "Final");
        var intentId = Guid.CreateVersion7();
        using var rules = await client.PutAsJsonAsync(
            $"/api/stages/{groups.StageId}/qualification-rules",
            new ReplaceStageQualificationRulesRequest(
            await HostStageRulesHttpHelpers.QualificationVersionAsync(factory, groups.StageId),
            [
                new QualificationIntentRequest(
                    intentId,
                    1,
                    QualificationIntentSourceKind.EachGroup,
                    1,
                    1,
                    final.StageId,
                    DestinationForm: true)
            ]),
            HostJson.Options);
        rules.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var before = await GetStructureAsync(client, competitionId);
        var beforeIntents = before.Stages.Single(stage => stage.StageId == groups.StageId).QualificationIntents;

        using var reorder = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/stages/order",
            new SetCompetitionStageOrderRequest([final.StageId, groups.StageId]),
            HostJson.Options);
        reorder.StatusCode.Should().Be(HttpStatusCode.OK);

        var after = await GetStructureAsync(client, competitionId);
        after.Stages.Select(stage => stage.StageId).Should().Equal(final.StageId, groups.StageId);
        after.Stages.Single(stage => stage.StageId == groups.StageId).QualificationIntents
            .Should().BeEquivalentTo(beforeIntents);
        after.Stages.Single(stage => stage.StageId == groups.StageId).QualificationIntents!
            .Should().ContainSingle()
            .Which.DestinationStageId.Should().Be(final.StageId);
    }

    private static async Task<Guid> CreateCompetitionAsync(HttpClient client)
    {
        using var createResponse = await client.PostAsJsonAsync(
            "/api/competitions",
            new CreateCompetitionRequest($"StageOrder {Guid.CreateVersion7():N}"),
            HostJson.Options);
        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options);
        return created!.Id;
    }

    private static async Task<AddCompetitionStageResponse> AppendChampionshipAsync(
        HttpClient client,
        Guid competitionId,
        string name)
    {
        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/stages",
            new AddCompetitionStageRequest(StructureFormatKind.Championship, name),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<AddCompetitionStageResponse>(HostJson.Options);
        return body!;
    }

    private static async Task<AddCompetitionStageResponse> AppendGroupsStageAsync(
        HttpClient client,
        Guid competitionId,
        string name)
    {
        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/stages",
            new AddCompetitionStageRequest(StructureFormatKind.Groups, name, GroupCount: 2, ParticipantsPerGroup: 2),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<AddCompetitionStageResponse>(HostJson.Options);
        return body!;
    }

    private static async Task<InsertCompetitionStageResponse> InsertGroupsStageAsync(
        HttpClient client,
        Guid competitionId,
        string name,
        Guid anchorStageId,
        StageInsertPosition position)
    {
        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/stages/insert",
            new InsertCompetitionStageRequest(
                StructureFormatKind.Groups,
                name,
                anchorStageId,
                position,
                GroupCount: 2,
                ParticipantsPerGroup: 2),
            HostJson.Options);
        var payload = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.Created, because: payload);
        return JsonSerializer.Deserialize<InsertCompetitionStageResponse>(payload, HostJson.Options)!;
    }

    private static async Task<StructureViewDto> GetStructureAsync(HttpClient client, Guid competitionId)
    {
        using var response = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        return body!;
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
