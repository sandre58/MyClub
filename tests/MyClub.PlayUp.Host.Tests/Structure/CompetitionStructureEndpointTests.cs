// -----------------------------------------------------------------------
// <copyright file="CompetitionStructureEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Tests.Support;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-2")]
[Trait("Category", "Integration")]
public sealed class CompetitionStructureEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Entries_structure_roundtrip_persistsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var createResponse = await client.PostAsJsonAsync(
            "/api/competitions",
            new CreateCompetitionRequest($"Slice2 Org {Guid.CreateVersion7():N}"),
            HostJson.Options);
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await createResponse.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options);
        created.Should().NotBeNull();
        var competitionId = created.Id;

        using var addResponse = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/entries",
            new AddEntryRequest("Alpha"),
            HostJson.Options);
        addResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var afterAdd = await addResponse.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        afterAdd.Should().NotBeNull();
        afterAdd.Participants.ActiveCount.Should().Be(1);

        using var addSecond = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/entries",
            new AddEntryRequest("Beta"),
            HostJson.Options);
        addSecond.StatusCode.Should().Be(HttpStatusCode.OK);

        using var structureResponse = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Championship),
            HostJson.Options);
        structureResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var structured = await structureResponse.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options);
        structured.Should().NotBeNull();
        structured.StageCreated.Should().BeTrue();
        structured.RebuildImpact.Should().BeNull();
        structured.Structure.Format.Kind.Should().Be(StructureFormatKind.Championship);

        // Pre-Materialize: skeleton seed only.
        structured.Structure.Structure.MatchdayCount.Should().Be(1);
        structured.Structure.Readiness.ReadyForNextSlice.Should().BeTrue();
        structured.Structure.Readiness.ReadyForSchedulePath.Should().BeTrue();

        using var getResponse = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var reloaded = await getResponse.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        reloaded.Should().NotBeNull();
        reloaded.Participants.ActiveCount.Should().Be(2);
        reloaded.Structure.MatchdayCount.Should().Be(1);
        reloaded.Format.PrimaryStageId.Should().NotBeNull();
    }

    [IntegrationFact]
    public async Task ConfigureStructure_groups_and_cup_workAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var groupsCompetitionId = await CreateCompetitionAsync(client, "Groups");

        await client.PostAsJsonAsync($"/api/competitions/{groupsCompetitionId}/entries", new AddEntryRequest("A"), HostJson.Options);
        await client.PostAsJsonAsync($"/api/competitions/{groupsCompetitionId}/entries", new AddEntryRequest("B"), HostJson.Options);

        using var groupsResponse = await client.PostAsJsonAsync(
            $"/api/competitions/{groupsCompetitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Groups, GroupCount: 2, ParticipantsPerGroup: 2),
            HostJson.Options);
        groupsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var groups = await groupsResponse.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options);
        groups!.Structure.Structure.GroupCount.Should().Be(2);
        groups.Structure.Structure.NumberOfPots.Should().BeNull();
        groups.Structure.Stages.Should().ContainSingle()
            .Which.GroupCapacities.Should().Equal(2, 2);
        groups.Structure.Readiness.ReadyForDraw.Should().BeFalse();

        var cupCompetitionId = await CreateCompetitionAsync(client, "Cup");
        await client.PostAsJsonAsync($"/api/competitions/{cupCompetitionId}/entries", new AddEntryRequest("A"), HostJson.Options);
        await client.PostAsJsonAsync($"/api/competitions/{cupCompetitionId}/entries", new AddEntryRequest("B"), HostJson.Options);

        using var cupResponse = await client.PostAsJsonAsync(
            $"/api/competitions/{cupCompetitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Cup, BracketSize: 4),
            HostJson.Options);
        cupResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var cup = await cupResponse.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options);
        cup!.StageCreated.Should().BeTrue();
        cup.Structure.Format.Kind.Should().Be(StructureFormatKind.Cup);
        cup.Structure.Structure.SlotCount.Should().Be(4);
        cup.Structure.Structure.RoundCount.Should().Be(1);
        cup.Structure.Readiness.ReadyForDraw.Should().BeTrue();
        cup.Structure.Readiness.BlockerDetails.Should().NotBeNull();
        cup.Structure.Readiness.BlockerDetails.Should().BeEmpty();
    }

    [IntegrationFact]
    public async Task ConfigureStructure_swiss_persists_settingsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var competitionId = await CreateCompetitionAsync(client, "Swiss");

        await client.PostAsJsonAsync($"/api/competitions/{competitionId}/entries", new AddEntryRequest("A"), HostJson.Options);
        await client.PostAsJsonAsync($"/api/competitions/{competitionId}/entries", new AddEntryRequest("B"), HostJson.Options);

        using var swissResponse = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Swiss, SwissRoundCount: 5, SwissTeamCount: 8),
            HostJson.Options);
        swissResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var swiss = await swissResponse.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options);
        swiss!.Structure.Format.Kind.Should().Be(StructureFormatKind.Swiss);
        swiss.Structure.Structure.SwissRoundCount.Should().Be(5);
        swiss.Structure.Structure.SlotCount.Should().Be(8);
        swiss.Structure.Structure.MatchdayCount.Should().Be(0);
        swiss.Structure.Readiness.ReadyForSchedulePath.Should().BeTrue();
        swiss.Structure.Readiness.ReadyForMaterialization.Should().BeFalse();
    }

    [IntegrationFact]
    public async Task Rename_delete_and_replace_regulationAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "Mutations");

        using var addResponse = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/entries",
            new AddEntryRequest("Old Name"),
            HostJson.Options);
        var view = await addResponse.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        var entryId = view!.Participants.Entries[0].EntryId;

        using var renameResponse = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/entries/{entryId}/rename",
            new RenameEntryRequest("New Name"),
            HostJson.Options);
        renameResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        (await renameResponse.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options))!
            .Participants.Entries[0].DisplayName.Should().Be("New Name");

        using var addOther = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/entries",
            new AddEntryRequest("Other"),
            HostJson.Options);
        var otherId = (await addOther.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options))!
            .Participants.Entries.Single(entry => entry.DisplayName == "Other").EntryId;

        using var deleteResponse = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/entries/{otherId}/delete",
            new { },
            HostJson.Options);
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        using var withdrawWhileDraft = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/entries/{entryId}/withdraw",
            new { },
            HostJson.Options);
        withdrawWhileDraft.StatusCode.Should().Be(HttpStatusCode.Conflict);

        using var regulationResponse = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/regulation",
            new ReplaceRegulationRequest(
                MinimumTeams: 3,
                MaximumTeams: 32,
                DurationPerPeriod: 40,
                NumberOfPeriods: 2,
                HalfTimeDuration: 10,
                WinPoints: 3,
                DrawPoints: 1,
                LossPoints: 0,
                ExpectedVersion: await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId)),
            HostJson.Options);
        regulationResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var regulated = await regulationResponse.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        regulated!.Regulation.MinimumTeams.Should().Be(3);
        regulated.Regulation.MaximumTeams.Should().Be(32);
        regulated.Regulation.DurationPerPeriod.Should().Be(40);
        regulated.Regulation.AllowedTypes.Should().BeEmpty();
    }

    [IntegrationFact]
    public async Task Replace_regulation_accepts_maximum_teams_capAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "EntryCap256");

        using var response = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/regulation",
            new ReplaceRegulationRequest(
                MinimumTeams: 2,
                MaximumTeams: EntryRules.MaxMaximumTeams,
                DurationPerPeriod: 45,
                NumberOfPeriods: 2,
                HalfTimeDuration: 15,
                WinPoints: 3,
                DrawPoints: 1,
                LossPoints: 0,
                ExpectedVersion: await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId)),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var view = await response.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        view!.Regulation.MaximumTeams.Should().Be(EntryRules.MaxMaximumTeams);
    }

    [IntegrationFact]
    public async Task Replace_regulation_rejects_maximum_teams_above_capAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "EntryCap257");

        using var response = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/regulation",
            new ReplaceRegulationRequest(
                MinimumTeams: 2,
                MaximumTeams: EntryRules.MaxMaximumTeams + 1,
                DurationPerPeriod: 45,
                NumberOfPeriods: 2,
                HalfTimeDuration: 15,
                WinPoints: 3,
                DrawPoints: 1,
                LossPoints: 0,
                ExpectedVersion: await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId)),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.EntryRulesOutOfRange);
    }

    [IntegrationFact]
    public async Task Replace_regulation_allowed_types_roundtrip_and_preserve_when_omittedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "AllowedTypes");

        using var setTypes = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/regulation",
            new ReplaceRegulationRequest(
                MinimumTeams: 2,
                MaximumTeams: 64,
                DurationPerPeriod: 45,
                NumberOfPeriods: 2,
                HalfTimeDuration: 15,
                WinPoints: 3,
                DrawPoints: 1,
                LossPoints: 0,
                ExpectedVersion: await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId),
                AllowedTypes: [DisciplinaryType.Yellow, DisciplinaryType.Red]),
            HostJson.Options);
        setTypes.StatusCode.Should().Be(HttpStatusCode.OK);
        var withTypes = await setTypes.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        withTypes!.Regulation.AllowedTypes.Should().BeEquivalentTo(
            [DisciplinaryType.Yellow, DisciplinaryType.Red]);

        using var omitTypes = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/regulation",
            new ReplaceRegulationRequest(
                MinimumTeams: 4,
                MaximumTeams: 32,
                DurationPerPeriod: 40,
                NumberOfPeriods: 2,
                HalfTimeDuration: 10,
                WinPoints: 3,
                DrawPoints: 1,
                LossPoints: 0,
                ExpectedVersion: await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId)),
            HostJson.Options);
        omitTypes.StatusCode.Should().Be(HttpStatusCode.OK);
        var preserved = await omitTypes.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        preserved!.Regulation.MinimumTeams.Should().Be(4);
        preserved.Regulation.AllowedTypes.Should().BeEquivalentTo(
            [DisciplinaryType.Yellow, DisciplinaryType.Red],
            "omitting AllowedTypes must not wipe DisciplinaryRules to None");

        using var clearTypes = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/regulation",
            new ReplaceRegulationRequest(
                MinimumTeams: 4,
                MaximumTeams: 32,
                DurationPerPeriod: 40,
                NumberOfPeriods: 2,
                HalfTimeDuration: 10,
                WinPoints: 3,
                DrawPoints: 1,
                LossPoints: 0,
                ExpectedVersion: await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId),
                AllowedTypes: []),
            HostJson.Options);
        clearTypes.StatusCode.Should().Be(HttpStatusCode.OK);
        var cleared = await clearTypes.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        cleared!.Regulation.AllowedTypes.Should().BeEmpty();
    }

    [IntegrationFact]
    public async Task ConfigureStructure_cup_tree_rejects_when_first_round_exceeds_maximum_teamsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "CupTreeCap");

        using var regulationResponse = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/regulation",
            new ReplaceRegulationRequest(
                MinimumTeams: 2,
                MaximumTeams: 32,
                DurationPerPeriod: 45,
                NumberOfPeriods: 2,
                HalfTimeDuration: 15,
                WinPoints: 3,
                DrawPoints: 1,
                LossPoints: 0,
                ExpectedVersion: await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId)),
            HostJson.Options);
        regulationResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(
                StructureFormatKind.Cup,
                FirstRoundConfrontations: 32,
                RoundCount: 1,
                ThirdPlace: false),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(RulesErrorCodes.EntryRulesInvalid);
    }

    [IntegrationFact]
    public async Task AddCompetitionStage_cup_tree_rejects_when_first_round_exceeds_maximum_teamsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "CupAddCap");

        using var regulationResponse = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/regulation",
            new ReplaceRegulationRequest(
                MinimumTeams: 2,
                MaximumTeams: 32,
                DurationPerPeriod: 45,
                NumberOfPeriods: 2,
                HalfTimeDuration: 15,
                WinPoints: 3,
                DrawPoints: 1,
                LossPoints: 0,
                ExpectedVersion: await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId)),
            HostJson.Options);
        regulationResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/stages",
            new AddCompetitionStageRequest(
                StructureFormatKind.Cup,
                "Extra",
                FirstRoundConfrontations: 32,
                RoundCount: 1,
                ThirdPlace: false),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(RulesErrorCodes.EntryRulesInvalid);
    }

    [IntegrationFact]
    public async Task AddCompetitionStage_legacy_bracket_rejects_when_size_exceeds_maximum_teamsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "CupLegacyCap");

        using var regulationResponse = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/regulation",
            new ReplaceRegulationRequest(
                MinimumTeams: 2,
                MaximumTeams: 32,
                DurationPerPeriod: 45,
                NumberOfPeriods: 2,
                HalfTimeDuration: 15,
                WinPoints: 3,
                DrawPoints: 1,
                LossPoints: 0,
                ExpectedVersion: await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId)),
            HostJson.Options);
        regulationResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/stages",
            new AddCompetitionStageRequest(StructureFormatKind.Cup, "Big", BracketSize: 64),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(RulesErrorCodes.EntryRulesInvalid);
    }

    [IntegrationFact]
    public async Task ReplaceRegulation_rejects_when_maximum_below_cup_tree_entry_slotsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "CupRegCap");

        using var configure = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(
                StructureFormatKind.Cup,
                FirstRoundConfrontations: 16,
                RoundCount: 2,
                ThirdPlace: false),
            HostJson.Options);
        configure.EnsureSuccessStatusCode();

        using var response = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/regulation",
            new ReplaceRegulationRequest(
                MinimumTeams: 2,
                MaximumTeams: 16,
                DurationPerPeriod: 45,
                NumberOfPeriods: 2,
                HalfTimeDuration: 15,
                WinPoints: 3,
                DrawPoints: 1,
                LossPoints: 0,
                ExpectedVersion: await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId)),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(RulesErrorCodes.EntryRulesInvalid);
    }

    [IntegrationFact]
    public async Task Cup_non_power_of_two_returns_application_errorAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "BadCup");

        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Cup, BracketSize: 6),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.CupBracketNotPowerOfTwo);
    }

    [IntegrationFact]
    public async Task Structure_unknown_competition_returns_404Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"/api/competitions/{Guid.CreateVersion7()}/structure");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.CompetitionNotFound);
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

    private static string? GetCode(ProblemDetails problem) =>
        !problem.Extensions.TryGetValue("code", out var raw) || raw is null
            ? null
            : raw switch
            {
                string text => text,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
                _ => raw.ToString()
            };
}
