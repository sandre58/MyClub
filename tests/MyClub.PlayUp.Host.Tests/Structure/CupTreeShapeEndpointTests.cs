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
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Tests.Support;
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

    [IntegrationFact]
    public async Task Put_cup_shape_with_progressions_returns_409_CupTreeHasProgressions_until_clearedAsync()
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
        var sourceId = (await configure.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Stages.Single().StageId;
        using var add = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/stages",
            new AddCompetitionStageRequest(StructureFormatKind.Cup, "Next", BracketSize: 8),
            HostJson.Options);
        add.StatusCode.Should().Be(HttpStatusCode.Created);

        Guid destinationId;
        Guid finalRoundId;
        using (var scope = factory.Services.CreateScope())
        {
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var source = await stages.GetByIdForUpdateAsync(new StageId(sourceId));
            finalRoundId = source!.Rounds.Single(round => round.CupTreeRoundNumber == 2).Id.Value;
            var competition = await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>()
                .GetByIdForUpdateAsync(new CompetitionId(competitionId));
            destinationId = competition!.StageIds.Single(id => id.Value != sourceId).Value;
        }

        using (var route = await client.PutAsJsonAsync(
                   $"/api/stages/{sourceId}/progression-rules",
                   new ReplaceStageProgressionRulesRequest(
                   await HostStageRulesHttpHelpers.ProgressionVersionAsync(factory, sourceId),
                   [
                       new ProgressionIntentRequest(
                           IntentId: null,
                           Order: 1,
                           RoundId: finalRoundId,
                           Outcome: ProgressionOutcome.Winner,
                           DestinationStageId: destinationId)
                   ]),
                   HostJson.Options))
        {
            route.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var refused = await client.PutAsJsonAsync(
                   $"/api/stages/{sourceId}/cup-shape",
                   new ReplaceCupShapeRequest(RoundCount: 3, ThirdPlace: false),
                   HostJson.Options))
        {
            refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
            var problem = await refused.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
            GetCode(problem!).Should().Be(StageErrorCodes.CupTreeHasProgressions);
        }

        using (var clear = await client.PutAsJsonAsync(
                   $"/api/stages/{sourceId}/progression-rules",
                   new ReplaceStageProgressionRulesRequest(await HostStageRulesHttpHelpers.ProgressionVersionAsync(factory, sourceId), Clear: true),
                   HostJson.Options))
        {
            clear.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var accepted = await client.PutAsJsonAsync(
            $"/api/stages/{sourceId}/cup-shape",
            new ReplaceCupShapeRequest(RoundCount: 3, ThirdPlace: false),
            HostJson.Options);
        accepted.StatusCode.Should().Be(HttpStatusCode.NoContent);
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
