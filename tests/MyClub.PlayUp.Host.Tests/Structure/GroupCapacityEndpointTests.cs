// -----------------------------------------------------------------------
// <copyright file="GroupCapacityEndpointTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-3")]
[Trait("Category", "Integration")]
public sealed class GroupCapacityEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Configure_groups_accepts_uniform_participants_per_groupAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "Uniform");

        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Groups, GroupCount: 2, ParticipantsPerGroup: 4),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options);
        var hub = body!.Structure.Stages.Single();
        hub.GroupCapacities.Should().Equal(4, 4);
        hub.HasHeterogeneousGroupCapacities.Should().BeFalse();
        hub.CompositionCapacity.Should().Be(8);
    }

    [IntegrationFact]
    public async Task Configure_groups_accepts_heterogeneous_group_capacitiesAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "Het");

        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Groups, GroupCapacities: [4, 4, 3]),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options);
        var hub = body!.Structure.Stages.Single();
        hub.GroupCapacities.Should().Equal(4, 4, 3);
        hub.HasHeterogeneousGroupCapacities.Should().BeTrue();
        hub.CompositionCapacity.Should().Be(11);

        var overview = await client.GetFromJsonAsync<StageOverviewDto>(
            $"/api/stages/{hub.StageId}",
            HostJson.Options);
        overview!.Groups.Select(group => group.Name).Should().Equal("A", "B", "C");
        overview.Groups.Select(group => group.Capacity).Should().Equal(4, 4, 3);
    }

    [IntegrationFact]
    public async Task Add_group_accepts_an_explicit_capacityAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "Add");
        using var configure = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Groups, GroupCapacities: [4, 3]),
            HostJson.Options);
        var hub = (await configure.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Stages.Single();

        using var added = await client.PostAsJsonAsync(
            $"/api/stages/{hub.StageId}/groups",
            new AddStageGroupRequest("C", 5),
            HostJson.Options);
        added.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await added.Content.ReadFromJsonAsync<AddStageGroupResponse>(HostJson.Options);
        created!.Capacity.Should().Be(5);

        var overview = await client.GetFromJsonAsync<StageOverviewDto>($"/api/stages/{hub.StageId}", HostJson.Options);
        overview!.Groups.Select(group => group.Name).Should().Equal("A", "B", "C");
        overview.Groups.Select(group => group.Capacity).Should().Equal(4, 3, 5);
    }

    [IntegrationFact]
    public async Task Set_group_capacity_updates_one_group_and_rejects_below_twoAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "Edit");
        using var configure = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Groups, GroupCount: 2, ParticipantsPerGroup: 4),
            HostJson.Options);
        var hub = (await configure.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Stages.Single();
        var overview = await client.GetFromJsonAsync<StageOverviewDto>($"/api/stages/{hub.StageId}", HostJson.Options);
        var groupId = overview!.Groups[1].Id;

        using var updated = await client.PutAsJsonAsync(
            $"/api/stages/{hub.StageId}/groups/{groupId}/capacity",
            new SetGroupCapacityRequest(3),
            HostJson.Options);
        updated.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var after = await client.GetFromJsonAsync<StageOverviewDto>($"/api/stages/{hub.StageId}", HostJson.Options);
        after!.Groups.Select(group => group.Capacity).Should().Equal(4, 3);

        using var refused = await client.PutAsJsonAsync(
            $"/api/stages/{hub.StageId}/groups/{groupId}/capacity",
            new SetGroupCapacityRequest(1),
            HostJson.Options);
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await refused.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.GroupCapacityOutOfRange);
    }

    [IntegrationFact]
    public async Task Set_group_capacity_is_refused_in_a_running_competitionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "Live");
        foreach (var name in new[] { "T0", "T1" })
        {
            using var entry = await client.PostAsJsonAsync(
                $"/api/competitions/{competitionId}/entries",
                new AddEntryRequest(name),
                HostJson.Options);
            entry.EnsureSuccessStatusCode();
        }

        using var configure = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Groups, GroupCount: 2, ParticipantsPerGroup: 4),
            HostJson.Options);
        var hub = (await configure.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Stages.Single();
        var overview = await client.GetFromJsonAsync<StageOverviewDto>($"/api/stages/{hub.StageId}", HostJson.Options);
        using var prepared = await client.PostAsync($"/api/competitions/{competitionId}/prepare", null);
        prepared.EnsureSuccessStatusCode();
        using var started = await client.PostAsync($"/api/competitions/{competitionId}/start", null);
        started.EnsureSuccessStatusCode();

        using var refused = await client.PutAsJsonAsync(
            $"/api/stages/{hub.StageId}/groups/{overview!.Groups[0].Id}/capacity",
            new SetGroupCapacityRequest(5),
            HostJson.Options);

        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await refused.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    private static async Task<Guid> CreateCompetitionAsync(HttpClient client, string prefix)
    {
        using var createResponse = await client.PostAsJsonAsync(
            "/api/competitions",
            new CreateCompetitionRequest($"{prefix} {Guid.CreateVersion7():N}"),
            HostJson.Options);
        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options);
        return created!.Id;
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
