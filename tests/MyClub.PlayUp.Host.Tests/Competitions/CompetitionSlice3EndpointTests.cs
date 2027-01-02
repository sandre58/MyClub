// -----------------------------------------------------------------------
// <copyright file="CompetitionSlice3EndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-3")]
[Trait("Category", "Integration")]
public sealed class CompetitionSlice3EndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Championship_materialize_then_optional_schedule_roundtripAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var competitionId = await CreateCompetitionAsync(client, "Champ3");
        await AddEntriesAsync(client, competitionId, 4);

        using var structureResponse = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Championship),
            HostJson.Options);
        structureResponse.EnsureSuccessStatusCode();
        var org = (await structureResponse.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure;
        var stageId = org.Format.PrimaryStageId!.Value;

        await HostStageHttpHelpers.FillRootCompositionFromActiveEntriesAsync(factory, competitionId, stageId);

        using (var prepare = await HostStageHttpHelpers.PostPrepareAsync(client, stageId))
        {
            prepare.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var materializeResponse = await client.PostAsync(
            $"/api/stages/{stageId}/matches/materialize",
            null);
        materializeResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        using var structureAfter = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        var view = await structureAfter.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        view!.Readiness.ReadyForMatchOperation.Should().BeTrue();
        view.Readiness.AttachedMatchCount.Should().Be(6);

        var resourceId = Guid.CreateVersion7();
        var start = new DateTimeOffset(2026, 9, 1, 10, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2026, 9, 30, 18, 0, 0, TimeSpan.Zero);
        using var generateResponse = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/schedule/generate",
            new GenerateScheduleRequest(
                start,
                end,
                GranularityMinutes: 60,
                TimeZoneId: "Europe/Paris",
                ResourceIds: [resourceId],
                MatchDurationMinutes: 90),
            HostJson.Options);
        generateResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var proposal = await generateResponse.Content.ReadFromJsonAsync<ScheduleProposalDto>(HostJson.Options);
        proposal.Should().NotBeNull();
        if (proposal.IsSuccess)
        {
            using var applyResponse = await client.PostAsJsonAsync(
                $"/api/stages/{stageId}/schedule/apply",
                new ApplyScheduleRequest(
                    proposal.Assignments,
                    [.. proposal.Assignments.Select(a => a.MatchId)]),
                HostJson.Options);
            applyResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }
    }

    [IntegrationFact]
    public async Task Groups_draw_pipeline_and_materialize_persistsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var competitionId = await CreateCompetitionAsync(client, "Groups3");
        var entryIds = await AddEntriesAsync(client, competitionId, 4);

        using var structureResponse = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Groups, GroupCount: 2, ParticipantsPerGroup: 2),
            HostJson.Options);
        var org = (await structureResponse.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure;
        var stageId = org.Format.PrimaryStageId!.Value;

        await SeedStageAffectationAsync(client, stageId, entryIds);

        using var drawRules = await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/draw-rules",
            new ReplaceStageDrawRulesRequest(Clear: false, Mode: DrawMode.Random, NumberOfPots: 2),
            HostJson.Options);
        drawRules.EnsureSuccessStatusCode();

        using var createDraw = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/draws",
            new CreateDrawRequest(DrawResolutionKind.Group),
            HostJson.Options);
        createDraw.StatusCode.Should().Be(HttpStatusCode.Created);
        var draw = await createDraw.Content.ReadFromJsonAsync<DrawSummaryDto>(HostJson.Options);
        draw!.Kind.Should().Be(DrawResolutionKind.Group);

        using var inputs = await client.PostAsync(
            $"/api/stages/{stageId}/draws/{draw.DrawId}/inputs",
            null);
        inputs.EnsureSuccessStatusCode();

        using var generate = await client.PostAsync(
            $"/api/stages/{stageId}/draws/{draw.DrawId}/generate",
            null);
        generate.EnsureSuccessStatusCode();
        var generated = await generate.Content.ReadFromJsonAsync<DrawGenerationDto>(HostJson.Options);
        generated!.IsResolved.Should().BeTrue();

        using var publish = await client.PostAsync(
            $"/api/stages/{stageId}/draws/{draw.DrawId}/publish",
            null);
        publish.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var apply = await client.PostAsync($"/api/stages/{stageId}/draws/{draw.DrawId}/apply", null);
        apply.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using (var prepare = await HostStageHttpHelpers.PostPrepareAsync(client, stageId))
        {
            prepare.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var materialize = await client.PostAsync(
            $"/api/stages/{stageId}/matches/materialize",
            null);
        materialize.EnsureSuccessStatusCode();

        using var structureAfter = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        var view = await structureAfter.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        view!.Readiness.ReadyForMatchOperation.Should().BeTrue();
        view.Readiness.AttachedMatchCount.Should().Be(2);
    }

    [IntegrationFact]
    public async Task Cup_slot_draw_apply_and_materialize_creates_matchesAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var competitionId = await CreateCompetitionAsync(client, "Cup3");
        var entryIds = await AddEntriesAsync(client, competitionId, 4);

        using var structureResponse = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Cup, BracketSize: 4),
            HostJson.Options);
        var org = (await structureResponse.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure;
        var stageId = org.Format.PrimaryStageId!.Value;

        await SeedStageAffectationAsync(client, stageId, entryIds);

        using var drawRules = await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/draw-rules",
            new ReplaceStageDrawRulesRequest(Clear: false, Mode: DrawMode.Random),
            HostJson.Options);
        drawRules.EnsureSuccessStatusCode();

        using var createDraw = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/draws",
            new CreateDrawRequest(DrawResolutionKind.Slot),
            HostJson.Options);
        createDraw.EnsureSuccessStatusCode();
        var draw = await createDraw.Content.ReadFromJsonAsync<DrawSummaryDto>(HostJson.Options);
        draw!.Kind.Should().Be(DrawResolutionKind.Slot);

        using var inputs = await client.PostAsync($"/api/stages/{stageId}/draws/{draw.DrawId}/inputs", null);
        inputs.EnsureSuccessStatusCode();
        using var generate = await client.PostAsync(
            $"/api/stages/{stageId}/draws/{draw.DrawId}/generate",
            null);
        generate.EnsureSuccessStatusCode();
        (await generate.Content.ReadFromJsonAsync<DrawGenerationDto>(HostJson.Options))!.IsResolved.Should().BeTrue();

        using var publish = await client.PostAsync($"/api/stages/{stageId}/draws/{draw.DrawId}/publish", null);
        publish.EnsureSuccessStatusCode();
        using var apply = await client.PostAsync($"/api/stages/{stageId}/draws/{draw.DrawId}/apply", null);
        apply.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using (var prepare = await HostStageHttpHelpers.PostPrepareAsync(client, stageId))
        {
            prepare.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var materialize = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/matches/materialize-from-slots",
            new MaterializeCupFromOccupiedSlotsRequest(["P1", "P2"]),
            HostJson.Options);
        materialize.StatusCode.Should().Be(HttpStatusCode.OK);

        using var structureAfter = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        var view = await structureAfter.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        view!.Readiness.ReadyForMatchOperation.Should().BeTrue();
        view.Readiness.AttachedMatchCount.Should().Be(2);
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

    private static async Task<Guid[]> AddEntriesAsync(HttpClient client, Guid competitionId, int count)
    {
        StructureViewDto? view = null;
        for (var i = 0; i < count; i++)
        {
            using var response = await client.PostAsJsonAsync(
                $"/api/competitions/{competitionId}/entries",
                new AddEntryRequest($"Team {i}"),
                HostJson.Options);
            response.EnsureSuccessStatusCode();
            view = await response.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        }

        return [.. view!.Participants.Entries.Select(entry => entry.EntryId)];
    }

    private static async Task SeedStageAffectationAsync(HttpClient client, Guid stageId, Guid[] entryIds)
    {
        using var affectation = await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/manual-entries",
            new ReplaceStageManualEntriesRequest(entryIds, []),
            HostJson.Options);
        affectation.EnsureSuccessStatusCode();
    }
}
