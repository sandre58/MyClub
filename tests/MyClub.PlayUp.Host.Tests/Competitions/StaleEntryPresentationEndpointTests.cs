// -----------------------------------------------------------------------
// <copyright file="StaleEntryPresentationEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Tests.Support;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-2")]
[Trait("Category", "Integration")]
public sealed class StaleEntryPresentationEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Presentation_based_on_an_outdated_version_is_refused_and_writes_nothingAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (competitionId, entry) = await CreateEntryAsync(client);
        var read = entry.PresentationVersion!;

        using var first = await PostPresentationAsync(client, competitionId, entry.EntryId, "#111111", read);
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        using var outdated = await PostPresentationAsync(client, competitionId, entry.EntryId, "#222222", read);

        outdated.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(outdated)).Should().Be(ApplicationErrorCodes.ContentStale);
        var stored = await ReadEntryAsync(client, competitionId);
        stored.PrimaryColor.Should().Be("#111111");
        stored.PresentationVersion.Should().NotBe(read);
    }

    [IntegrationFact]
    public async Task Presentation_already_stored_is_accepted_from_an_outdated_versionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (competitionId, entry) = await CreateEntryAsync(client);
        var read = entry.PresentationVersion!;

        using var first = await PostPresentationAsync(client, competitionId, entry.EntryId, "#111111", read);
        using var repeated = await PostPresentationAsync(client, competitionId, entry.EntryId, "#111111", read);

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        repeated.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [IntegrationFact]
    public async Task Rename_does_not_outdate_the_presentation_versionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (competitionId, entry) = await CreateEntryAsync(client);

        using var renamed = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/entries/{entry.EntryId}/rename",
            new RenameEntryRequest("Lyon"),
            HostJson.Options);
        renamed.EnsureSuccessStatusCode();
        using var saved = await PostPresentationAsync(
            client, competitionId, entry.EntryId, "#111111", entry.PresentationVersion!);

        saved.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static Task<HttpResponseMessage> PostPresentationAsync(
        HttpClient client,
        Guid competitionId,
        Guid entryId,
        string primaryColor,
        string expectedVersion) =>
        client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/entries/{entryId}/presentation",
            new UpdateEntryPresentationRequest("PSG", null, primaryColor, null, expectedVersion),
            HostJson.Options);

    private static async Task<(Guid CompetitionId, StructureEntryDto Entry)> CreateEntryAsync(HttpClient client)
    {
        using var create = await client.PostAsJsonAsync(
            "/api/competitions",
            new CreateCompetitionRequest($"Stale entry {Guid.CreateVersion7():N}"),
            HostJson.Options);
        create.EnsureSuccessStatusCode();
        var competitionId = (await create.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options))!.Id;
        using var add = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/entries",
            new AddEntryRequest("Paris", ShortName: "PSG"),
            HostJson.Options);
        add.EnsureSuccessStatusCode();
        return (competitionId, await ReadEntryAsync(client, competitionId));
    }

    private static async Task<StructureEntryDto> ReadEntryAsync(HttpClient client, Guid competitionId) =>
        (await client.GetFromJsonAsync<StructureViewDto>(
            $"/api/competitions/{competitionId}/structure",
            HostJson.Options))!.Participants.Entries.Single();
}
