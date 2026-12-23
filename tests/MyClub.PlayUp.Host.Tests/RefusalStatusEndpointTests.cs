// -----------------------------------------------------------------------
// <copyright file="RefusalStatusEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class RefusalStatusEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Put_regulation_returns_400_for_team_limits_outside_the_static_limitsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "Limits");

        foreach (var (minimum, maximum) in new[] { (0, 16), (8, 4), (2, 257) })
        {
            using var response = await client.PutAsJsonAsync(
                $"/competitions/{competitionId}/regulation",
                new ReplaceRegulationRequest(minimum, maximum, 45, 2, 15, 3, 1, 0));

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(ApplicationErrorCodes.EntryRulesOutOfRange);
        }
    }

    [IntegrationFact]
    public async Task Put_swiss_settings_returns_400_for_a_team_count_outside_the_static_limitsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await CreateStageAsync(
            client,
            new ConfigureStructureRequest("Swiss", SwissRoundCount: 3, SwissTeamCount: 8));

        foreach (var teamCount in new[] { 1, 257 })
        {
            using var response = await client.PutAsJsonAsync(
                $"/stages/{stageId}/swiss-settings",
                new ReplaceStageSwissSettingsRequest(3, teamCount));

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(ApplicationErrorCodes.InvalidStructureIntent);
        }
    }

    [IntegrationFact]
    public async Task Put_cup_shape_returns_409_on_a_stage_that_is_not_a_cup_treeAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await CreateStageAsync(client, new ConfigureStructureRequest("Cup", BracketSize: 8));

        using var response = await client.PutAsJsonAsync(
            $"/stages/{stageId}/cup-shape",
            new ReplaceCupShapeRequest(2, false));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(ApplicationErrorCodes.CupShapeNotApplicable);
    }

    [IntegrationFact]
    public async Task Apply_progression_returns_409_on_a_swiss_matchday_fixtureAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "Progression");
        StructureViewDto? view = null;
        for (var index = 0; index < 4; index++)
        {
            using var added = await client.PostAsJsonAsync(
                $"/competitions/{competitionId}/entries",
                new AddEntryRequest($"Team {index}"));
            added.EnsureSuccessStatusCode();
            view = await added.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        }

        var entries = view!.Participants.Entries.Select(entry => entry.EntryId).ToArray();
        using var configured = await client.PostAsJsonAsync(
            $"/competitions/{competitionId}/structure",
            new ConfigureStructureRequest("Swiss", SwissRoundCount: 3, SwissTeamCount: 4));
        configured.EnsureSuccessStatusCode();
        var stageId = (await configured.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Format.PrimaryStageId!.Value;
        (await client.PutAsJsonAsync($"/stages/{stageId}/manual-entries", new EntryIdsRequest(entries)))
            .EnsureSuccessStatusCode();
        for (var index = 0; index < entries.Length; index++)
        {
            (await client.PutAsJsonAsync(
                $"/stages/{stageId}/slots/S{index + 1}/assignment",
                new AssignEntryToSlotRequest(entries[index], null))).EnsureSuccessStatusCode();
        }

        (await HostStageHttpHelpers.PostPrepareAsync(client, stageId)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync(
            $"/stages/{stageId}/matches/materialize-from-slots",
            new MaterializeCupFromOccupiedSlotsRequest(null, true))).EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(new StageId(stageId));
        var fixtureId = stage!.Matchdays.Single().Fixtures[0].Id.Value;

        using var response = await client.PostAsync(
            $"/stages/{stageId}/fixtures/{fixtureId}/apply-progression",
            null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(ApplicationErrorCodes.ProgressionRequiresRound);
    }

    private static async Task<Guid> CreateCompetitionAsync(HttpClient client, string prefix)
    {
        using var response = await client.PostAsJsonAsync(
            "/competitions",
            new CreateCompetitionRequest($"{prefix} {Guid.CreateVersion7():N}"));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options))!.Id;
    }

    private static async Task<Guid> CreateStageAsync(HttpClient client, ConfigureStructureRequest request)
    {
        var competitionId = await CreateCompetitionAsync(client, request.Format);
        using var response = await client.PostAsJsonAsync($"/competitions/{competitionId}/structure", request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Format.PrimaryStageId!.Value;
    }
}
