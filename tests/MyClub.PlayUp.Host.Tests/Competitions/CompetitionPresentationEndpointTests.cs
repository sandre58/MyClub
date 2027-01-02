// -----------------------------------------------------------------------
// <copyright file="CompetitionPresentationEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Headers;
using FluentAssertions;
using MyClub.Media.Application;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-4")]
[Trait("Category", "Integration")]
public sealed class CompetitionPresentationEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Presentation_and_schedule_round_trip_on_structure_viewAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        WorkspaceSummaryDto summary;
        using (var create = await client.PostAsJsonAsync(
                   "/api/competitions",
                   new CreateCompetitionRequest($"Meta {Guid.CreateVersion7():N}"),
                   HostJson.Options))
        {
            create.StatusCode.Should().Be(HttpStatusCode.Created);
            summary = (await create.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options))!;
        }

        var id = summary.Id;

        var competitionLogoId = await UploadPngAsync(factory, "competition.png");
        var entryLogoId = await UploadPngAsync(factory, "psg.png");

        using var presentation = await client.PostAsJsonAsync(
            $"/api/competitions/{id}/presentation",
            new UpdateCompetitionPresentationRequest("META", competitionLogoId),
            HostJson.Options);
        presentation.StatusCode.Should().Be(HttpStatusCode.OK);
        var org = await presentation.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        org.Should().NotBeNull();
        org.ShortName.Should().Be("META");
        org.LogoMediaId.Should().Be(competitionLogoId);

        var start = new DateTimeOffset(2026, 8, 15, 0, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2027, 5, 30, 0, 0, 0, TimeSpan.Zero);
        using var schedule = await client.PostAsJsonAsync(
            $"/api/competitions/{id}/schedule",
            new SetCompetitionScheduleRequest(start, end),
            HostJson.Options);
        schedule.EnsureSuccessStatusCode();
        org = await schedule.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        org!.ScheduledStart.Should().Be(start);
        org.ScheduledEnd.Should().Be(end);

        using var listResponse = await client.GetAsync("/api/competitions");
        listResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var list = await listResponse.Content.ReadFromJsonAsync<List<CompetitionListItemDto>>(HostJson.Options);
        var row = list.Should().Contain(item => item.Id == id).Which;
        row.ScheduledStart.Should().Be(start);
        row.ScheduledEnd.Should().Be(end);
        row.LogoMediaId.Should().Be(competitionLogoId);

        using var add = await client.PostAsJsonAsync(
            $"/api/competitions/{id}/entries",
            new AddEntryRequest(
                "Paris Saint-Germain",
                ShortName: "PSG",
                LogoMediaId: entryLogoId,
                PrimaryColor: "#004170",
                SecondaryColor: "#DA291C"),
            HostJson.Options);
        add.EnsureSuccessStatusCode();
        org = await add.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        var entry = org!.Participants.Entries.Should().ContainSingle().Subject;
        entry.ShortName.Should().Be("PSG");
        entry.LogoMediaId.Should().Be(entryLogoId);
        entry.PrimaryColor.Should().Be("#004170");
        entry.SecondaryColor.Should().Be("#DA291C");

        using var content = await client.GetAsync($"/api/media/{competitionLogoId}/content");
        content.StatusCode.Should().Be(HttpStatusCode.OK);
        content.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        content.Headers.TryGetValues("Cache-Control", out var cacheControlValues).Should().BeTrue();
        cacheControlValues!.Single().Should().Be("public, max-age=31536000, immutable");
        var body = await content.Content.ReadAsByteArrayAsync();
        body.Should().Equal(Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="));
    }

    [IntegrationFact]
    public async Task Presentation_and_schedule_are_cleared_by_null_and_kept_when_a_member_is_omittedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        Guid competitionId;
        using (var client = factory.CreateClient())
        using (var create = await client.PostAsJsonAsync(
                   "/api/competitions",
                   new CreateCompetitionRequest($"Clear {Guid.CreateVersion7():N}"),
                   HostJson.Options))
        {
            create.EnsureSuccessStatusCode();
            competitionId = (await create.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options))!.Id;
        }

        var competition = $"/api/competitions/{competitionId}";
        var start = new DateTimeOffset(2026, 8, 15, 0, 0, 0, TimeSpan.Zero);
        var end = start.AddDays(30);
        await PostJsonExpectingAsync(factory, $"{competition}/presentation", new UpdateCompetitionPresentationRequest("META", null), HttpStatusCode.OK);
        await PostJsonExpectingAsync(factory, $"{competition}/schedule", new SetCompetitionScheduleRequest(start, end), HttpStatusCode.OK);
        await PostJsonExpectingAsync(factory, $"{competition}/entries", new AddEntryRequest("Paris", ShortName: "PSG", PrimaryColor: "#004170"), HttpStatusCode.OK);
        var entryId = (await ReadStructureAsync(factory, competition)).Participants.Entries.Single().EntryId;
        var entryPresentation = $"{competition}/entries/{entryId}/presentation";

        await PostJsonExpectingAsync(factory, $"{competition}/presentation", new { logoMediaId = (Guid?)null }, HttpStatusCode.BadRequest);
        await PostJsonExpectingAsync(factory, $"{competition}/schedule", new { scheduledStart = start }, HttpStatusCode.BadRequest);
        await PostJsonExpectingAsync(factory, entryPresentation, new { shortName = "PSG" }, HttpStatusCode.BadRequest);

        var kept = await ReadStructureAsync(factory, competition);
        kept.ShortName.Should().Be("META");
        kept.ScheduledStart.Should().Be(start);
        kept.ScheduledEnd.Should().Be(end);
        kept.Participants.Entries.Single().PrimaryColor.Should().Be("#004170");

        await PostJsonExpectingAsync(factory, $"{competition}/presentation", new UpdateCompetitionPresentationRequest(null, null), HttpStatusCode.OK);
        await PostJsonExpectingAsync(factory, $"{competition}/schedule", new SetCompetitionScheduleRequest(null, null), HttpStatusCode.OK);
        await PostJsonExpectingAsync(factory, entryPresentation, new UpdateEntryPresentationRequest("PSG", null, null, null, kept.Participants.Entries.Single().PresentationVersion!), HttpStatusCode.OK);

        var cleared = await ReadStructureAsync(factory, competition);
        cleared.ShortName.Should().BeNull();
        cleared.ScheduledStart.Should().BeNull();
        cleared.ScheduledEnd.Should().BeNull();
        cleared.Participants.Entries.Single().PrimaryColor.Should().BeNull();
    }

    [IntegrationFact]
    public async Task Referenced_logo_media_cannot_be_deleted_over_httpAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var create = await client.PostAsJsonAsync(
            "/api/competitions",
            new CreateCompetitionRequest($"Logos {Guid.CreateVersion7():N}"),
            HostJson.Options);
        create.StatusCode.Should().Be(HttpStatusCode.Created);
        var summary = await create.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options);
        summary.Should().NotBeNull();

        var competitionLogoId = await UploadPngAsync(factory, "competition.png");
        var entryLogoId = await UploadPngAsync(factory, "entry.png");

        using var presentation = await client.PostAsJsonAsync(
            $"/api/competitions/{summary.Id}/presentation",
            new UpdateCompetitionPresentationRequest("LOGO", competitionLogoId),
            HostJson.Options);
        presentation.EnsureSuccessStatusCode();
        using var add = await client.PostAsJsonAsync(
            $"/api/competitions/{summary.Id}/entries",
            new AddEntryRequest("Paris Saint-Germain", ShortName: "PSG", LogoMediaId: entryLogoId),
            HostJson.Options);
        add.EnsureSuccessStatusCode();

        foreach (var logoId in new[] { competitionLogoId, entryLogoId })
        {
            using var delete = await client.DeleteAsync($"/api/media/{logoId}");
            delete.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);

            using var content = await client.GetAsync($"/api/media/{logoId}/content");
            content.StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }

    private static async Task PostJsonExpectingAsync(
        PlayUpWebApplicationFactory factory,
        string url,
        object body,
        HttpStatusCode expected)
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync(url, body, HostJson.Options);
        response.StatusCode.Should().Be(expected, url);
    }

    private static async Task<StructureViewDto> ReadStructureAsync(
        PlayUpWebApplicationFactory factory,
        string competitionPath)
    {
        using var client = factory.CreateClient();
        return (await client.GetFromJsonAsync<StructureViewDto>($"{competitionPath}/structure", HostJson.Options))!;
    }

    private static async Task<Guid> UploadPngAsync(PlayUpWebApplicationFactory factory, string fileName)
    {
        // Minimal valid 1×1 PNG
        var bytes = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        using var client = factory.CreateClient();
        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(fileContent, "file", fileName);

        using var response = await client.PostAsync("/api/media", form);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var metadata = await response.Content.ReadFromJsonAsync<MediaMetadataDto>(HostJson.Options);
        metadata.Should().NotBeNull();
        return metadata.Id;
    }
}
