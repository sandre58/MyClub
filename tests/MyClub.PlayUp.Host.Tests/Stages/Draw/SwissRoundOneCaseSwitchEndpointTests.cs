// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneCaseSwitchEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-1")]
[Trait("Category", "Integration")]
public sealed class SwissRoundOneCaseSwitchEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Configure_swiss_with_eight_and_five_teams_stores_pairs_and_the_exempt_caseAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var even = await CreateSwissAsync(client, "Even", 8, 3, 8);
        var evenSchematic = await ReadSchematicAsync(client, even.StageId);
        evenSchematic.Cases.Should().HaveCount(8);
        evenSchematic.Cases.Should()
            .OnlyContain(item => item.FormPosition.Kind == StageSchematicAssembler.FormKindCupSlot);
        evenSchematic.Connections.Select(connection => connection.PairKey).Should().Equal("P1", "P2", "P3", "P4");
        evenSchematic.Cases.Should().AllSatisfy(item => item.FormPosition.Side.Should().NotBeNull());

        var odd = await CreateSwissAsync(client, "Odd", 5, 3, 5);
        var oddSchematic = await ReadSchematicAsync(client, odd.StageId);
        oddSchematic.Cases.Should().HaveCount(5);
        oddSchematic.Connections.Select(connection => connection.PairKey).Should().Equal("P1", "P2");
        oddSchematic.Cases.Single(item => item.FormPosition.SlotKey == "S5").FormPosition.Side.Should().BeNull();
    }

    [IntegrationFact]
    public async Task Configure_swiss_refuses_a_team_count_outside_the_entry_rulesAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "Bounds");
        await AddEntriesAsync(client, competitionId, 2);

        using var tooSmall = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Swiss, SwissRoundCount: 2, SwissTeamCount: 1),
            HostJson.Options);
        tooSmall.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HostProblemDetails.ReadCodeAsync(tooSmall)).Should().Be(ApplicationErrorCodes.InvalidStructureIntent);

        var above = await CreateCompetitionAsync(client, "Above");
        await AddEntriesAsync(client, above, 2);
        using var tooLarge = await client.PostAsJsonAsync(
            $"/api/competitions/{above}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Swiss, SwissRoundCount: 2, SwissTeamCount: 257),
            HostJson.Options);
        tooLarge.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HostProblemDetails.ReadCodeAsync(tooLarge)).Should().Be(ApplicationErrorCodes.InvalidStructureIntent);
    }

    [IntegrationFact]
    public async Task Rebuild_changes_team_count_and_reports_the_cleared_impactAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreateSwissAsync(client, "Rebuild", 8, 3, 8);
        await AffectAsync(client, seed.StageId, seed.EntryIds);
        (await client.PutAsJsonAsync(
            DrawRulesUri(seed.StageId),
            new ReplaceStageDrawRulesRequest(false, DrawMode.Random),
            HostJson.Options)).EnsureSuccessStatusCode();
        (await AssignAsync(client, seed.StageId, "S1", seed.EntryIds[0], null)).StatusCode
            .Should().Be(HttpStatusCode.NoContent);

        using var rebuild = await client.PutAsJsonAsync(
            $"/api/stages/{seed.StageId}/structure",
            new RebuildStageStructureRequest(StructureFormatKind.Swiss, SwissRoundCount: 3, SwissTeamCount: 4),
            HostJson.Options);
        rebuild.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await rebuild.Content.ReadFromJsonAsync<RebuildStageStructureResponse>(HostJson.Options);
        body!.Impact.ClearedSlots.Should().Be(8);
        body.Impact.ClearedDirectAssignments.Should().Be(1);
        body.Impact.ClearedCompositionEntries.Should().Be(8);
        body.Impact.ClearedDrawRules.Should().BeTrue();
        body.Structure.Structure.SlotCount.Should().Be(4);

        var stage = await ReloadAsync(factory, seed.StageId);
        stage.Slots.Select(slot => slot.SlotKey).Should().Equal("S1", "S2", "S3", "S4");
        stage.BracketPairs.Should().HaveCount(2);
        stage.DirectAssignments.Should().BeEmpty();
        stage.CompositionEntries.Should().BeEmpty();
        stage.Regulation.DrawRules.Should().BeNull();
    }

    [IntegrationFact]
    public async Task Rebuild_and_swiss_settings_refuse_a_team_count_change_outside_draftAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreateSwissAsync(client, "Locked", 4, 3, 4);
        await AffectAsync(client, seed.StageId, seed.EntryIds);

        using var settings = await client.PutAsJsonAsync(
            SwissSettingsUri(seed.StageId),
            new ReplaceStageSwissSettingsRequest(3, 6),
            HostJson.Options);
        settings.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(settings)).Should().Be(StageErrorCodes.StructureLocked);
        (await ReloadAsync(factory, seed.StageId)).SwissSettings!.TeamCount.Should().Be(4);

        (await client.PutAsJsonAsync(
            SwissSettingsUri(seed.StageId),
            new ReplaceStageSwissSettingsRequest(2),
            HostJson.Options)).EnsureSuccessStatusCode();
        (await ReloadAsync(factory, seed.StageId)).SwissSettings!.RoundCount.Should().Be(2);

        (await HostStageHttpHelpers.PostPrepareAsync(client, seed.StageId)).EnsureSuccessStatusCode();
        using var ready = await client.PutAsJsonAsync(
            $"/api/stages/{seed.StageId}/structure",
            new RebuildStageStructureRequest(StructureFormatKind.Swiss, SwissRoundCount: 2, SwissTeamCount: 4),
            HostJson.Options);
        ready.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(ready)).Should().Be(ApplicationErrorCodes.StructureNotMutable);

        (await client.PostAsync($"/api/competitions/{seed.CompetitionId}/prepare", null)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/competitions/{seed.CompetitionId}/start", null)).EnsureSuccessStatusCode();
        using var running = await client.PutAsJsonAsync(
            $"/api/stages/{seed.StageId}/structure",
            new RebuildStageStructureRequest(StructureFormatKind.Swiss, SwissRoundCount: 2, SwissTeamCount: 4),
            HostJson.Options);
        running.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(running)).Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [IntegrationFact]
    public async Task Manual_placement_put_and_delete_use_the_cup_guardsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreateSwissAsync(client, "Place", 4, 2, 4);
        await AffectAsync(client, seed.StageId, [.. seed.EntryIds.Take(3)]);

        (await AssignAsync(client, seed.StageId, "S1", seed.EntryIds[0], null)).StatusCode
            .Should().Be(HttpStatusCode.NoContent);
        using var stale = await AssignAsync(client, seed.StageId, "S1", seed.EntryIds[1], null);
        stale.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(stale)).Should().Be(ApplicationErrorCodes.SlotAssignmentStale);

        using var outsider = await AssignAsync(client, seed.StageId, "S2", seed.EntryIds[3], null);
        outsider.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(outsider)).Should().Be(StageErrorCodes.EntryNotInPopulation);

        await AffectAsync(client, seed.StageId, seed.EntryIds, [.. seed.EntryIds.Take(3)]);
        (await AssignAsync(client, seed.StageId, "S2", seed.EntryIds[0], null)).StatusCode
            .Should().Be(HttpStatusCode.Conflict);
        using var duplicate = await AssignAsync(client, seed.StageId, "S2", seed.EntryIds[0], null);
        (await HostProblemDetails.ReadCodeAsync(duplicate)).Should().Be(StageErrorCodes.DuplicateEntry);

        using var missing = await AssignAsync(client, seed.StageId, "S99", seed.EntryIds[1], null);
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await HostProblemDetails.ReadCodeAsync(missing)).Should().Be(StageErrorCodes.SlotNotFound);

        using var deleteStale = await client.DeleteAsync(AssignmentUri(seed.StageId, "S1", Guid.CreateVersion7()));
        deleteStale.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(deleteStale)).Should().Be(ApplicationErrorCodes.SlotAssignmentStale);
        using var deleteUnknown = await client.DeleteAsync(AssignmentUri(seed.StageId, "S99", seed.EntryIds[0]));
        deleteUnknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await HostProblemDetails.ReadCodeAsync(deleteUnknown)).Should().Be(StageErrorCodes.SlotNotFound);
        using var deleted = await client.DeleteAsync(AssignmentUri(seed.StageId, "S1", seed.EntryIds[0]));
        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ReloadAsync(factory, seed.StageId)).FindSlot("S1")!.EntryId.Should().BeNull();
    }

    [IntegrationFact]
    public async Task Manual_placement_refuses_an_applied_draw_a_materialized_pair_and_a_running_phaseAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var drawn = await CreateSwissAsync(client, "Drawn", 4, 2, 4);
        await AffectAsync(client, drawn.StageId, drawn.EntryIds);
        await DrawFillAsync(client, drawn.StageId);
        var drawnStage = await ReloadAsync(factory, drawn.StageId);
        drawnStage.Slots.Should().OnlyContain(slot => slot.ResolutionProvenanceKind == ResolutionProvenanceKind.Draw);
        var occupant = drawnStage.FindSlot("S1")!.EntryId!.Value.Value;
        var other = drawn.EntryIds.First(id => id != occupant);
        using var protectedPut = await AssignAsync(client, drawn.StageId, "S1", other, occupant);
        protectedPut.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(protectedPut)).Should().Be(ApplicationErrorCodes.AppliedDrawSlotPlacementProtected);
        using var protectedDelete = await client.DeleteAsync(AssignmentUri(drawn.StageId, "S1", occupant));
        protectedDelete.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(protectedDelete)).Should().Be(ApplicationErrorCodes.AppliedDrawSlotPlacementProtected);

        var placed = await CreateSwissAsync(client, "Played", 4, 2, 5);
        await AffectAsync(client, placed.StageId, placed.EntryIds);
        await PlaceAllAsync(client, placed.StageId, [.. placed.EntryIds.Take(4)]);
        (await HostStageHttpHelpers.PostPrepareAsync(client, placed.StageId)).EnsureSuccessStatusCode();
        (await MaterializeAsync(client, placed.StageId, planEntireRound: true)).EnsureSuccessStatusCode();
        using var conflict = await AssignAsync(client, placed.StageId, "S1", placed.EntryIds[4], placed.EntryIds[0]);
        conflict.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(conflict)).Should().Be(ApplicationErrorCodes.StructureNotMutable);
        using var conflictDelete = await client.DeleteAsync(AssignmentUri(placed.StageId, "S1", placed.EntryIds[0]));
        conflictDelete.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(conflictDelete)).Should().Be(ApplicationErrorCodes.StructureNotMutable);

        (await HostStageHttpHelpers.PostStartAsync(client, placed.StageId)).EnsureSuccessStatusCode();
        using var runningPut = await AssignAsync(client, placed.StageId, "S2", placed.EntryIds[4], placed.EntryIds[1]);
        runningPut.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(runningPut)).Should().Be(ApplicationErrorCodes.StructureNotMutable);
        using var runningDelete = await client.DeleteAsync(AssignmentUri(placed.StageId, "S2", placed.EntryIds[1]));
        runningDelete.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(runningDelete)).Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [IntegrationFact]
    public async Task A_non_root_swiss_phase_accepts_manual_placement_and_a_slot_drawAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "NonRoot");
        var entries = await AddEntriesAsync(client, competitionId, 4);
        (await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Championship),
            HostJson.Options)).EnsureSuccessStatusCode();
        using var added = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/stages",
            new AddCompetitionStageRequest(StructureFormatKind.Swiss, "Swiss", SwissRoundCount: 2, SwissTeamCount: 4),
            HostJson.Options);
        added.EnsureSuccessStatusCode();
        var stageId = (await added.Content.ReadFromJsonAsync<AddCompetitionStageResponse>(HostJson.Options))!.StageId;
        await AffectAsync(client, stageId, entries);
        (await client.PutAsJsonAsync(
            DrawRulesUri(stageId),
            new ReplaceStageDrawRulesRequest(false, DrawMode.Random),
            HostJson.Options)).EnsureSuccessStatusCode();
        (await AssignAsync(client, stageId, "S1", entries[0], null)).EnsureSuccessStatusCode();
        await CreateAndApplyPartialAsync(client, stageId);
        var schematic = await ReadSchematicAsync(client, stageId);
        schematic.Cases.Should().HaveCount(4);
        schematic.Cases.Should().AllSatisfy(item => item.FeedOrigin.Should().NotBeNull());
        schematic.Cases.Should().AllSatisfy(item => item.Entry.Should().NotBeNull());
    }

    [IntegrationFact]
    public async Task Draw_rules_are_required_and_only_one_non_cancelled_draw_existsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreateSwissAsync(client, "Rules", 4, 2, 4);
        await AffectAsync(client, seed.StageId, seed.EntryIds);

        using var missing = await client.PostAsJsonAsync(DrawsUri(seed.StageId), new CreateDrawRequest(DrawResolutionKind.Slot), HostJson.Options);
        missing.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(missing)).Should().Be(ApplicationErrorCodes.DrawRulesRequired);

        (await client.PutAsJsonAsync(
            DrawRulesUri(seed.StageId),
            new ReplaceStageDrawRulesRequest(false, DrawMode.Random),
            HostJson.Options)).EnsureSuccessStatusCode();
        var stage = await ReloadAsync(factory, seed.StageId);
        stage.Regulation.DrawRules!.Mode.Should().Be(DrawMode.Random);
        stage.Regulation.DrawRules.PotRules.Should().BeNull();

        (await client.PostAsJsonAsync(DrawsUri(seed.StageId), new CreateDrawRequest(DrawResolutionKind.Slot), HostJson.Options)).EnsureSuccessStatusCode();
        using var second = await client.PostAsJsonAsync(DrawsUri(seed.StageId), new CreateDrawRequest(DrawResolutionKind.Slot), HostJson.Options);
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(second)).Should().Be(StageErrorCodes.NonCancelledDrawAlreadyExists);

        var running = await CreatePlacedReadyAsync(client, "RunningDraw", 4);
        (await MaterializeAsync(client, running.StageId, planEntireRound: true)).EnsureSuccessStatusCode();
        (await HostStageHttpHelpers.PostStartAsync(client, running.StageId)).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync(
                DrawRulesUri(running.StageId),
                new ReplaceStageDrawRulesRequest(false, DrawMode.Random),
                HostJson.Options)).StatusCode
            .Should().Be(HttpStatusCode.Conflict);
        using var runningDraw = await client.PostAsJsonAsync(DrawsUri(running.StageId), new CreateDrawRequest(DrawResolutionKind.Slot), HostJson.Options);
        runningDraw.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(runningDraw)).Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [IntegrationFact]
    public async Task A_slot_draw_fills_every_free_case_including_the_exempt_caseAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var even = await CreateSwissAsync(client, "Draw8", 8, 2, 8);
        await AffectAsync(client, even.StageId, even.EntryIds);
        await DrawFillAsync(client, even.StageId);
        (await ReloadAsync(factory, even.StageId)).Slots.Should().AllSatisfy(slot => slot.EntryId.Should().NotBeNull());

        var odd = await CreateSwissAsync(client, "Draw5", 5, 2, 5);
        await AffectAsync(client, odd.StageId, odd.EntryIds);
        await DrawFillAsync(client, odd.StageId);
        (await ReloadAsync(factory, odd.StageId)).FindSlot("S5")!.EntryId.Should().NotBeNull();
    }

    [IntegrationFact]
    public async Task Partial_draw_keeps_manual_cases_and_refuses_an_unbalanced_poolAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreateSwissAsync(client, "Partial", 4, 2, 4);
        await AffectAsync(client, seed.StageId, seed.EntryIds);
        (await client.PutAsJsonAsync(
            DrawRulesUri(seed.StageId),
            new ReplaceStageDrawRulesRequest(false, DrawMode.Random),
            HostJson.Options)).EnsureSuccessStatusCode();
        (await AssignAsync(client, seed.StageId, "S1", seed.EntryIds[0], null)).EnsureSuccessStatusCode();
        (await AssignAsync(client, seed.StageId, "S2", seed.EntryIds[1], null)).EnsureSuccessStatusCode();
        await CreateAndApplyPartialAsync(client, seed.StageId);
        var filled = await ReloadAsync(factory, seed.StageId);
        filled.FindSlot("S1")!.EntryId.Should().Be(new EntryId(seed.EntryIds[0]));
        filled.FindSlot("S2")!.EntryId.Should().Be(new EntryId(seed.EntryIds[1]));
        filled.Slots.Should().AllSatisfy(slot => slot.EntryId.Should().NotBeNull());

        var full = await CreateSwissAsync(client, "NoFree", 2, 2, 2);
        await AffectAsync(client, full.StageId, full.EntryIds);
        (await client.PutAsJsonAsync(
            DrawRulesUri(full.StageId),
            new ReplaceStageDrawRulesRequest(false, DrawMode.Random),
            HostJson.Options)).EnsureSuccessStatusCode();
        await PlaceAllAsync(client, full.StageId, full.EntryIds);
        using var noFree = await PartialInputsAsync(client, full.StageId);
        noFree.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(noFree)).Should().Be(ApplicationErrorCodes.DrawNoFreeSlot);

        var shortPool = await CreateSwissAsync(client, "Short", 4, 2, 2);
        await AffectAsync(client, shortPool.StageId, shortPool.EntryIds);
        (await client.PutAsJsonAsync(
            DrawRulesUri(shortPool.StageId),
            new ReplaceStageDrawRulesRequest(false, DrawMode.Random),
            HostJson.Options)).EnsureSuccessStatusCode();
        using var notEnough = await PartialInputsAsync(client, shortPool.StageId);
        notEnough.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(notEnough)).Should().Be(ApplicationErrorCodes.DrawNotEnoughTeams);

        var extra = await CreateSwissAsync(client, "Extra", 2, 2, 3);
        await AffectAsync(client, extra.StageId, extra.EntryIds);
        (await client.PutAsJsonAsync(
            DrawRulesUri(extra.StageId),
            new ReplaceStageDrawRulesRequest(false, DrawMode.Random),
            HostJson.Options)).EnsureSuccessStatusCode();
        using var tooMany = await PartialInputsAsync(client, extra.StageId);
        tooMany.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(tooMany)).Should().Be(ApplicationErrorCodes.DrawTooManyTeams);
    }

    [IntegrationFact]
    public async Task Rerun_replaces_the_draft_and_publish_apply_redo_cancel_release_follow_the_cupAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreateSwissAsync(client, "Cycle", 4, 2, 4);
        await AffectAsync(client, seed.StageId, seed.EntryIds);
        (await client.PutAsJsonAsync(
            DrawRulesUri(seed.StageId),
            new ReplaceStageDrawRulesRequest(false, DrawMode.Random),
            HostJson.Options)).EnsureSuccessStatusCode();
        var drawId = await CreateDrawAsync(client, seed.StageId, null);
        (await client.PostAsync(InputsUri(seed.StageId, drawId), null)).EnsureSuccessStatusCode();
        (await client.PostAsync(GenerateUri(seed.StageId, drawId), null)).EnsureSuccessStatusCode();
        (await client.PostAsync(GenerateUri(seed.StageId, drawId), null)).EnsureSuccessStatusCode();
        await ReloadAsync(factory, seed.StageId);
        var afterRerunDraws = await factory.LoadDrawsAsync(seed.StageId);
        afterRerunDraws.Draws.Should().ContainSingle().Which.Id.Value.Should().Be(drawId);
        afterRerunDraws.Draws.Single().Status.Should().Be(DrawStatus.Draft);

        (await client.PostAsync(PublishAndApplyUri(seed.StageId, drawId), null)).EnsureSuccessStatusCode();
        (await ReloadAsync(factory, seed.StageId)).Slots
            .Should().OnlyContain(slot => slot.ResolutionProvenanceKind == ResolutionProvenanceKind.Draw);

        using var redo = await client.PostAsync(RedoUri(seed.StageId, drawId), null);
        redo.EnsureSuccessStatusCode();
        await ReloadAsync(factory, seed.StageId);
        var afterRedoDraws = await factory.LoadDrawsAsync(seed.StageId);
        afterRedoDraws.Draws.Should().Contain(draw => draw.Status == DrawStatus.Cancelled);
        afterRedoDraws.Draws.Should().Contain(draw => draw.Status == DrawStatus.Draft);

        var again = await CreateSwissAsync(client, "Cancel", 4, 2, 4);
        await AffectAsync(client, again.StageId, again.EntryIds);
        await DrawFillAsync(client, again.StageId);
        var appliedId = (await factory.LoadDrawsAsync(again.StageId)).Draws.Single().Id.Value;
        (await client.PostAsync($"/api/stages/{again.StageId}/draws/{appliedId}/cancel", null)).EnsureSuccessStatusCode();
        (await ReloadAsync(factory, again.StageId)).Slots.Should()
            .AllSatisfy(slot => slot.EntryId.Should().NotBeNull());
        using var release = await client.PostAsync(
            $"/api/stages/{again.StageId}/draws/{appliedId}/release-aligned-placements",
            null);
        release.EnsureSuccessStatusCode();
        var released = await release.Content.ReadFromJsonAsync<ReleaseDrawAlignedPlacementsDto>(HostJson.Options);
        released!.ReleasedCount.Should().BeGreaterThan(0);
        (await ReloadAsync(factory, again.StageId)).Slots.Should().AllSatisfy(slot => slot.EntryId.Should().BeNull());
    }

    [IntegrationFact]
    public async Task A_published_draw_blocks_materialization_when_the_pool_diverges_and_a_draft_does_notAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var published = await CreateSwissAsync(client, "Obsolete", 4, 2, 4);
        await AffectAsync(client, published.StageId, published.EntryIds);
        (await client.PutAsJsonAsync(
            DrawRulesUri(published.StageId),
            new ReplaceStageDrawRulesRequest(false, DrawMode.Random),
            HostJson.Options)).EnsureSuccessStatusCode();
        var drawId = await CreateDrawAsync(client, published.StageId, null);
        (await client.PostAsync(InputsUri(published.StageId, drawId), null)).EnsureSuccessStatusCode();
        (await client.PostAsync(GenerateUri(published.StageId, drawId), null)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/stages/{published.StageId}/draws/{drawId}/publish", null)).EnsureSuccessStatusCode();
        (await HostStageHttpHelpers.PostPrepareAsync(client, published.StageId)).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync(
            AffectationUri(published.StageId),
            new ReplaceStageManualEntriesRequest([.. published.EntryIds.Take(3)], published.EntryIds),
            HostJson.Options)).EnsureSuccessStatusCode();
        using var materialize = await MaterializeAsync(client, published.StageId, planEntireRound: true);
        materialize.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(materialize)).Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);

        var draft = await CreateSwissAsync(client, "DraftDraw", 4, 2, 4);
        await AffectAsync(client, draft.StageId, draft.EntryIds);
        (await client.PutAsJsonAsync(
            DrawRulesUri(draft.StageId),
            new ReplaceStageDrawRulesRequest(false, DrawMode.Random),
            HostJson.Options)).EnsureSuccessStatusCode();
        var draftId = await CreateDrawAsync(client, draft.StageId, null);
        (await client.PostAsync(InputsUri(draft.StageId, draftId), null)).EnsureSuccessStatusCode();
        (await client.PostAsync(GenerateUri(draft.StageId, draftId), null)).EnsureSuccessStatusCode();
        await PlaceAllAsync(client, draft.StageId, draft.EntryIds);
        (await HostStageHttpHelpers.PostPrepareAsync(client, draft.StageId)).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync(
            AffectationUri(draft.StageId),
            new ReplaceStageManualEntriesRequest([.. draft.EntryIds.Take(3)], draft.EntryIds),
            HostJson.Options)).EnsureSuccessStatusCode();
        using var draftMaterialize = await MaterializeAsync(client, draft.StageId, planEntireRound: true);
        (await HostProblemDetails.ReadCodeAsync(draftMaterialize)).Should().NotBe(ApplicationErrorCodes.DrawObsoleteForConsumption);
    }

    [IntegrationFact]
    public async Task Materialize_creates_round_one_from_cases_and_records_the_byeAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreatePlacedReadyAsync(client, "Materialize", 4);

        using var missing = await client.PostAsJsonAsync(
            MaterializeUri(seed.StageId),
            new MaterializeCupFromOccupiedSlotsRequest(),
            HostJson.Options);
        missing.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HostProblemDetails.ReadCodeAsync(missing)).Should().Be(ApplicationErrorCodes.CupRoundPlanSelectionRequired);

        using var onePair = await MaterializeAsync(client, seed.StageId, ["P1"]);
        onePair.EnsureSuccessStatusCode();
        var first = await onePair.Content.ReadFromJsonAsync<MaterializeMatchesResponse>(HostJson.Options);
        first!.CreatedCount.Should().Be(1);
        first.AlreadyComplete.Should().BeFalse();

        using var rest = await MaterializeAsync(client, seed.StageId, planEntireRound: true);
        rest.EnsureSuccessStatusCode();
        (await rest.Content.ReadFromJsonAsync<MaterializeMatchesResponse>(HostJson.Options))!.CreatedCount.Should()
            .Be(1);

        using var replay = await MaterializeAsync(client, seed.StageId, planEntireRound: true);
        replay.EnsureSuccessStatusCode();
        var again = await replay.Content.ReadFromJsonAsync<MaterializeMatchesResponse>(HostJson.Options);
        again!.AlreadyComplete.Should().BeTrue();
        again.CreatedCount.Should().Be(0);

        var stage = await ReloadAsync(factory, seed.StageId);
        var pairFixture = stage.FindFixtureByBracketPairKey("P1");
        pairFixture.Should().NotBeNull();
        pairFixture.SlotAKey.Should().Be("S1");
        var homeMatchId = pairFixture.MatchIds.Single();
        var matches = await ListMatchesAsync(factory, seed.StageId);
        matches.Should().HaveCount(2);
        matches.Single(match => match.Id.Equals(homeMatchId)).HomeEntryId
            .Should().Be(stage.FindSlot("S1")!.EntryId);
        stage.Matchdays.Should().ContainSingle().Which.Number.Should().Be(1);

        var odd = await CreatePlacedReadyAsync(client, "Bye", 5);
        (await MaterializeAsync(client, odd.StageId, planEntireRound: true)).EnsureSuccessStatusCode();
        var oddStage = await ReloadAsync(factory, odd.StageId);
        oddStage.SwissByeHistory.Should().ContainSingle().Which.RoundIndex.Should().Be(1);
        oddStage.SwissByeHistory.Single().EntryId.Should().Be(oddStage.FindSlot("S5")!.EntryId);
        oddStage.FindFixtureByBracketPairKey("P1")!.SlotAKey.Should().Be("S1");

        var empty = await CreateSwissAsync(client, "EmptyCase", 4, 2, 4);
        await AffectAsync(client, empty.StageId, empty.EntryIds);
        (await AssignAsync(client, empty.StageId, "S1", empty.EntryIds[0], null)).EnsureSuccessStatusCode();
        (await HostStageHttpHelpers.PostPrepareAsync(client, empty.StageId)).EnsureSuccessStatusCode();
        using var refused = await MaterializeAsync(client, empty.StageId, ["P1"]);
        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(refused)).Should().Be(ApplicationErrorCodes.SwissPairIncomplete);

        var draft = await CreateSwissAsync(client, "DraftMat", 4, 2, 4);
        await AffectAsync(client, draft.StageId, draft.EntryIds);
        await PlaceAllAsync(client, draft.StageId, draft.EntryIds);
        using var notReady = await MaterializeAsync(client, draft.StageId, planEntireRound: true);
        notReady.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(notReady)).Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [IntegrationFact]
    public async Task Partial_materialize_still_allows_filling_the_open_pair_then_startAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreateSwissAsync(client, "PartialFill", 4, 2, 4);
        await AffectAsync(client, seed.StageId, seed.EntryIds);
        (await AssignAsync(client, seed.StageId, "S1", seed.EntryIds[0], null)).EnsureSuccessStatusCode();
        (await AssignAsync(client, seed.StageId, "S2", seed.EntryIds[1], null)).EnsureSuccessStatusCode();
        (await HostStageHttpHelpers.PostPrepareAsync(client, seed.StageId)).EnsureSuccessStatusCode();
        (await MaterializeAsync(client, seed.StageId, ["P1"])).EnsureSuccessStatusCode();

        (await AssignAsync(client, seed.StageId, "S3", seed.EntryIds[2], null)).EnsureSuccessStatusCode();
        (await AssignAsync(client, seed.StageId, "S4", seed.EntryIds[3], null)).EnsureSuccessStatusCode();
        using var rest = await MaterializeAsync(client, seed.StageId, ["P2"]);
        rest.EnsureSuccessStatusCode();
        (await rest.Content.ReadFromJsonAsync<MaterializeMatchesResponse>(HostJson.Options))!.CreatedCount.Should()
            .Be(1);
        (await HostStageHttpHelpers.PostStartAsync(client, seed.StageId)).StatusCode.Should()
            .Be(HttpStatusCode.NoContent);
    }

    [IntegrationFact]
    public async Task Filling_the_orphan_after_the_pairs_records_the_bye_and_allows_startAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreateSwissAsync(client, "ByeLast", 5, 2, 5);
        await AffectAsync(client, seed.StageId, seed.EntryIds);
        for (var index = 0; index < 4; index++)
        {
            (await AssignAsync(client, seed.StageId, $"S{index + 1}", seed.EntryIds[index], null))
                .EnsureSuccessStatusCode();
        }

        (await HostStageHttpHelpers.PostPrepareAsync(client, seed.StageId)).EnsureSuccessStatusCode();
        (await MaterializeAsync(client, seed.StageId, planEntireRound: true)).EnsureSuccessStatusCode();
        (await ReloadAsync(factory, seed.StageId)).SwissByeHistory.Should().BeEmpty();

        (await AssignAsync(client, seed.StageId, "S5", seed.EntryIds[4], null)).EnsureSuccessStatusCode();
        var stage = await ReloadAsync(factory, seed.StageId);
        stage.SwissByeHistory.Should().ContainSingle().Which.EntryId.Value.Should().Be(seed.EntryIds[4]);
        (await HostStageHttpHelpers.PostStartAsync(client, seed.StageId)).StatusCode.Should()
            .Be(HttpStatusCode.NoContent);
    }

    [IntegrationFact]
    public async Task Start_names_the_empty_case_then_requires_matches_then_succeedsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var empty = await CreateSwissAsync(client, "StartEmpty", 4, 2, 4);
        await AffectAsync(client, empty.StageId, empty.EntryIds);
        (await HostStageHttpHelpers.PostPrepareAsync(client, empty.StageId)).EnsureSuccessStatusCode();
        using var blocked = await HostStageHttpHelpers.PostStartAsync(client, empty.StageId);
        blocked.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var blockedProblem = await ReadProblemAsync(blocked);
        HostProblemDetails.ReadExtension(blockedProblem, "code").Should().Be(ApplicationErrorCodes.StartBlockedIncompleteEntryRound);
        blockedProblem.Detail.Should().Contain("S1");

        var unmaterialized = await CreatePlacedReadyAsync(client, "StartOpen", 4);
        using var open = await HostStageHttpHelpers.PostStartAsync(client, unmaterialized.StageId);
        open.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(open)).Should().Be(ApplicationErrorCodes.StartBlockedUnmaterialized);

        (await MaterializeAsync(client, unmaterialized.StageId, planEntireRound: true)).EnsureSuccessStatusCode();
        (await HostStageHttpHelpers.PostStartAsync(client, unmaterialized.StageId)).StatusCode
            .Should().Be(HttpStatusCode.NoContent);
    }

    [IntegrationFact]
    public async Task Round_one_generation_is_refused_and_round_two_still_generatesAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreatePlacedReadyAsync(client, "Contract", 4);
        var french = await File.ReadAllTextAsync(RepoFile("src/PlayUp/web/src/i18n/locales/fr/errors.json"));
        var english = await File.ReadAllTextAsync(RepoFile("src/PlayUp/web/src/i18n/locales/en/errors.json"));
        french.Should()
            .Contain(
                "Placez les équipes dans les cases de la phase, puis créez les matchs du tour 1 (création des matchs depuis les cases).");
        english.Should()
            .Contain(
                "Place the teams in the phase cases, then create the round 1 matches (create the matches from the cases).");
        french.Should().Contain("Annuler le démarrage");

        using var generate = await client.PostAsync(GenerateUri(seed.StageId), null);
        generate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var generateProblem = await ReadProblemAsync(generate);
        HostProblemDetails.ReadExtension(generateProblem, "code").Should().Be(ApplicationErrorCodes.SwissRoundOneRequiresCaseMaterialization);
        generateProblem.Detail.Should().Contain("materialize-from-slots");

        using var preview = await client.GetAsync($"/api/stages/{seed.StageId}/swiss/next-round-preview");
        preview.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await preview.Content.ReadFromJsonAsync<SwissNextRoundPreviewDto>(HostJson.Options);
        body!.Ready.Should().BeFalse();
        body.BlockerCodes.Should().Contain(ApplicationErrorCodes.SwissRoundOneRequiresCaseMaterialization);
        body.Pairs.Should().BeEmpty();
        body.PreviewFingerprint.Should().BeNull();

        (await MaterializeAsync(client, seed.StageId, planEntireRound: true)).EnsureSuccessStatusCode();
        (await HostStageHttpHelpers.PostStartAsync(client, seed.StageId)).EnsureSuccessStatusCode();
        await FinishRoundOneAsync(factory, seed.StageId);
        using var roundTwo = await client.PostAsync(GenerateUri(seed.StageId), null);
        roundTwo.StatusCode.Should().Be(HttpStatusCode.OK);
        var generated = await roundTwo.Content.ReadFromJsonAsync<GenerateNextRoundResponse>(HostJson.Options);
        generated!.RoundIndex.Should().Be(2);
        generated.CreatedCount.Should().BeGreaterThan(0);

        using var previewTwo = await client.GetAsync($"/api/stages/{seed.StageId}/swiss/next-round-preview");
        previewTwo.StatusCode.Should().Be(HttpStatusCode.OK);
        var next = await previewTwo.Content.ReadFromJsonAsync<SwissNextRoundPreviewDto>(HostJson.Options);
        next!.NextRoundIndex.Should().Be(3);
        next.BlockerCodes.Should().NotContain(ApplicationErrorCodes.SwissRoundOneRequiresCaseMaterialization);
    }

    [IntegrationFact]
    public async Task Removing_round_one_keeps_cases_drops_the_bye_and_refuses_a_running_phaseAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var odd = await CreatePlacedReadyAsync(client, "Remove", 5);
        (await MaterializeAsync(client, odd.StageId, planEntireRound: true)).EnsureSuccessStatusCode();
        var before = await ReloadAsync(factory, odd.StageId);
        var originalBye = before.SwissByeHistory.Single().EntryId.Value;
        var moved = before.FindSlot("S1")!.EntryId!.Value.Value;

        using var removed = await client.PostAsync($"/api/stages/{odd.StageId}/matches/dematerialize", null);
        removed.EnsureSuccessStatusCode();
        var removal = await removed.Content.ReadFromJsonAsync<DematerializePhaseResponse>(HostJson.Options);
        removal!.RemovedRoundNumber.Should().Be(1);
        var cleared = await ReloadAsync(factory, odd.StageId);
        cleared.Matchdays.Should().BeEmpty();
        cleared.SwissByeHistory.Should().BeEmpty();
        cleared.Slots.Should().AllSatisfy(slot => slot.EntryId.Should().NotBeNull());

        (await client.DeleteAsync(AssignmentUri(odd.StageId, "S5", originalBye))).EnsureSuccessStatusCode();
        (await client.DeleteAsync(AssignmentUri(odd.StageId, "S1", moved))).EnsureSuccessStatusCode();
        (await AssignAsync(client, odd.StageId, "S5", moved, null)).EnsureSuccessStatusCode();
        (await AssignAsync(client, odd.StageId, "S1", originalBye, null)).EnsureSuccessStatusCode();
        (await MaterializeAsync(client, odd.StageId, planEntireRound: true)).EnsureSuccessStatusCode();
        var rewritten = await ReloadAsync(factory, odd.StageId);
        rewritten.SwissByeHistory.Should().ContainSingle().Which.EntryId.Value.Should().Be(moved);
        rewritten.Matchdays.Should().ContainSingle();

        (await HostStageHttpHelpers.PostStartAsync(client, odd.StageId)).EnsureSuccessStatusCode();
        using var running = await client.PostAsync($"/api/stages/{odd.StageId}/matches/dematerialize", null);
        running.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var runningProblem = await ReadProblemAsync(running);
        HostProblemDetails.ReadExtension(runningProblem, "code").Should().Be(ApplicationErrorCodes.SwissRoundOneRemovalBlockedRunning);
        runningProblem.Detail.Should().Contain("Cancel the start");
        (await ReloadAsync(factory, odd.StageId)).Matchdays.Should().NotBeEmpty();
    }

    [IntegrationFact]
    public async Task Forfeit_of_a_ready_round_one_keeps_the_case_and_allows_start_in_swiss_and_cupAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var swiss = await CreatePlacedReadyAsync(client, "ForfeitSwiss", 4);
        (await MaterializeAsync(client, swiss.StageId, planEntireRound: true)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/competitions/{swiss.CompetitionId}/prepare", null)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/competitions/{swiss.CompetitionId}/start", null)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/competitions/{swiss.CompetitionId}/entries/{swiss.EntryIds[0]}/withdraw", null))
            .EnsureSuccessStatusCode();
        (await ReloadAsync(factory, swiss.StageId)).FindSlot("S1")!.EntryId!.Value.Value.Should().Be(swiss.EntryIds[0]);
        (await HostStageHttpHelpers.PostStartAsync(client, swiss.StageId)).StatusCode.Should()
            .Be(HttpStatusCode.NoContent);

        var competitionId = await CreateCompetitionAsync(client, "ForfeitCup");
        var entries = await AddEntriesAsync(client, competitionId, 2);
        using var structure = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Cup, BracketSize: 2),
            HostJson.Options);
        structure.EnsureSuccessStatusCode();
        var stageId = (await structure.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Format.PrimaryStageId!.Value;
        await AffectAsync(client, stageId, entries);
        await PlaceAllAsync(client, stageId, entries);
        (await HostStageHttpHelpers.PostPrepareAsync(client, stageId)).EnsureSuccessStatusCode();
        (await MaterializeAsync(client, stageId, planEntireRound: true)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/competitions/{competitionId}/prepare", null)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/competitions/{competitionId}/start", null)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/competitions/{competitionId}/entries/{entries[0]}/withdraw", null))
            .EnsureSuccessStatusCode();
        (await ReloadAsync(factory, stageId)).FindSlot("S1")!.EntryId!.Value.Value.Should().Be(entries[0]);
        (await HostStageHttpHelpers.PostStartAsync(client, stageId)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [IntegrationFact]
    public async Task Deleting_a_composed_team_or_the_bye_from_a_ready_swiss_changes_nothingAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreatePlacedReadyAsync(client, "Delete", 7);
        (await MaterializeAsync(client, seed.StageId, planEntireRound: true)).EnsureSuccessStatusCode();
        var before = await ReloadAsync(factory, seed.StageId);
        var bye = before.SwissByeHistory.Single().EntryId.Value;

        using var deletePlaced = await client.PostAsync(
            $"/api/competitions/{seed.CompetitionId}/entries/{seed.EntryIds[0]}/delete",
            null);
        deletePlaced.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(deletePlaced)).Should().Be(StageErrorCodes.StructureLocked);
        (await ReloadAsync(factory, seed.StageId)).FindSlot("S1")!.EntryId.Should().NotBeNull();

        using var deleteBye = await client.PostAsync(
            $"/api/competitions/{seed.CompetitionId}/entries/{bye}/delete",
            null);
        deleteBye.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(deleteBye)).Should().Be(StageErrorCodes.StructureLocked);
        var after = await ReloadAsync(factory, seed.StageId);
        after.SwissByeHistory.Should().ContainSingle().Which.EntryId.Value.Should().Be(bye);
        after.FindSlot("S7")!.EntryId!.Value.Value.Should().Be(bye);
        after.Matchdays.Should().ContainSingle();
    }

    [IntegrationFact]
    public async Task Hub_allows_slot_draw_launch_and_projects_draw_actions_through_the_cycleAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreateSwissAsync(client, "DrawHub", 8, 3, 8);
        await AffectAsync(client, seed.StageId, seed.EntryIds);
        (await client.PutAsJsonAsync(
            DrawRulesUri(seed.StageId),
            new ReplaceStageDrawRulesRequest(false, DrawMode.Random),
            HostJson.Options)).EnsureSuccessStatusCode();

        var hub = HubFor(await GetStructureAsync(client, seed.CompetitionId), seed.StageId);
        hub.DrawCreateLaunch.Allowed.Should().BeTrue();
        hub.DrawCreateLaunch.BlockReasonCode.Should().BeNull();
        hub.DrawExecutionBadge.Should().Be(StructureDrawExecutionBadge.ToLaunch);

        var drawId = await CreateDrawAsync(client, seed.StageId, null);
        (await client.PostAsync(InputsUri(seed.StageId, drawId), null)).EnsureSuccessStatusCode();

        var afterInputs = await GetStageOverviewAsync(client, seed.StageId);
        afterInputs.Draws.Single(draw => draw.Id == drawId).Actions!.Cancel.State
            .Should().Be(StageDrawActionState.Available);

        (await client.PostAsync(GenerateUri(seed.StageId, drawId), null)).EnsureSuccessStatusCode();

        var afterGenerate = await GetStageOverviewAsync(client, seed.StageId);
        var activeDraw = afterGenerate.Draws.Single(draw => draw.Id == drawId);
        activeDraw.Actions!.PublishAndApply.State.Should().Be(StageDrawActionState.Available);
        activeDraw.Actions.Cancel.State.Should().Be(StageDrawActionState.Available);
        activeDraw.Actions.Apply.State.Should().Be(StageDrawActionState.Blocked);

        using var redo = await client.PostAsync(RedoUri(seed.StageId, drawId), null);
        redo.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(redo)).Should().Be(ApplicationErrorCodes.DrawRedoRequiresApplied);

        (await client.PostAsync(PublishAndApplyUri(seed.StageId, drawId), null)).EnsureSuccessStatusCode();

        HubFor(await GetStructureAsync(client, seed.CompetitionId), seed.StageId).DrawExecutionBadge.Should()
            .Be(StructureDrawExecutionBadge.Applied);

        var afterApply = await GetStageOverviewAsync(client, seed.StageId);
        afterApply.Draws.Single(draw => draw.Id == drawId).Actions!.Redo.State
            .Should().Be(StageDrawActionState.Available);
    }

    [IntegrationFact]
    public async Task Hub_exposes_slot_placement_actions_for_ready_swiss_including_the_orphan_caseAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreateSwissAsync(client, "PlacementHub", 5, 3, 5);
        await AffectAsync(client, seed.StageId, seed.EntryIds);
        (await HostStageHttpHelpers.PostPrepareAsync(client, seed.StageId)).EnsureSuccessStatusCode();

        var hub = HubFor(await GetStructureAsync(client, seed.CompetitionId), seed.StageId);
        hub.Actions.Should().Contain(StructureViewAssembler.ActionAssignEntryToSlot);
        hub.Actions.Should().Contain(StructureViewAssembler.ActionClearSlotAssignment);
        hub.SlotCount.Should().Be(5);

        (await AssignAsync(client, seed.StageId, "S5", seed.EntryIds[4], null)).EnsureSuccessStatusCode();
        (await ReloadAsync(factory, seed.StageId)).FindSlot("S5")!.EntryId.Should().NotBeNull();
    }

    [IntegrationFact]
    public async Task Hub_exposes_match_production_presentation_for_ready_swiss_round_oneAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreatePlacedReadyAsync(client, "MatchProdHub", 8);

        var hub = HubFor(await GetStructureAsync(client, seed.CompetitionId), seed.StageId);
        hub.MatchProductionPresentation.Should().NotBeNull();
        var presentation = hub.MatchProductionPresentation!;
        presentation.ProductionVisible.Should().BeTrue();
        presentation.Materialize.CommandCode.Should().Be(OverviewAssembler.ActionMaterializeFromOccupiedSlots);
        presentation.Materialize.Visible.Should().BeTrue();
        presentation.Materialize.Enabled.Should().BeTrue();
        hub.Materialize.Should().NotBeNull();
        hub.Materialize!.CommandCode.Should().Be(OverviewAssembler.ActionMaterializeFromOccupiedSlots);
    }

    [IntegrationFact]
    public async Task Hub_schematic_occupied_place_count_tracks_swiss_slot_placement_and_drawAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreateSwissAsync(client, "OccupancyHub", 8, 3, 8);
        await AffectAsync(client, seed.StageId, seed.EntryIds);

        HubFor(await GetStructureAsync(client, seed.CompetitionId), seed.StageId).SchematicOccupiedPlaceCount
            .Should().Be(0);

        await PlaceAllAsync(client, seed.StageId, seed.EntryIds);
        HubFor(await GetStructureAsync(client, seed.CompetitionId), seed.StageId).SchematicOccupiedPlaceCount
            .Should().Be(8);

        await DrawFillAsync(client, seed.StageId);
        HubFor(await GetStructureAsync(client, seed.CompetitionId), seed.StageId).SchematicOccupiedPlaceCount
            .Should().Be(8);
    }

    [IntegrationFact]
    public async Task Manual_placement_without_a_draw_creates_the_matches_and_an_extra_entry_has_no_caseAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var seed = await CreatePlacedReadyAsync(client, "Parity", 8);
        (await factory.LoadDrawsAsync(seed.StageId)).Draws.Should().BeEmpty();
        (await MaterializeAsync(client, seed.StageId, planEntireRound: true)).EnsureSuccessStatusCode();
        var stage = await ReloadAsync(factory, seed.StageId);
        stage.Matchdays.Should().ContainSingle();
        stage.BracketPairs.Should().HaveCount(4);
        (await ListMatchesAsync(factory, seed.StageId)).Should().HaveCount(4);

        using var extra = await client.PostAsJsonAsync(
            $"/api/competitions/{seed.CompetitionId}/entries",
            new AddEntryRequest("Ninth"),
            HostJson.Options);
        extra.EnsureSuccessStatusCode();
        var after = await ReloadAsync(factory, seed.StageId);
        after.Slots.Should().HaveCount(8);
        after.BracketPairs.Should().HaveCount(4);
        after.Slots.Select(slot => slot.EntryId!.Value.Value).Should().NotContain(
            (await extra.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options))!
            .Participants.Entries.Single(entry => entry.DisplayName == "Ninth").EntryId);
    }

    private static async Task<SwissSeed> CreateSwissAsync(
        HttpClient client,
        string name,
        int teamCount,
        int roundCount,
        int entryCount)
    {
        var competitionId = await CreateCompetitionAsync(client, name);
        var entries = await AddEntriesAsync(client, competitionId, entryCount);
        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Swiss, SwissRoundCount: roundCount, SwissTeamCount: teamCount),
            HostJson.Options);
        response.EnsureSuccessStatusCode();
        var stageId = (await response.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Format.PrimaryStageId!.Value;
        return new SwissSeed(competitionId, stageId, entries);
    }

    private static async Task<SwissSeed> CreatePlacedReadyAsync(HttpClient client, string name, int teamCount)
    {
        var seed = await CreateSwissAsync(client, name, teamCount, 3, teamCount);
        await AffectAsync(client, seed.StageId, seed.EntryIds);
        await PlaceAllAsync(client, seed.StageId, seed.EntryIds);
        (await HostStageHttpHelpers.PostPrepareAsync(client, seed.StageId)).EnsureSuccessStatusCode();
        return seed;
    }

    private static async Task PlaceAllAsync(HttpClient client, Guid stageId, Guid[] entries)
    {
        for (var index = 0; index < entries.Length; index++)
        {
            (await AssignAsync(client, stageId, $"S{index + 1}", entries[index], null)).EnsureSuccessStatusCode();
        }
    }

    private static async Task DrawFillAsync(HttpClient client, Guid stageId)
    {
        (await client.PutAsJsonAsync(
            DrawRulesUri(stageId),
            new ReplaceStageDrawRulesRequest(false, DrawMode.Random),
            HostJson.Options)).EnsureSuccessStatusCode();
        var drawId = await CreateDrawAsync(client, stageId, null);
        (await client.PostAsync(InputsUri(stageId, drawId), null)).EnsureSuccessStatusCode();
        (await client.PostAsync(GenerateUri(stageId, drawId), null)).EnsureSuccessStatusCode();
        (await client.PostAsync(PublishAndApplyUri(stageId, drawId), null)).EnsureSuccessStatusCode();
    }

    private static async Task CreateAndApplyPartialAsync(HttpClient client, Guid stageId)
    {
        var drawId = await CreateDrawAsync(client, stageId, DrawInputsIntent.Partial);
        (await client.PostAsJsonAsync(InputsUri(stageId, drawId), new ConfigureDrawInputsRequest(DrawInputsIntent.Partial), HostJson.Options))
            .EnsureSuccessStatusCode();
        (await client.PostAsync(GenerateUri(stageId, drawId), null)).EnsureSuccessStatusCode();
        (await client.PostAsync(PublishAndApplyUri(stageId, drawId), null)).EnsureSuccessStatusCode();
    }

    private static async Task<HttpResponseMessage> PartialInputsAsync(HttpClient client, Guid stageId)
    {
        var drawId = await CreateDrawAsync(client, stageId, DrawInputsIntent.Partial);
        return await client.PostAsJsonAsync(InputsUri(stageId, drawId), new ConfigureDrawInputsRequest(DrawInputsIntent.Partial), HostJson.Options);
    }

    private static async Task<Guid> CreateDrawAsync(HttpClient client, Guid stageId, DrawInputsIntent? intent)
    {
        using var create = await client.PostAsJsonAsync(DrawsUri(stageId), new CreateDrawRequest(DrawResolutionKind.Slot, intent), HostJson.Options);
        create.EnsureSuccessStatusCode();
        return (await create.Content.ReadFromJsonAsync<DrawSummaryDto>(HostJson.Options))!.DrawId;
    }

    private static Task<HttpResponseMessage> AssignAsync(
        HttpClient client,
        Guid stageId,
        string slotKey,
        Guid entryId,
        Guid? expected) =>
        client.PutAsJsonAsync(AssignmentUri(stageId, slotKey), new AssignEntryToSlotRequest(entryId, expected), HostJson.Options);

    private static Task<HttpResponseMessage> MaterializeAsync(
        HttpClient client,
        Guid stageId,
        IReadOnlyList<string>? pairKeys = null,
        bool planEntireRound = false) =>
        client.PostAsJsonAsync(
            MaterializeUri(stageId),
            new MaterializeCupFromOccupiedSlotsRequest(pairKeys, planEntireRound),
            HostJson.Options);

    private static async Task AffectAsync(HttpClient client, Guid stageId, Guid[] entries, Guid[]? current = null) =>
        (await client.PutAsJsonAsync(AffectationUri(stageId), new ReplaceStageManualEntriesRequest(entries, current ?? []), HostJson.Options)).EnsureSuccessStatusCode();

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

    private static async Task<StructureViewDto> GetStructureAsync(HttpClient client, Guid competitionId)
    {
        using var response = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options))!;
    }

    private static StructureStageHubSummaryDto HubFor(StructureViewDto structure, Guid stageId) =>
        structure.Stages.Single(stage => stage.StageId == stageId);

    private static async Task<StageOverviewDto> GetStageOverviewAsync(HttpClient client, Guid stageId)
    {
        using var response = await client.GetAsync($"/api/stages/{stageId}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<StageOverviewDto>(HostJson.Options))!;
    }

    private static async Task<StageSchematicDto> ReadSchematicAsync(HttpClient client, Guid stageId)
    {
        using var response = await client.GetAsync($"/api/stages/{stageId}/schematic");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<StageSchematicDto>(HostJson.Options))!;
    }

    private static async Task<Stage> ReloadAsync(PlayUpWebApplicationFactory factory, Guid stageId)
    {
        using var scope = factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(new StageId(stageId)))!;
    }

    private static async Task<IReadOnlyList<Match>> ListMatchesAsync(PlayUpWebApplicationFactory factory, Guid stageId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
            .ListByStageForUpdateAsync(new StageId(stageId));
    }

    private static async Task FinishRoundOneAsync(PlayUpWebApplicationFactory factory, Guid stageId)
    {
        using var scope = factory.Services.CreateScope();
        var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
            .ListByStageForUpdateAsync(new StageId(stageId));
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        foreach (var match in matches)
        {
            match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), clock);
        }

        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    private static async Task<ProblemDetails> ReadProblemAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options))!;

    private static string RepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException(relative);
    }

    private static Uri AssignmentUri(Guid stageId, string slotKey, Guid? expectedEntryId = null)
    {
        var path = $"/api/stages/{stageId}/slots/{Uri.EscapeDataString(slotKey)}/assignment";
        if (expectedEntryId is { } expected)
        {
            path += $"?expectedEntryId={expected}";
        }

        return new Uri(path, UriKind.Relative);
    }

    private static Uri AffectationUri(Guid stageId) => new($"/api/stages/{stageId}/manual-entries", UriKind.Relative);

    private static Uri DrawRulesUri(Guid stageId) => new($"/api/stages/{stageId}/draw-rules", UriKind.Relative);

    private static Uri DrawsUri(Guid stageId) => new($"/api/stages/{stageId}/draws", UriKind.Relative);

    private static Uri InputsUri(Guid stageId, Guid drawId) =>
        new($"/api/stages/{stageId}/draws/{drawId}/inputs", UriKind.Relative);

    private static Uri GenerateUri(Guid stageId, Guid drawId) =>
        new($"/api/stages/{stageId}/draws/{drawId}/generate", UriKind.Relative);

    private static Uri GenerateUri(Guid stageId) =>
        new($"/api/stages/{stageId}/swiss/generate-next-round", UriKind.Relative);

    private static Uri PublishAndApplyUri(Guid stageId, Guid drawId) =>
        new($"/api/stages/{stageId}/draws/{drawId}/publish-and-apply", UriKind.Relative);

    private static Uri RedoUri(Guid stageId, Guid drawId) =>
        new($"/api/stages/{stageId}/draws/{drawId}/redo", UriKind.Relative);

    private static Uri MaterializeUri(Guid stageId) =>
        new($"/api/stages/{stageId}/matches/materialize-from-slots", UriKind.Relative);

    private static Uri SwissSettingsUri(Guid stageId) =>
        new($"/api/stages/{stageId}/swiss-settings", UriKind.Relative);

    [SuppressMessage("ReSharper", "NotAccessedPositionalProperty.Local", Justification = "Endpoint seed bundle.")]
    private sealed record SwissSeed(Guid CompetitionId, Guid StageId, Guid[] EntryIds);
}
