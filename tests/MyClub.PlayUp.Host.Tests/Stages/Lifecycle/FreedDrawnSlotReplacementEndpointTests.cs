// -----------------------------------------------------------------------
// <copyright file="FreedDrawnSlotReplacementEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-3")]
[Trait("Category", "Integration")]
public sealed class FreedDrawnSlotReplacementEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationTheory]
    [InlineData("Cup")]
    [InlineData("Swiss")]
    public async Task Freed_drawn_slot_accepts_manual_entries_assignment_and_clearAsync(string format)
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await SeedDrawnStageAsync(client, format);

        var before = await GetOverviewAsync(client, seed.StageId);
        before.ManualEntriesAddAllowed.Should().BeNull();
        before.ManualEntriesRemovableIds.Should().BeNull();

        var deleted = before.Slots.Single(slot => slot.SlotKey == "S1").EntryId!.Value;
        using var delete = await client.PostAsync(
            $"/api/competitions/{seed.CompetitionId}/entries/{deleted}/delete",
            null);
        delete.StatusCode.Should().Be(HttpStatusCode.OK);

        var afterDelete = await GetOverviewAsync(client, seed.StageId);
        afterDelete.ManualEntriesAddAllowed.Should().BeTrue();
        afterDelete.ManualEntriesRemovableIds.Should().BeEmpty();
        afterDelete.Slots.Single(slot => slot.SlotKey == "S1").EntryId.Should().BeNull();

        var replacement = await AddEntryAsync(client, seed.CompetitionId, "Replacement");
        var remaining = afterDelete.Slots
            .Where(slot => slot.EntryId is not null)
            .Select(slot => slot.EntryId!.Value)
            .ToArray();
        using var add = await client.PutAsJsonAsync(
            $"/api/stages/{seed.StageId}/manual-entries",
            new ReplaceStageManualEntriesRequest([.. remaining, replacement], remaining),
            HostJson.Options);
        add.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var afterAdd = await GetOverviewAsync(client, seed.StageId);
        afterAdd.ManualEntriesAddAllowed.Should().BeTrue();
        afterAdd.ManualEntriesRemovableIds.Should().Equal(replacement);

        using var assign = await client.PutAsJsonAsync(
            $"/api/stages/{seed.StageId}/slots/S1/assignment",
            new AssignEntryToSlotRequest(replacement, null),
            HostJson.Options);
        assign.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var placed = await ReloadStageAsync(factory, seed.StageId);
        placed.FindSlot("S1")!.EntryId!.Value.Value.Should().Be(replacement);
        placed.DirectAssignments.Should().Contain(assignment =>
            assignment.SlotKey == "S1" && assignment.EntryId.Value == replacement);

        using var clear = await client.DeleteAsync(
            $"/api/stages/{seed.StageId}/slots/S1/assignment?expectedEntryId={replacement}");
        clear.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var cleared = await ReloadStageAsync(factory, seed.StageId);
        cleared.FindSlot("S1")!.EntryId.Should().BeNull();
        cleared.DirectAssignments.Should().NotContain(assignment => assignment.EntryId.Value == replacement);
        var afterClear = await GetOverviewAsync(client, seed.StageId);
        afterClear.ManualEntriesAddAllowed.Should().BeTrue();
        afterClear.ManualEntriesRemovableIds.Should().Equal(replacement);
    }

    private static async Task<DrawnSeed> SeedDrawnStageAsync(HttpClient client, string format)
    {
        var competitionId = await CreateCompetitionAsync(client, $"Freed {format}");
        var entries = await AddEntriesAsync(client, competitionId, 4);
        var structureRequest = format == "Swiss"
            ? new ConfigureStructureRequest(
                StructureFormatKind.Swiss,
                SwissRoundCount: 3,
                SwissTeamCount: 4)
            : new ConfigureStructureRequest(StructureFormatKind.Cup, BracketSize: 4);
        using var structure = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            structureRequest,
            HostJson.Options);
        structure.EnsureSuccessStatusCode();
        var stageId = (await structure.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Format.PrimaryStageId!.Value;

        (await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/manual-entries",
            new ReplaceStageManualEntriesRequest(entries, []),
            HostJson.Options)).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/draw-rules",
            new ReplaceStageDrawRulesRequest(Clear: false, Mode: DrawMode.Random),
            HostJson.Options)).EnsureSuccessStatusCode();

        using var createDraw = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/draws",
            new CreateDrawRequest(DrawResolutionKind.Slot),
            HostJson.Options);
        createDraw.EnsureSuccessStatusCode();
        var drawId = (await createDraw.Content.ReadFromJsonAsync<DrawSummaryDto>(HostJson.Options))!.DrawId;
        (await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/draws/{drawId}/inputs",
            new ConfigureDrawInputsRequest(),
            HostJson.Options)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/stages/{stageId}/draws/{drawId}/generate", null)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/stages/{stageId}/draws/{drawId}/publish-and-apply", null))
            .EnsureSuccessStatusCode();
        return new DrawnSeed(competitionId, stageId);
    }

    private static async Task<StageOverviewDto> GetOverviewAsync(HttpClient client, Guid stageId)
    {
        using var response = await client.GetAsync($"/api/stages/{stageId}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<StageOverviewDto>(HostJson.Options))!;
    }

    private static async Task<Guid> CreateCompetitionAsync(HttpClient client, string prefix)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/competitions",
            new CreateCompetitionRequest($"{prefix} {Guid.CreateVersion7():N}"),
            HostJson.Options);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options))!.Id;
    }

    private static async Task<Guid[]> AddEntriesAsync(HttpClient client, Guid competitionId, int count)
    {
        var ids = new Guid[count];
        for (var index = 0; index < count; index++)
        {
            ids[index] = await AddEntryAsync(client, competitionId, $"Team {index}");
        }

        return ids;
    }

    private static async Task<Guid> AddEntryAsync(HttpClient client, Guid competitionId, string name)
    {
        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/entries",
            new AddEntryRequest(name),
            HostJson.Options);
        response.EnsureSuccessStatusCode();
        var view = await response.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        return view!.Participants.Entries.Single(entry => entry.DisplayName == name).EntryId;
    }

    private static async Task<Stage> ReloadStageAsync(PlayUpWebApplicationFactory factory, Guid stageId)
    {
        using var scope = factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(new StageId(stageId)))!;
    }

    private sealed record DrawnSeed(Guid CompetitionId, Guid StageId);
}
