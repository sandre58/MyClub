// -----------------------------------------------------------------------
// <copyright file="CupTreeLot4ReadEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text.Json;
using FluentAssertions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class CupTreeLot4ReadEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Get_structure_exposes_cup_shape_and_entry_places_on_tree_phaseAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateTreeCompetitionAsync(client);

        using var response = await client.GetAsync($"/competitions/{competitionId}/structure");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var stage = document.RootElement.GetProperty("stages")[0];

        stage.GetProperty("compositionCapacity").GetInt32().Should().Be(16);
        var cupShape = stage.GetProperty("cupShape");
        cupShape.GetProperty("firstRoundConfrontations").GetInt32().Should().Be(8);
        cupShape.GetProperty("roundCount").GetInt32().Should().Be(4);
        cupShape.GetProperty("thirdPlace").GetBoolean().Should().BeTrue();
        stage.TryGetProperty("cupTreeRounds", out var rounds).Should().BeTrue();
        rounds.GetArrayLength().Should().Be(5);
    }

    [IntegrationFact]
    public async Task Get_schematic_exposes_feed_wires_on_tree_phaseAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateTreeCompetitionAsync(client);

        using var structure = await client.GetAsync($"/competitions/{competitionId}/structure");
        var structureBody = await structure.Content.ReadFromJsonAsync<StructureWireDto>(HostJson.Options);
        var stageId = structureBody!.Stages[0].StageId;

        using var schematicResponse = await client.GetAsync($"/stages/{stageId}/schematic");
        schematicResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await schematicResponse.Content.ReadAsStringAsync());
        document.RootElement.TryGetProperty("feedWires", out var wires).Should().BeTrue();
        wires.GetArrayLength().Should().BeGreaterThan(0);
    }

    private static async Task<Guid> CreateTreeCompetitionAsync(HttpClient client)
    {
        using var create = await client.PostAsJsonAsync(
            "/competitions",
            new CreateCompetitionRequest("Lot4-Reads"));
        create.StatusCode.Should().Be(HttpStatusCode.Created);
        var competitionId = (await create.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options))!.Id;

        using var configure = await client.PostAsJsonAsync(
            $"/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(
                Format: "Cup",
                FirstRoundConfrontations: 8,
                RoundCount: 4,
                ThirdPlace: true));
        configure.StatusCode.Should().Be(HttpStatusCode.OK);
        return competitionId;
    }

    private sealed record StructureWireDto(StructureStageWireDto[] Stages);

    private sealed record StructureStageWireDto(Guid StageId);
}
