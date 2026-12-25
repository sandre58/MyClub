// -----------------------------------------------------------------------
// <copyright file="CupTreeShapeEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-4")]
[Trait("Category", "Integration")]
public sealed class CupTreeShapeEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task ConfigureStructure_cup_tree_persists_shape_identityAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var competitionId = await CreateCompetitionAsync(client);

        using var configure = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(
                Format: StructureFormatKind.Cup,
                FirstRoundConfrontations: 8,
                RoundCount: 4,
                ThirdPlace: true),
            HostJson.Options);
        configure.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await configure.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options);
        body!.Structure.Format.Kind.Should().Be(StructureFormatKind.Cup);
        var stageId = body.Structure.Stages.Should().ContainSingle().Subject.StageId;

        using var scope = factory.Services.CreateScope();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var reloaded = await stages.GetByIdForUpdateAsync(new StageId(stageId));
        reloaded!.HasCupShape.Should().BeTrue();
        reloaded.CupShape!.FirstRoundConfrontations.Should().Be(8);
        reloaded.CupShape.RoundCount.Should().Be(4);
        reloaded.CupShape.ThirdPlaceEnabled.Should().BeTrue();
        reloaded.Rounds.Should().HaveCount(5);
        reloaded.BracketPairs.Should().NotBeEmpty();
    }

    [IntegrationFact]
    public async Task Put_cup_shape_replaces_round_count_and_third_placeAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);

        using var configure = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(
                Format: StructureFormatKind.Cup,
                FirstRoundConfrontations: 8,
                RoundCount: 3,
                ThirdPlace: false),
            HostJson.Options);
        configure.StatusCode.Should().Be(HttpStatusCode.OK);
        var stageId = (await configure.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Stages.Single().StageId;

        using var response = await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/cup-shape",
            new ReplaceCupShapeRequest(RoundCount: 4, ThirdPlace: true),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var scope = factory.Services.CreateScope();
        var reloaded = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(new StageId(stageId));
        reloaded!.CupShape!.RoundCount.Should().Be(4);
        reloaded.CupShape.ThirdPlaceEnabled.Should().BeTrue();
        reloaded.Rounds.Should().HaveCount(5);
    }

    [IntegrationFact]
    public async Task Rebuild_cup_tree_with_bracket_size_only_returns_409_CupTreeRebuildRequiresShapeAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);

        using var first = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(
                Format: StructureFormatKind.Cup,
                FirstRoundConfrontations: 4,
                RoundCount: 2,
                ThirdPlace: false),
            HostJson.Options);
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        using var rebuild = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(Format: StructureFormatKind.Cup, BracketSize: 8),
            HostJson.Options);
        rebuild.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await rebuild.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.CupTreeRebuildRequiresShape);
    }

    [IntegrationFact]
    public async Task Post_round_on_cup_tree_returns_409_CupTreeManualRoundForbiddenAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);

        using var configure = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(
                Format: StructureFormatKind.Cup,
                FirstRoundConfrontations: 4,
                RoundCount: 2,
                ThirdPlace: false),
            HostJson.Options);
        configure.StatusCode.Should().Be(HttpStatusCode.OK);
        var stageId = (await configure.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Stages.Single().StageId;

        using var response = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/rounds",
            new AddStageRoundRequest("Extra"),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.CupTreeManualRoundForbidden);
    }

    [IntegrationFact]
    public async Task Materialize_with_a_repeated_pair_key_returns_400_MaterializationPairKeyInvalidAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);

        using var configure = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(
                Format: StructureFormatKind.Cup,
                FirstRoundConfrontations: 4,
                RoundCount: 2,
                ThirdPlace: false),
            HostJson.Options);
        configure.StatusCode.Should().Be(HttpStatusCode.OK);
        var stageId = (await configure.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Stages.Single().StageId;

        using (var prepare = await HostStageHttpHelpers.PostPrepareAsync(client, stageId))
        {
            prepare.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var response = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/matches/materialize-from-slots",
            new MaterializeCupFromOccupiedSlotsRequest(["P1", "P1"]),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.MaterializationPairKeyInvalid);
    }

    private static async Task<Guid> CreateCompetitionAsync(HttpClient client)
    {
        using var create = await client.PostAsJsonAsync(
            "/api/competitions",
            new CreateCompetitionRequest($"Cup tree {Guid.CreateVersion7():N}"),
            HostJson.Options);
        create.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await create.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options);
        return created!.Id;
    }

    private static string? GetCode(ProblemDetails problem) =>
        problem.Extensions.TryGetValue("code", out var raw) ? raw?.ToString() : null;
}
