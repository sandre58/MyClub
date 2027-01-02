// -----------------------------------------------------------------------
// <copyright file="DeletePlacedEntryEndpointTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-2")]
[Trait("Category", "Integration")]
public sealed class DeletePlacedEntryEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Delete_placed_cup_team_clears_slot_and_direct_assignment_in_databaseAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreatePlacedCupAsync(client, "CupDelete", 4);
        var deleted = seed.EntryIds[0];

        using var response = await client.PostAsync(
            $"/api/competitions/{seed.CompetitionId}/entries/{deleted}/delete",
            null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var stage = await ReloadStageAsync(factory, seed.StageId);
        stage.FindSlot("S1")!.EntryId.Should().BeNull();
        stage.DirectAssignments.Should().NotContain(assignment => assignment.EntryId.Value == deleted);
        stage.Slots.Count(slot => slot.EntryId is not null).Should().Be(3);
        var competition = await ReloadCompetitionAsync(factory, seed.CompetitionId);
        competition.Entries.Should().NotContain(entry => entry.Id.Value == deleted);
    }

    [IntegrationFact]
    public async Task Delete_placed_swiss_team_clears_case_direct_assignment_and_bye_historyAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreatePlacedSwissAsync(client, "SwissDelete", 5);
        var deleted = seed.EntryIds[0];
        var slotKey = (await ReloadStageAsync(factory, seed.StageId)).Slots
            .Single(slot => slot.EntryId is { } occupant && occupant.Value == deleted)
            .SlotKey;

        using var response = await client.PostAsync(
            $"/api/competitions/{seed.CompetitionId}/entries/{deleted}/delete",
            null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var stage = await ReloadStageAsync(factory, seed.StageId);
        stage.FindSlot(slotKey)!.EntryId.Should().BeNull();
        stage.DirectAssignments.Should().NotContain(assignment => assignment.EntryId.Value == deleted);
        stage.SwissByeHistory.Should().BeEmpty();
    }

    [IntegrationFact]
    public async Task Delete_lot_of_placed_cup_teams_clears_both_places_in_databaseAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreatePlacedCupAsync(client, "CupLot", 4);

        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{seed.CompetitionId}/entry-lots/delete",
            new EntryIdsRequest([seed.EntryIds[0], seed.EntryIds[1]]),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var stage = await ReloadStageAsync(factory, seed.StageId);
        stage.Slots.Count(slot => slot.EntryId is null).Should().Be(2);
        stage.DirectAssignments.Should().HaveCount(2);
        var competition = await ReloadCompetitionAsync(factory, seed.CompetitionId);
        competition.Entries.Should().HaveCount(2);
    }

    [IntegrationFact]
    public async Task Delete_lot_is_refused_and_database_unchanged_when_one_team_is_on_a_ready_stageAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 28, 16, 0, 0, TimeSpan.Zero));
        var situation = SeedDraftAndReadyCups(clock);
        await PersistAsync(factory, situation);

        var draftEntry = situation.DraftEntryId;
        var readyEntry = situation.ReadyEntryId;
        var beforeDraft = await ReloadStageAsync(factory, situation.DraftStageId);
        var beforeReady = await ReloadStageAsync(factory, situation.ReadyStageId);
        var draftSlots = beforeDraft.Slots.Select(slot => (slot.SlotKey, slot.EntryId)).ToArray();
        var readySlots = beforeReady.Slots.Select(slot => (slot.SlotKey, slot.EntryId)).ToArray();
        var draftDirect = beforeDraft.DirectAssignments.ToArray();
        var readyDirect = beforeReady.DirectAssignments.ToArray();

        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{situation.CompetitionId}/entry-lots/delete",
            new EntryIdsRequest([draftEntry, readyEntry]),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(StageErrorCodes.StructureLocked);

        var competition = await ReloadCompetitionAsync(factory, situation.CompetitionId);
        competition.Entries.Should().Contain(entry => entry.Id.Value == draftEntry);
        competition.Entries.Should().Contain(entry => entry.Id.Value == readyEntry);
        var afterDraft = await ReloadStageAsync(factory, situation.DraftStageId);
        var afterReady = await ReloadStageAsync(factory, situation.ReadyStageId);
        afterDraft.Slots.Select(slot => (slot.SlotKey, slot.EntryId)).Should().Equal(draftSlots);
        afterReady.Slots.Select(slot => (slot.SlotKey, slot.EntryId)).Should().Equal(readySlots);
        afterDraft.DirectAssignments.Should().Equal(draftDirect);
        afterReady.DirectAssignments.Should().Equal(readyDirect);
    }

    [IntegrationFact]
    public async Task Delete_is_refused_when_ready_cup_holds_team_only_in_slotAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreatePlacedCupAsync(client, "CupReadySlot", 4);
        (await HostStageHttpHelpers.PostPrepareAsync(client, seed.StageId)).EnsureSuccessStatusCode();
        var remaining = seed.EntryIds.Skip(1).ToArray();
        (await client.PutAsJsonAsync(
            $"/api/stages/{seed.StageId}/manual-entries",
            new ReplaceStageManualEntriesRequest(remaining, seed.EntryIds),
            HostJson.Options)).EnsureSuccessStatusCode();
        var before = await ReloadStageAsync(factory, seed.StageId);
        before.FindSlot("S1")!.EntryId!.Value.Value.Should().Be(seed.EntryIds[0]);
        before.ManualEntries.Should().NotContain(entry => entry.EntryId.Value == seed.EntryIds[0]);

        using var response = await client.PostAsync(
            $"/api/competitions/{seed.CompetitionId}/entries/{seed.EntryIds[0]}/delete",
            null);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(StageErrorCodes.StructureLocked);

        var after = await ReloadStageAsync(factory, seed.StageId);
        after.FindSlot("S1")!.EntryId!.Value.Value.Should().Be(seed.EntryIds[0]);
        after.DirectAssignments.Should().Contain(assignment => assignment.EntryId.Value == seed.EntryIds[0]);
        var competition = await ReloadCompetitionAsync(factory, seed.CompetitionId);
        competition.Entries.Should().Contain(entry => entry.Id.Value == seed.EntryIds[0]);
    }

    private static async Task<CupSeed> CreatePlacedCupAsync(HttpClient client, string name, int teamCount)
    {
        var competitionId = await CreateCompetitionAsync(client, name);
        var entries = await AddEntriesAsync(client, competitionId, teamCount);
        using var structure = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Cup, BracketSize: teamCount),
            HostJson.Options);
        structure.EnsureSuccessStatusCode();
        var stageId = (await structure.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Format.PrimaryStageId!.Value;
        await AffectAsync(client, stageId, entries);
        await PlaceAllAsync(client, stageId, entries);
        return new CupSeed(competitionId, stageId, entries);
    }

    private static async Task<CupSeed> CreatePlacedSwissAsync(HttpClient client, string name, int teamCount)
    {
        var competitionId = await CreateCompetitionAsync(client, name);
        var entries = await AddEntriesAsync(client, competitionId, teamCount);
        using var structure = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Swiss, SwissRoundCount: 3, SwissTeamCount: teamCount),
            HostJson.Options);
        structure.EnsureSuccessStatusCode();
        var stageId = (await structure.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Format.PrimaryStageId!.Value;
        await AffectAsync(client, stageId, entries);
        await PlaceAllAsync(client, stageId, entries);
        return new CupSeed(competitionId, stageId, entries);
    }

    private static SeededLot SeedDraftAndReadyCups(FakeClock clock)
    {
        var competition = CreateCompetition.Execute($"Lot {Guid.CreateVersion7():N}", clock);
        var draftEntries = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"D{index}", clock).Id)
            .ToArray();
        var readyEntries = Enumerable.Range(0, 2)
            .Select(index => AddEntry.Execute(competition, $"R{index}", clock).Id)
            .ToArray();
        var draftStage = CreateManualCup(competition, draftEntries, "Draft cup", clock);
        var readyStage = CreateManualCup(competition, readyEntries, "Ready cup", clock);
        readyStage.Prepare(clock);
        return new SeededLot(
            competition,
            [draftStage, readyStage],
            competition.Id.Value,
            draftStage.Id.Value,
            readyStage.Id.Value,
            draftEntries[0].Value,
            readyEntries[0].Value);
    }

    private static Stage CreateManualCup(
        Competition competition,
        EntryId[] entries,
        string name,
        FakeClock clock)
    {
        var stage = Stage.Create(competition.Id, new StageName(name), SampleRegulations.Standard(), clock);
        competition.AddStage(stage.Id, clock);
        stage.AddRound("Tour 1", clock);
        for (var index = 0; index < entries.Length; index++)
        {
            stage.AddSlot($"S{index + 1}");
        }

        stage.SeedEntryRoundBracketPairs();
        stage.ReplaceManualEntries(entries, clock);
        var inbound = CompetitionInboundFeeds.For(stage, stage);
        for (var index = 0; index < entries.Length; index++)
        {
            stage.AssignEntryToSlot(stage.Slots[index].SlotKey, entries[index], inbound, clock);
        }

        return stage;
    }

    private static async Task PersistAsync(PlayUpWebApplicationFactory factory, SeededLot seed)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        competitions.Add(seed.Competition);
        foreach (var stage in seed.Stages)
        {
            stages.Add(stage);
        }

        await unitOfWork.SaveChangesAsync();
    }

    private static async Task PlaceAllAsync(HttpClient client, Guid stageId, Guid[] entries)
    {
        for (var index = 0; index < entries.Length; index++)
        {
            using var response = await client.PutAsJsonAsync(
                $"/api/stages/{stageId}/slots/S{index + 1}/assignment",
                new AssignEntryToSlotRequest(entries[index], null),
                HostJson.Options);
            response.EnsureSuccessStatusCode();
        }
    }

    private static async Task AffectAsync(HttpClient client, Guid stageId, Guid[] entries) =>
        (await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/manual-entries",
            new ReplaceStageManualEntriesRequest(entries, []),
            HostJson.Options)).EnsureSuccessStatusCode();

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
        StructureViewDto? view = null;
        for (var index = 0; index < count; index++)
        {
            using var response = await client.PostAsJsonAsync(
                $"/api/competitions/{competitionId}/entries",
                new AddEntryRequest($"Team {index}"),
                HostJson.Options);
            response.EnsureSuccessStatusCode();
            view = await response.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        }

        return [.. view!.Participants.Entries.Select(entry => entry.EntryId)];
    }

    private static async Task<Stage> ReloadStageAsync(PlayUpWebApplicationFactory factory, Guid stageId)
    {
        using var scope = factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(new StageId(stageId)))!;
    }

    private static async Task<Competition> ReloadCompetitionAsync(
        PlayUpWebApplicationFactory factory,
        Guid competitionId)
    {
        using var scope = factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>()
            .GetByIdForUpdateAsync(new CompetitionId(competitionId)))!;
    }

    private sealed record CupSeed(Guid CompetitionId, Guid StageId, Guid[] EntryIds);

    private sealed record SeededLot(
        Competition Competition,
        IReadOnlyList<Stage> Stages,
        Guid CompetitionId,
        Guid DraftStageId,
        Guid ReadyStageId,
        Guid DraftEntryId,
        Guid ReadyEntryId);
}
