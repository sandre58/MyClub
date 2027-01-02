// -----------------------------------------------------------------------
// <copyright file="DraftRegulationUnderLiveCompetitionEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-4")]
[Trait("Category", "Integration")]
public sealed class DraftRegulationUnderLiveCompetitionEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Extra_time_added_to_a_draft_final_is_offered_at_result_entryAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (competitionId, _, finalStageId) = await CreateRunningCompetitionWithDraftFinalAsync(factory, client);

        using (var matchRules = await client.PutAsJsonAsync(
                   $"/api/stages/{finalStageId}/match-rules",
                   new ReplaceStageMatchRulesRequest(
                       DurationPerPeriod: 45,
                       NumberOfPeriods: 2,
                       HalfTimeDuration: 15,
                       HasExtraTime: true,
                       ExtraTimeDurationPerPeriod: 15,
                       ExtraTimeNumberOfPeriods: 2,
                       HasPenaltyShootout: true,
                       PenaltyInitialKicksPerTeam: 5),
                   HostJson.Options))
        {
            matchRules.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var tieFormat = await client.PutAsJsonAsync(
                   $"/api/stages/{finalStageId}/tie-format",
                   new ReplaceStageDefaultTieFormatRequest(
                       Clear: false,
                       NumberOfLegs: 1,
                       HasExtraTimeRule: true,
                       HasPenaltyShootoutRule: true),
                   HostJson.Options))
        {
            tieFormat.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var affectation = await client.PutAsJsonAsync(
                   $"/api/stages/{finalStageId}/manual-entries",
                   new ReplaceStageManualEntriesRequest(await ReadActiveEntryIdsAsync(client, competitionId), []),
                   HostJson.Options))
        {
            affectation.EnsureSuccessStatusCode();
        }

        var entryIds = await ReadActiveEntryIdsAsync(client, competitionId);
        var slotKeys = (await ReadStageAsync(client, finalStageId)).Slots.Select(slot => slot.SlotKey).Order().ToArray();
        for (var i = 0; i < slotKeys.Length; i++)
        {
            using var assignment = await client.PutAsJsonAsync(
                $"/api/stages/{finalStageId}/slots/{slotKeys[i]}/assignment",
                new AssignEntryToSlotRequest(entryIds[i], ExpectedEntryId: null),
                HostJson.Options);
            assignment.EnsureSuccessStatusCode();
        }

        using (var prepare = await HostStageHttpHelpers.PostPrepareAsync(client, finalStageId))
        {
            prepare.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var materialize = await client.PostAsJsonAsync(
                   $"/api/stages/{finalStageId}/matches/materialize-from-slots",
                   new MaterializeCupFromOccupiedSlotsRequest(["P1"]),
                   HostJson.Options))
        {
            materialize.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var matchId = (await ReadStageAsync(client, finalStageId))
            .Rounds.SelectMany(round => round.Fixtures)
            .SelectMany(fixture => fixture.Attachments)
            .Single()
            .MatchId;
        using var detail = await client.GetAsync($"/api/matches/{matchId}");
        var match = await detail.Content.ReadFromJsonAsync<MatchDetailDto>(HostJson.Options);
        match!.ResultEntry.Should().NotBeNull();
        match.ResultEntry!.ExtraTimeAllowed.Should().BeTrue();
        match.ResultEntry.PenaltyShootoutAllowed.Should().BeTrue();
    }

    private static async Task<(Guid CompetitionId, Guid LeagueStageId, Guid FinalStageId)> CreateRunningCompetitionWithDraftFinalAsync(
        PlayUpWebApplicationFactory factory,
        HttpClient client)
    {
        using var create = await client.PostAsJsonAsync(
            "/api/competitions",
            new CreateCompetitionRequest($"Draft final {Guid.CreateVersion7():N}"),
            HostJson.Options);
        create.EnsureSuccessStatusCode();
        var competitionId = (await create.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options))!.Id;

        foreach (var name in (string[])["A", "B"])
        {
            using var entry = await client.PostAsJsonAsync(
                $"/api/competitions/{competitionId}/entries",
                new AddEntryRequest(name),
                HostJson.Options);
            entry.EnsureSuccessStatusCode();
        }

        using var structure = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Championship),
            HostJson.Options);
        structure.EnsureSuccessStatusCode();
        var leagueStageId = (await structure.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Format.PrimaryStageId!.Value;

        using var finalStage = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/stages",
            new AddCompetitionStageRequest(StructureFormatKind.Cup, "Finale", BracketSize: 2),
            HostJson.Options);
        finalStage.StatusCode.Should().Be(HttpStatusCode.Created);
        var finalStageId = (await finalStage.Content.ReadFromJsonAsync<AddCompetitionStageResponse>(HostJson.Options))!.StageId;

        await HostStageHttpHelpers.FillRootCompositionFromActiveEntriesAsync(factory, competitionId, leagueStageId);
        using (var prepareStage = await HostStageHttpHelpers.PostPrepareAsync(client, leagueStageId))
        {
            prepareStage.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var prepare = await client.PostAsync($"/api/competitions/{competitionId}/prepare", null))
        {
            prepare.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var start = await client.PostAsync($"/api/competitions/{competitionId}/start", null);
        start.StatusCode.Should().Be(HttpStatusCode.NoContent);

        return (competitionId, leagueStageId, finalStageId);
    }

    private static async Task<Guid[]> ReadActiveEntryIdsAsync(HttpClient client, Guid competitionId)
    {
        using var response = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        var view = await response.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        return [.. view!.Participants.Entries.Select(entry => entry.EntryId)];
    }

    private static async Task<StageOverviewDto> ReadStageAsync(HttpClient client, Guid stageId)
    {
        using var response = await client.GetAsync($"/api/stages/{stageId}");
        return (await response.Content.ReadFromJsonAsync<StageOverviewDto>(HostJson.Options))!;
    }
}
