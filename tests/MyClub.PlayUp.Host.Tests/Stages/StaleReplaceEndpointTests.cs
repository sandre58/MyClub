// -----------------------------------------------------------------------
// <copyright file="StaleReplaceEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Tests.Support;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-2")]
[Trait("Category", "Integration")]
public sealed class StaleReplaceEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Regulation_based_on_an_outdated_version_is_refused_and_writes_nothingAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);
        var read = await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId);

        using var first = await PutRegulationAsync(client, competitionId, 40, read);
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        using var outdated = await PutRegulationAsync(client, competitionId, 30, read);

        outdated.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(outdated)).Should().Be(ApplicationErrorCodes.ContentStale);
        var stored = await ReadStructureAsync(client, competitionId);
        stored.Regulation.DurationPerPeriod.Should().Be(40);
        stored.Regulation.Version.Should().NotBe(read);
        using var reloaded = await PutRegulationAsync(client, competitionId, 30, stored.Regulation.Version);
        reloaded.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [IntegrationFact]
    public async Task Regulation_already_stored_is_accepted_from_an_outdated_versionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);
        var read = await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId);

        using var first = await PutRegulationAsync(client, competitionId, 40, read);
        using var repeated = await PutRegulationAsync(client, competitionId, 40, read);

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        repeated.StatusCode.Should().Be(HttpStatusCode.OK);
        var view = await repeated.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        view!.Regulation.Version.Should().Be(
            await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId));
    }

    [IntegrationFact]
    public async Task Manual_entries_based_on_an_outdated_list_are_refused_and_write_nothingAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);
        var entries = await AddEntriesAsync(client, competitionId, 3);
        var stageId = await CreateStageAsync(client, competitionId);

        using var first = await PutManualEntriesAsync(client, stageId, [entries[0], entries[1]], []);
        first.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var outdated = await PutManualEntriesAsync(client, stageId, [entries[2]], []);

        outdated.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(outdated)).Should().Be(ApplicationErrorCodes.ContentStale);
        (await ReadManualEntriesAsync(client, competitionId, stageId)).Should().Equal(entries[0], entries[1]);
    }

    [IntegrationFact]
    public async Task Manual_entries_already_stored_are_accepted_from_an_outdated_list_without_reorderingAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);
        var entries = await AddEntriesAsync(client, competitionId, 2);
        var stageId = await CreateStageAsync(client, competitionId);

        using var first = await PutManualEntriesAsync(client, stageId, [entries[0], entries[1]], []);
        using var repeated = await PutManualEntriesAsync(client, stageId, [entries[1], entries[0]], []);

        repeated.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ReadManualEntriesAsync(client, competitionId, stageId)).Should().Equal(entries[0], entries[1]);
    }

    [IntegrationFact]
    public async Task Manual_entries_read_before_a_team_was_deleted_are_refusedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);
        var entries = await AddEntriesAsync(client, competitionId, 3);
        var stageId = await CreateStageAsync(client, competitionId);
        using var first = await PutManualEntriesAsync(client, stageId, [entries[0], entries[1]], []);
        using var deleted = await client.PostAsync($"/api/competitions/{competitionId}/entries/{entries[0]}/delete", null);
        deleted.EnsureSuccessStatusCode();

        using var outdated = await PutManualEntriesAsync(client, stageId, [.. entries], [entries[0], entries[1]]);

        outdated.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(outdated)).Should().Be(ApplicationErrorCodes.ContentStale);
        (await ReadManualEntriesAsync(client, competitionId, stageId)).Should().Equal(entries[1]);
    }

    private static Task<HttpResponseMessage> PutRegulationAsync(
        HttpClient client,
        Guid competitionId,
        int durationPerPeriod,
        string expectedVersion) =>
        client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/regulation",
            new ReplaceRegulationRequest(2, 16, durationPerPeriod, 2, 15, 3, 1, 0, expectedVersion),
            HostJson.Options);

    private static Task<HttpResponseMessage> PutManualEntriesAsync(
        HttpClient client,
        Guid stageId,
        IReadOnlyList<Guid> entryIds,
        IReadOnlyList<Guid> expectedEntryIds) =>
        client.PutAsJsonAsync(
            $"/api/stages/{stageId}/manual-entries",
            new ReplaceStageManualEntriesRequest(entryIds, expectedEntryIds),
            HostJson.Options);

    private static async Task<StructureViewDto> ReadStructureAsync(HttpClient client, Guid competitionId) =>
        (await client.GetFromJsonAsync<StructureViewDto>(
            $"/api/competitions/{competitionId}/structure",
            HostJson.Options))!;

    private static async Task<IReadOnlyList<Guid>> ReadManualEntriesAsync(HttpClient client, Guid competitionId, Guid stageId) =>
        (await ReadStructureAsync(client, competitionId)).Stages.Single(stage => stage.StageId == stageId).ManualEntryIds!;

    private static async Task<Guid> CreateCompetitionAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/competitions",
            new CreateCompetitionRequest($"Stale {Guid.CreateVersion7():N}"),
            HostJson.Options);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CompetitionDetailDto>(HostJson.Options))!.Id;
    }

    private static async Task<Guid[]> AddEntriesAsync(HttpClient client, Guid competitionId, int count)
    {
        var ids = new List<Guid>(count);
        for (var index = 0; index < count; index++)
        {
            using var response = await client.PostAsJsonAsync(
                $"/api/competitions/{competitionId}/entries",
                new AddEntryRequest($"Team {index}"),
                HostJson.Options);
            response.EnsureSuccessStatusCode();
            var view = (await response.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options))!;
            ids.Add(view.Participants.Entries.Single(entry => entry.DisplayName == $"Team {index}").EntryId);
        }

        return [.. ids];
    }

    private static async Task<Guid> CreateStageAsync(HttpClient client, Guid competitionId)
    {
        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Championship),
            HostJson.Options);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Format.PrimaryStageId!.Value;
    }
}
