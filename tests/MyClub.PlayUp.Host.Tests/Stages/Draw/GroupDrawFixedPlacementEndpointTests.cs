// -----------------------------------------------------------------------
// <copyright file="GroupDrawFixedPlacementEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Infrastructure.Persistence.Locking;
using Npgsql;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// Groups draw with occupants kept as fixed placements, and the competition lock around create,
/// inputs, and generate.
/// </summary>
[Collection("host-postgres-4")]
[Trait("Category", "Integration")]
public sealed class GroupDrawFixedPlacementEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 20, 18, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Default_draw_keeps_legal_occupants_and_redo_keeps_themAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsAsync(factory, occupyDifferentPots: true);
        using var client = factory.CreateClient();

        var drawId = await CreateDrawAsync(client, seed.StageId);
        using (var inputs = await client.PostAsJsonAsync(InputsUri(seed.StageId, drawId), new ConfigureDrawInputsRequest(DrawInputsIntent.Default), HostJson.Options))
        {
            inputs.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var generate = await client.PostAsync(GenerateUri(seed.StageId, drawId), content: null))
        {
            generate.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var apply = await client.PostAsync(PublishUri(seed.StageId, drawId), content: null))
        {
            apply.EnsureSuccessStatusCode();
        }

        var applied = await ReloadAsync(factory, seed.StageId);
        applied.Groups[0].EntryIds.Should().BeEquivalentTo(seed.Pinned);
        await AssertSqlInvariantsAsync(seed.StageId, applied: true);

        using var redo = await client.PostAsync(RedoUri(seed.StageId, drawId), content: null);
        redo.StatusCode.Should().Be(HttpStatusCode.OK);
        var afterRedo = await ReloadAsync(factory, seed.StageId);
        var afterRedoDraws = await factory.LoadDrawsAsync(seed.StageId);
        afterRedo.Groups.SelectMany(group => group.EntryIds).Should().Contain(seed.Pinned);
        afterRedoDraws.GetDraw(drawId).Status.Should().Be(DrawStatus.Cancelled);
        afterRedoDraws.Draws.Count(draw => draw.Status != DrawStatus.Cancelled).Should().Be(1);
        await AssertSqlInvariantsAsync(seed.StageId, applied: false);
    }

    [IntegrationFact]
    public async Task Pot_conflict_and_pending_feed_refuse_create_without_a_draftAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var conflict = await SeedGroupsAsync(factory, occupySamePot: true);
        using var client = factory.CreateClient();

        using var refused = await client.PostAsJsonAsync(
            $"/api/stages/{conflict.StageId.Value}/draws",
            new CreateDrawRequest(DrawResolutionKind.Group),
            HostJson.Options);
        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(refused)).Should().Be(ApplicationErrorCodes.DrawFixedPotConflict);
        (await factory.LoadDrawsAsync(conflict.StageId)).Draws.Should().BeEmpty();

        var fed = await SeedGroupsAsync(factory, withPendingFeed: true);
        using var feed = await client.PostAsJsonAsync(
            $"/api/stages/{fed.StageId.Value}/draws",
            new CreateDrawRequest(DrawResolutionKind.Group),
            HostJson.Options);
        feed.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(feed)).Should().Be(ApplicationErrorCodes.DrawGroupSeatsReservedByInboundFeed);
        (await factory.LoadDrawsAsync(fed.StageId)).Draws.Should().BeEmpty();
        await AssertAtMostOneOpenDrawAsync(fed.StageId);
    }

    [IntegrationFact]
    public async Task Occupied_grid_with_rerun_refuses_create_without_a_draftAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsAsync(factory, occupyDifferentPots: true);
        using var client = factory.CreateClient();

        using var refused = await client.PostAsJsonAsync(
            $"/api/stages/{seed.StageId.Value}/draws",
            new CreateDrawRequest(DrawResolutionKind.Group, DrawInputsIntent.Rerun),
            HostJson.Options);

        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(refused)).Should().Be(ApplicationErrorCodes.DrawLaunchGridNotVacant);
        (await factory.LoadDrawsAsync(seed.StageId)).Draws.Should().BeEmpty();
    }

    [IntegrationFact]
    public async Task Applied_groups_materialize_matchesAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsAsync(factory, occupyDifferentPots: true);
        using var client = factory.CreateClient();
        var drawId = await CreateDrawAsync(client, seed.StageId);
        using (var inputs = await client.PostAsJsonAsync(InputsUri(seed.StageId, drawId), new ConfigureDrawInputsRequest(DrawInputsIntent.Default), HostJson.Options))
        {
            inputs.EnsureSuccessStatusCode();
        }

        using (var generate = await client.PostAsync(GenerateUri(seed.StageId, drawId), content: null))
        {
            generate.EnsureSuccessStatusCode();
        }

        using (var apply = await client.PostAsync(PublishUri(seed.StageId, drawId), content: null))
        {
            apply.EnsureSuccessStatusCode();
        }

        var applied = await ReloadAsync(factory, seed.StageId);
        applied.Groups[0].EntryIds.Should().BeEquivalentTo(seed.Pinned);

        using (var prepare = await client.PostAsync($"/api/stages/{seed.StageId.Value}/prepare", content: null))
        {
            prepare.EnsureSuccessStatusCode();
        }

        using var materialize = await client.PostAsync($"/api/stages/{seed.StageId.Value}/matches/materialize", content: null);
        materialize.EnsureSuccessStatusCode();
        var body = await materialize.Content.ReadFromJsonAsync<MaterializeMatchesResponse>(HostJson.Options);
        body!.CreatedCount.Should().BeGreaterThan(0);
    }

    [IntegrationFact]
    public async Task Release_after_cancel_keeps_the_seeded_occupantsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsAsync(factory, occupyDifferentPots: true);
        using var client = factory.CreateClient();
        var drawId = await CreateDrawAsync(client, seed.StageId);
        using (var inputs = await client.PostAsJsonAsync(InputsUri(seed.StageId, drawId), new ConfigureDrawInputsRequest(DrawInputsIntent.Default), HostJson.Options))
        {
            inputs.EnsureSuccessStatusCode();
        }

        using (var generate = await client.PostAsync(GenerateUri(seed.StageId, drawId), content: null))
        {
            generate.EnsureSuccessStatusCode();
        }

        using (var apply = await client.PostAsync(PublishUri(seed.StageId, drawId), content: null))
        {
            apply.EnsureSuccessStatusCode();
        }

        using (var cancel = await client.PostAsync($"/api/stages/{seed.StageId.Value}/draws/{drawId.Value}/cancel", content: null))
        {
            cancel.EnsureSuccessStatusCode();
        }

        using var release = await client.PostAsync(
            $"/api/stages/{seed.StageId.Value}/draws/{drawId.Value}/release-aligned-placements",
            content: null);
        release.EnsureSuccessStatusCode();
        var after = await ReloadAsync(factory, seed.StageId);
        after.Groups.SelectMany(group => group.EntryIds).Should().BeEquivalentTo(seed.Pinned);
        await AssertOneEntryPerPhaseAsync(seed.StageId);
    }

    [IntegrationFact]
    public async Task Create_racing_create_keeps_one_drawAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsAsync(factory);
        using var client = factory.CreateClient();

        var responses = await OverlapAsync(
            seed.CompetitionId,
            () => client.PostAsJsonAsync($"/api/stages/{seed.StageId.Value}/draws", new CreateDrawRequest(DrawResolutionKind.Group), HostJson.Options),
            () => client.PostAsJsonAsync($"/api/stages/{seed.StageId.Value}/draws", new CreateDrawRequest(DrawResolutionKind.Group), HostJson.Options));

        responses.Select(response => (int)response.StatusCode).Should().ContainSingle(code => code >= 200 && code < 300);
        var failure = responses.Single(response => (int)response.StatusCode >= 400);
        failure.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(failure)).Should().Be(StageErrorCodes.NonCancelledDrawAlreadyExists);
        (await factory.LoadDrawsAsync(seed.StageId)).Draws.Count(draw => draw.Status != DrawStatus.Cancelled).Should().Be(1);
        await AssertAtMostOneOpenDrawAsync(seed.StageId);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [IntegrationFact]
    public async Task Membership_racing_create_returns_one_conflictAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsAsync(factory);
        var loaded = await ReloadAsync(factory, seed.StageId);
        var samePot = GroupDrawPots.TryRead(loaded)!
            .GroupBy(item => item.Value)
            .First()
            .Select(item => item.Key.Value)
            .Take(2)
            .ToArray();
        using var client = factory.CreateClient();
        var responses = await OverlapAsync(
            seed.CompetitionId,
            () => client.PutAsJsonAsync(
                MembershipUri(seed),
                new SetGroupEntriesRequest(samePot, []),
                HostJson.Options),
            () => client.PostAsJsonAsync($"/api/stages/{seed.StageId.Value}/draws", new CreateDrawRequest(DrawResolutionKind.Group), HostJson.Options));

        responses.Count(response => (int)response.StatusCode is >= 200 and < 300).Should().Be(1);
        var failure = responses.Single(response => response.StatusCode == HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(failure)).Should().BeOneOf(
            ApplicationErrorCodes.ManualGroupPlacementBlockedByActiveDraw,
            ApplicationErrorCodes.DrawFixedPotConflict);
        await AssertAtMostOneOpenDrawAsync(seed.StageId);
        await AssertOneEntryPerPhaseAsync(seed.StageId);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [IntegrationFact]
    public async Task Generate_racing_generate_waits_and_keeps_one_resolutionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsAsync(factory);
        using var client = factory.CreateClient();
        var drawId = await CreateDrawAsync(client, seed.StageId);
        using (var inputs = await client.PostAsJsonAsync(InputsUri(seed.StageId, drawId), new ConfigureDrawInputsRequest(DrawInputsIntent.Default), HostJson.Options))
        {
            inputs.EnsureSuccessStatusCode();
        }

        var responses = await OverlapAsync(
            seed.CompetitionId,
            () => client.PostAsync(GenerateUri(seed.StageId, drawId), content: null),
            () => client.PostAsync(GenerateUri(seed.StageId, drawId), content: null));

        responses.Should().OnlyContain(response => (int)response.StatusCode < 500);
        await ReloadAsync(factory, seed.StageId);
        var stageDraws = await factory.LoadDrawsAsync(seed.StageId);
        stageDraws.GetDraw(drawId).Resolution.State.Should().Be(DrawResolutionState.Resolved);
        await AssertAtMostOneOpenDrawAsync(seed.StageId);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [IntegrationFact]
    public async Task Membership_racing_default_inputs_is_blocked_by_the_draftAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsAsync(factory);
        using var client = factory.CreateClient();
        var drawId = await CreateDrawAsync(client, seed.StageId);

        var responses = await OverlapAsync(
            seed.CompetitionId,
            () => client.PutAsJsonAsync(
                MembershipUri(seed),
                new SetGroupEntriesRequest([seed.Entries[0].Value], []),
                HostJson.Options),
            () => client.PostAsJsonAsync(InputsUri(seed.StageId, drawId), new ConfigureDrawInputsRequest(DrawInputsIntent.Default), HostJson.Options));

        responses.Should().ContainSingle(response => response.StatusCode == HttpStatusCode.OK);
        var failure = responses.Single(response => response.StatusCode == HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(failure)).Should().Be(ApplicationErrorCodes.ManualGroupPlacementBlockedByActiveDraw);
        (await ReloadAsync(factory, seed.StageId)).Groups.SelectMany(group => group.EntryIds).Should().BeEmpty();
        await AssertAtMostOneOpenDrawAsync(seed.StageId);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [IntegrationFact]
    public async Task Redo_racing_a_fixed_membership_edit_opens_one_draft_or_blocks_the_editAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsAsync(factory, occupyDifferentPots: true);
        using var client = factory.CreateClient();
        var drawId = await ApplyDefaultAsync(client, seed.StageId);
        var applied = await ReloadAsync(factory, seed.StageId);
        var current = applied.Groups[0].EntryIds.Select(entry => entry.Value).ToArray();
        var removed = current[1];
        var responses = await OverlapAsync(
            seed.CompetitionId,
            () => client.PostAsync(RedoUri(seed.StageId, drawId), content: null),
            () => client.PutAsJsonAsync(
                MembershipUri(seed),
                new SetGroupEntriesRequest([current[0]], current),
                HostJson.Options));

        responses.Should().OnlyContain(response => (int)response.StatusCode < 500);
        var codes = responses.Select(response => (int)response.StatusCode).Order().ToArray();
        (codes.SequenceEqual([200, 204]) || codes.SequenceEqual([200, 409])).Should().BeTrue();
        if (codes.SequenceEqual([200, 409]))
        {
            var failure = responses.Single(response => response.StatusCode == HttpStatusCode.Conflict);
            (await HostProblemDetails.ReadCodeAsync(failure)).Should().Be(ApplicationErrorCodes.ManualGroupPlacementBlockedByActiveDraw);
        }

        await ReloadAsync(factory, seed.StageId);
        var stageDraws = await factory.LoadDrawsAsync(seed.StageId);
        stageDraws.Draws.Count(draw => draw.Status == DrawStatus.Draft).Should().Be(1);
        if (responses.Any(response => response.StatusCode == HttpStatusCode.NoContent))
        {
            var draft = stageDraws.Draws.Single(draw => draw.Status == DrawStatus.Draft);
            GroupDrawLaunchRules.DrawnEntries(draft).Should().Contain(new EntryId(removed));
        }

        await AssertOneEntryPerPhaseAsync(seed.StageId);
        await AssertAtMostOneOpenDrawAsync(seed.StageId);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [IntegrationFact]
    public async Task Redo_racing_a_drawn_clear_keeps_one_consistent_outcomeAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsAsync(factory, occupyDifferentPots: true);
        using var client = factory.CreateClient();
        var drawId = await ApplyDefaultAsync(client, seed.StageId);
        var applied = await ReloadAsync(factory, seed.StageId);
        var appliedDraws = await factory.LoadDrawsAsync(seed.StageId);
        var fixedIds = appliedDraws.GetDraw(drawId).Inputs!.FixedGroups.Select(row => row.EntryId).ToHashSet();
        var drawn = appliedDraws.GetDraw(drawId).Resolution.GroupResults
            .First(row => !fixedIds.Contains(row.EntryId) && row.GroupId.Equals(applied.Groups[1].Id));
        var responses = await OverlapAsync(
            seed.CompetitionId,
            () => client.PostAsync(RedoUri(seed.StageId, drawId), content: null),
            () => client.DeleteAsync(EntryUri(seed.StageId, drawn.GroupId, drawn.EntryId)));

        responses.Should().OnlyContain(response => (int)response.StatusCode < 500);
        var failure = responses.Single(response => response.StatusCode == HttpStatusCode.Conflict);
        var success = responses.Single(response => response.StatusCode == HttpStatusCode.OK);
        success.RequestMessage!.Method.Should().Be(HttpMethod.Post);
        var code = await HostProblemDetails.ReadCodeAsync(failure);
        code.Should().BeOneOf(
            ApplicationErrorCodes.AppliedDrawGroupPlacementProtected,
            ApplicationErrorCodes.ManualGroupPlacementBlockedByActiveDraw);

        var stage = await ReloadAsync(factory, seed.StageId);
        var stageDraws = await factory.LoadDrawsAsync(seed.StageId);
        var draft = stageDraws.Draws.Single(draw => draw.Status == DrawStatus.Draft);
        draft.Resolution.GroupResults.Should().Contain(row => row.EntryId.Equals(drawn.EntryId));
        stage.Groups.SelectMany(group => group.EntryIds).Should().NotContain(drawn.EntryId);

        await AssertOneEntryPerPhaseAsync(seed.StageId);
        await AssertAtMostOneOpenDrawAsync(seed.StageId);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [IntegrationFact]
    public async Task Inputs_racing_publish_waits_without_a_server_errorAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsAsync(factory, occupyDifferentPots: true);
        using var client = factory.CreateClient();
        var drawId = await CreateDrawAsync(client, seed.StageId);
        using (var inputs = await client.PostAsJsonAsync(InputsUri(seed.StageId, drawId), new ConfigureDrawInputsRequest(DrawInputsIntent.Default), HostJson.Options))
        {
            inputs.EnsureSuccessStatusCode();
        }

        using (var generate = await client.PostAsync(GenerateUri(seed.StageId, drawId), content: null))
        {
            generate.EnsureSuccessStatusCode();
        }

        var responses = await OverlapAsync(
            seed.CompetitionId,
            () => client.PostAsJsonAsync(InputsUri(seed.StageId, drawId), new ConfigureDrawInputsRequest(DrawInputsIntent.Default), HostJson.Options),
            () => client.PostAsync(PublishUri(seed.StageId, drawId), content: null));

        responses.Should().OnlyContain(response => (int)response.StatusCode < 500);
        await ReloadAsync(factory, seed.StageId);
        var stageDraws = await factory.LoadDrawsAsync(seed.StageId);
        stageDraws.Draws.Count(draw => draw.Status != DrawStatus.Cancelled).Should().Be(1);
        await AssertOneEntryPerPhaseAsync(seed.StageId);
        await AssertAtMostOneOpenDrawAsync(seed.StageId);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    private async Task<Seed> SeedGroupsAsync(
        PlayUpWebApplicationFactory factory,
        bool occupyDifferentPots = false,
        bool occupySamePot = false,
        bool withPendingFeed = false)
    {
        var competition = CreateCompetition.Execute($"Groups-{Guid.NewGuid():N}", _clock);
        var ids = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Groups(2, 2), _clock, [], new Dictionary<StageId, StageDraws>()).Stage;
        ReplaceStageDrawRules.Execute(
            stage,
            new StageDraws(stage.Id),
            competition,
            new DrawRules(DrawMode.Random, potRules: new PotRules(2)),
            _clock);
        stage.ReplaceManualEntries(ids, _clock);

        Stage? source = null;
        if (withPendingFeed)
        {
            source = Stage.Create(competition.Id, new StageName("Source"), SampleRegulations.Standard(), _clock);
            source.ReplaceQualificationRules(
                new QualificationRules(
                [
                    new QualificationPath(
                        1,
                        QualificationSource.Overall(),
                        new QualificationSelection(SelectionMode.Position, 1),
                        PathDestination.ForGroup(stage.Id, stage.Groups[0].Id))
                ]),
                _clock);
            competition.AddStage(source.Id, _clock);
        }

        await SaveAsync(factory, competition, stage, source);
        EntryId[] pinned = [];
        if (occupySamePot)
        {
            pinned = await PlacePairAsync(factory, stage.Id, samePot: true);
        }
        else if (occupyDifferentPots)
        {
            pinned = await PlacePairAsync(factory, stage.Id, samePot: false);
        }

        return new Seed(competition.Id, stage.Id, stage.Groups[0].Id, ids, pinned);
    }

    private static async Task<EntryId[]> PlacePairAsync(PlayUpWebApplicationFactory factory, StageId stageId, bool samePot)
    {
        using var scope = factory.Services.CreateScope();
        var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(stageId))!;
        var pots = GroupDrawPots.TryRead(stage)!;
        EntryId first;
        EntryId second;
        if (samePot)
        {
            var pair = pots.GroupBy(item => item.Value).First().Select(item => item.Key).Take(2).ToArray();
            first = pair[0];
            second = pair[1];
        }
        else
        {
            first = pots.First(item => item.Value == 1).Key;
            second = pots.First(item => item.Value == 2).Key;
        }

        stage.AssignEntryToGroup(stage.Groups[0].Id, first);
        stage.AssignEntryToGroup(stage.Groups[0].Id, second);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        return [first, second];
    }

    private static async Task SaveAsync(
        PlayUpWebApplicationFactory factory,
        Competition competition,
        Stage stage,
        Stage? source)
    {
        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().Add(competition);
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        if (source is not null)
        {
            stages.Add(source);
        }

        stages.Add(stage);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    private static async Task<DrawId> CreateDrawAsync(HttpClient client, StageId stageId)
    {
        using var create = await client.PostAsJsonAsync(
            $"/api/stages/{stageId.Value}/draws",
            new CreateDrawRequest(DrawResolutionKind.Group),
            HostJson.Options);
        create.EnsureSuccessStatusCode();
        var summary = await create.Content.ReadFromJsonAsync<DrawSummaryDto>(HostJson.Options);
        return new DrawId(summary!.DrawId);
    }

    private async Task AssertSqlInvariantsAsync(StageId stageId, bool applied)
    {
        await AssertOneEntryPerPhaseAsync(stageId);
        await AssertAtMostOneOpenDrawAsync(stageId);
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT inputs::text, resolution::text
            FROM draws
            WHERE stage_id = @stage AND status <> 2
            """,
            connection);
        command.Parameters.AddWithValue("stage", stageId.Value);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = 0;
        while (await reader.ReadAsync())
        {
            rows++;
            using var inputs = JsonDocument.Parse(reader.GetString(0));
            using var resolution = JsonDocument.Parse(reader.GetString(1));
            var pots = inputs.RootElement.GetProperty("Pots").EnumerateArray()
                .ToDictionary(
                    item => item.GetProperty("EntryId").GetGuid(),
                    item => item.GetProperty("Value").GetInt32());
            var fixedIds = inputs.RootElement.TryGetProperty("FixedGroups", out var fixedGroups)
                ? fixedGroups.EnumerateArray().Select(item => item.GetProperty("EntryId").GetGuid()).ToHashSet()
                : [];
            var placed = resolution.RootElement.GetProperty("GroupResults").EnumerateArray()
                .Select(item => (
                    Entry: item.GetProperty("EntryId").GetGuid(),
                    Group: item.GetProperty("GroupId").GetGuid()))
                .ToArray();
            fixedIds.Should().BeSubsetOf(placed.Select(item => item.Entry));
            placed.GroupBy(item => item.Group).ToList().ForEach(group => group.Select(item => pots[item.Entry]).Should().OnlyHaveUniqueItems());
            if (!applied) continue;
            var occupancy = await ReadOccupancyAsync(stageId);
            occupancy.Should().BeEquivalentTo(placed);
        }

        rows.Should().Be(1);
    }

    private async Task AssertOneEntryPerPhaseAsync(StageId stageId)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT COUNT(*)::int FROM (
                SELECT ge.entry_id
                FROM group_entries ge
                JOIN groups g ON g.id = ge.group_id
                WHERE g.stage_id = @stage
                GROUP BY ge.entry_id
                HAVING COUNT(*) > 1) duplicated
            """,
            connection);
        command.Parameters.AddWithValue("stage", stageId.Value);
        var duplicated = (int)(await command.ExecuteScalarAsync() ?? 0);
        duplicated.Should().Be(0);
    }

    private async Task AssertAtMostOneOpenDrawAsync(StageId stageId)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT COUNT(*)::int FROM draws WHERE stage_id = @stage AND status <> 2",
            connection);
        command.Parameters.AddWithValue("stage", stageId.Value);
        var open = (int)(await command.ExecuteScalarAsync() ?? 0);
        open.Should().BeLessThanOrEqualTo(1);
    }

    private async Task<List<(Guid Entry, Guid Group)>> ReadOccupancyAsync(StageId stageId)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT ge.entry_id, ge.group_id
            FROM group_entries ge
            JOIN groups g ON g.id = ge.group_id
            WHERE g.stage_id = @stage
            """,
            connection);
        command.Parameters.AddWithValue("stage", stageId.Value);
        var rows = new List<(Guid Entry, Guid Group)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add((reader.GetGuid(0), reader.GetGuid(1)));
        }

        return rows;
    }

    private async Task<HttpResponseMessage[]> OverlapAsync(
        CompetitionId competitionId,
        Func<Task<HttpResponseMessage>> left,
        Func<Task<HttpResponseMessage>> right)
    {
        var key = CompetitionAdvisoryLock.Key(competitionId);
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using (var hold = new NpgsqlCommand("SELECT pg_advisory_lock(@key)", connection))
        {
            hold.Parameters.AddWithValue("key", key);
            _ = await hold.ExecuteScalarAsync();
        }

        var leftTask = left();
        var rightTask = right();
        var overlapped = false;
        try
        {
            for (var attempt = 0; attempt < 100; attempt++)
            {
                await using var count = new NpgsqlCommand(
                    "SELECT COUNT(*)::int FROM pg_locks WHERE locktype = 'advisory' AND NOT granted AND database = (SELECT oid FROM pg_database WHERE datname = current_database())",
                    connection);
                var waiting = (int)(await count.ExecuteScalarAsync() ?? 0);
                if (waiting >= 2)
                {
                    overlapped = true;
                    break;
                }

                await Task.Delay(50);
            }
        }
        finally
        {
            await using var release = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", connection);
            release.Parameters.AddWithValue("key", key);
            _ = await release.ExecuteScalarAsync();
        }

        var responses = await Task.WhenAll(leftTask, rightTask);
        overlapped.Should().BeTrue("both writers must be waiting on the competition advisory lock");
        return responses;
    }

    [IntegrationFact]
    public async Task Editing_fixed_teams_keeps_the_draw_appliedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsAsync(factory, occupyDifferentPots: true);
        using var client = factory.CreateClient();
        var drawId = await ApplyDefaultAsync(client, seed.StageId);
        var applied = await ReloadAsync(factory, seed.StageId);
        var appliedDraws = await factory.LoadDrawsAsync(seed.StageId);
        var pinned = appliedDraws.GetDraw(drawId).Inputs!.FixedGroups.Select(row => row.EntryId).ToArray();
        var group = applied.Groups[0];

        using (var removed = await client.DeleteAsync(EntryUri(seed.StageId, group.Id, pinned[0])))
        {
            removed.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        var afterClear = await ReloadAsync(factory, seed.StageId);
        var afterClearDraws = await factory.LoadDrawsAsync(seed.StageId);
        DrawAppliedState.IsApplied(afterClearDraws.GetDraw(drawId), afterClear).Should().BeTrue();

        using (var restored = await client.PutAsync(EntryUri(seed.StageId, group.Id, pinned[0]), null))
        {
            restored.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var swapped = await client.PutAsJsonAsync(
            MembershipUri(seed),
            new SetGroupEntriesRequest([pinned[1].Value, pinned[0].Value], [pinned[0].Value, pinned[1].Value]),
            HostJson.Options);
        swapped.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var afterSwap = await ReloadAsync(factory, seed.StageId);
        var afterSwapDraws = await factory.LoadDrawsAsync(seed.StageId);
        DrawAppliedState.IsApplied(afterSwapDraws.GetDraw(drawId), afterSwap).Should().BeTrue();

        using var overview = await client.GetAsync(new Uri($"/api/stages/{seed.StageId.Value}", UriKind.Relative));
        overview.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = await JsonDocument.ParseAsync(await overview.Content.ReadAsStreamAsync());
        var draw = document.RootElement.GetProperty("draws").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == drawId.Value);
        draw.GetProperty("isApplied").GetBoolean().Should().BeTrue();
        draw.GetProperty("actions").GetProperty("redo").GetProperty("state").GetString().Should().Be("Available");
        draw.GetProperty("actions").GetProperty("apply").GetProperty("state").GetString().Should().Be("Hidden");
        draw.GetProperty("actions").GetProperty("redo").TryGetProperty("blockDetail", out _).Should().BeFalse();

        using var schematic = await client.GetAsync(new Uri($"/api/stages/{seed.StageId.Value}/schematic", UriKind.Relative));
        schematic.EnsureSuccessStatusCode();
        using var seats = await JsonDocument.ParseAsync(await schematic.Content.ReadAsStreamAsync());
        var drawnIds = afterSwapDraws.GetDraw(drawId).Resolution.GroupResults
            .Select(row => row.EntryId)
            .Where(id => !pinned.Contains(id))
            .Select(id => id.Value)
            .ToHashSet();
        foreach (var seatCase in seats.RootElement.GetProperty("cases").EnumerateArray().Where(seatCase => seatCase.GetProperty("formPosition").GetProperty("kind").GetString() == "GroupPlace"))
        {
            if (!seatCase.TryGetProperty("entry", out var entry) || entry.ValueKind == JsonValueKind.Null)
            {
                continue;
            }

            var entryId = entry.GetProperty("entryId").GetGuid();
            var mode = seatCase.GetProperty("seatMode").GetString();
            if (drawnIds.Contains(entryId))
            {
                mode.Should().Be("Draw");
            }
            else if (pinned.Any(id => id.Value == entryId))
            {
                mode.Should().Be("Editable");
            }
        }
    }

    [IntegrationFact]
    public async Task Hand_made_pot_conflict_is_allowed_and_blocks_redo_with_reasonsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedWideGroupsAsync(factory);
        using var client = factory.CreateClient();
        var drawId = await ApplyDefaultAsync(client, seed.StageId);
        var applied = await ReloadAsync(factory, seed.StageId);
        var appliedDraws = await factory.LoadDrawsAsync(seed.StageId);
        var draw = appliedDraws.GetDraw(drawId);
        draw.Inputs!.FixedGroups.Select(row => row.EntryId).Should().Contain(seed.Pinned);
        var source = applied.Groups.First(group => group.EntryIds.Contains(seed.Pinned[0]));
        var target = applied.Groups.First(group => group.EntryIds.Contains(seed.Pinned[1]));
        source.Id.Should().NotBe(target.Id);
        using (var moved = await client.DeleteAsync(EntryUri(seed.StageId, source.Id, seed.Pinned[0])))
        {
            var refusal = moved.IsSuccessStatusCode ? string.Empty : await moved.Content.ReadAsStringAsync();
            moved.StatusCode.Should().Be(HttpStatusCode.NoContent, refusal);
        }

        using (var freed = await client.DeleteAsync(EntryUri(seed.StageId, target.Id, seed.Spare)))
        {
            var refusal = freed.IsSuccessStatusCode ? string.Empty : await freed.Content.ReadAsStringAsync();
            freed.StatusCode.Should().Be(HttpStatusCode.NoContent, refusal);
        }

        using (var placed = await client.PutAsync(EntryUri(seed.StageId, target.Id, seed.Pinned[0]), null))
        {
            var refusal = placed.IsSuccessStatusCode ? string.Empty : await placed.Content.ReadAsStringAsync();
            placed.StatusCode.Should().Be(HttpStatusCode.NoContent, refusal);
        }

        using var redo = await client.PostAsync(RedoUri(seed.StageId, drawId), content: null);
        redo.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await redo.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        HostProblemDetails.ReadExtension(problem, "code").Should().Be(ApplicationErrorCodes.DrawFixedPotConflict);
        var reasons = ReadReasons(problem);
        reasons.Should().NotBeEmpty();

        using var overview = await client.GetAsync(new Uri($"/api/stages/{seed.StageId.Value}", UriKind.Relative));
        using var document = await JsonDocument.ParseAsync(await overview.Content.ReadAsStreamAsync());
        var action = document.RootElement.GetProperty("draws").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == drawId.Value)
            .GetProperty("actions").GetProperty("redo");
        action.GetProperty("state").GetString().Should().Be("Blocked");
        action.GetProperty("blockCode").GetString().Should().Be(ApplicationErrorCodes.DrawFixedPotConflict);
        action.GetProperty("blockDetail").EnumerateArray().Select(item => item.GetString())
            .Should().Equal(reasons);
    }

    [IntegrationFact]
    public async Task Redo_after_removing_a_fixed_team_draws_that_teamAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedGroupsAsync(factory, occupyDifferentPots: true);
        using var client = factory.CreateClient();
        var drawId = await ApplyDefaultAsync(client, seed.StageId);
        await ReloadAsync(factory, seed.StageId);
        var appliedDraws = await factory.LoadDrawsAsync(seed.StageId);
        var pinned = appliedDraws.GetDraw(drawId).Inputs!.FixedGroups.ToArray();
        var removed = pinned[0];
        using (var clear = await client.DeleteAsync(EntryUri(seed.StageId, removed.GroupId, removed.EntryId)))
        {
            clear.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var redo = await client.PostAsync(RedoUri(seed.StageId, drawId), content: null);
        redo.StatusCode.Should().Be(HttpStatusCode.OK);
        await ReloadAsync(factory, seed.StageId);
        var stageDraws = await factory.LoadDrawsAsync(seed.StageId);
        var draft = stageDraws.Draws.Single(draw => draw.Status == DrawStatus.Draft);
        GroupDrawLaunchRules.DrawnEntries(draft).Should().Contain(removed.EntryId);
        draft.Inputs!.FixedGroups.Select(row => row.EntryId).Should().NotContain(removed.EntryId);
        draft.Inputs.FixedGroups.Select(row => row.EntryId)
            .Should().Contain(pinned[1].EntryId);
    }

    private async Task<Seed> SeedWideGroupsAsync(PlayUpWebApplicationFactory factory)
    {
        var competition = CreateCompetition.Execute($"Wide-{Guid.NewGuid():N}", _clock);
        var ids = Enumerable.Range(0, 6)
            .Select(index => AddEntry.Execute(competition, $"W{index}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Groups(2, 3), _clock, [], new Dictionary<StageId, StageDraws>()).Stage;
        ReplaceStageDrawRules.Execute(
            stage,
            new StageDraws(stage.Id),
            competition,
            new DrawRules(DrawMode.Random, potRules: new PotRules(3)),
            _clock);
        stage.ReplaceManualEntries(ids, _clock);
        await SaveAsync(factory, competition, stage, null);
        var persisted = await ReloadAsync(factory, stage.Id);
        var pots = GroupDrawPots.TryRead(persisted)!;
        var pot1 = pots.Where(row => row.Value == 1).Select(row => row.Key).ToArray();
        var pot2Spare = pots.First(row => row.Value == 2).Key;
        pot1.Should().HaveCount(2);
        await PlaceAsync(factory, persisted.Id, persisted.Groups[0].Id, pot1[0]);
        await PlaceAsync(factory, persisted.Id, persisted.Groups[1].Id, pot1[1]);
        await PlaceAsync(factory, persisted.Id, persisted.Groups[1].Id, pot2Spare);
        return new Seed(competition.Id, persisted.Id, persisted.Groups[0].Id, ids, pot1, pot2Spare);
    }

    private static async Task PlaceAsync(
        PlayUpWebApplicationFactory factory,
        StageId stageId,
        GroupId groupId,
        EntryId entryId)
    {
        using var scope = factory.Services.CreateScope();
        var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(stageId))!;
        stage.AssignEntryToGroup(groupId, entryId);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    private static async Task<DrawId> ApplyDefaultAsync(HttpClient client, StageId stageId)
    {
        var drawId = await CreateDrawAsync(client, stageId);
        using (var inputs = await client.PostAsJsonAsync(
            InputsUri(stageId, drawId),
            new ConfigureDrawInputsRequest(DrawInputsIntent.Default),
            HostJson.Options))
        {
            inputs.EnsureSuccessStatusCode();
        }

        using (var generate = await client.PostAsync(GenerateUri(stageId, drawId), content: null))
        {
            generate.EnsureSuccessStatusCode();
        }

        using var apply = await client.PostAsync(PublishUri(stageId, drawId), content: null);
        apply.EnsureSuccessStatusCode();
        return drawId;
    }

    private static Uri EntryUri(StageId stageId, GroupId groupId, EntryId entryId) =>
        new($"/api/stages/{stageId.Value}/groups/{groupId.Value}/entries/{entryId.Value}", UriKind.Relative);

    private static string[] ReadReasons(ProblemDetails? problem) =>
        problem is null || !problem.Extensions.TryGetValue("reasons", out var raw) || raw is not JsonElement element
            ? []
            : [.. element.EnumerateArray().Select(item => item.GetString()!)];

    private static Uri MembershipUri(Seed seed) =>
        new($"/api/stages/{seed.StageId.Value}/groups/{seed.GroupId.Value}/membership", UriKind.Relative);

    private static string InputsUri(StageId stageId, DrawId drawId) =>
        $"/api/stages/{stageId.Value}/draws/{drawId.Value}/inputs";

    private static Uri GenerateUri(StageId stageId, DrawId drawId) =>
        new($"/api/stages/{stageId.Value}/draws/{drawId.Value}/generate", UriKind.Relative);

    private static Uri PublishUri(StageId stageId, DrawId drawId) =>
        new($"/api/stages/{stageId.Value}/draws/{drawId.Value}/publish-and-apply", UriKind.Relative);

    private static Uri RedoUri(StageId stageId, DrawId drawId) =>
        new($"/api/stages/{stageId.Value}/draws/{drawId.Value}/redo", UriKind.Relative);

    private static async Task<Stage> ReloadAsync(PlayUpWebApplicationFactory factory, StageId stageId)
    {
        using var scope = factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
    }

    private sealed record Seed(
        CompetitionId CompetitionId,
        StageId StageId,
        GroupId GroupId,
        EntryId[] Entries,
        EntryId[] Pinned,
        EntryId Spare = default);
}
