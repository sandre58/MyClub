// -----------------------------------------------------------------------
// <copyright file="StageTieFormatReadyEndpointTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-2")]
[Trait("Category", "Integration")]
public sealed class StageTieFormatReadyEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 29, 14, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Ready_without_matches_grouped_and_unit_routes_return_204_and_stay_ReadyAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (stageId, roundId) = await SeedReadyCupWithoutMatchesAsync(factory);

        using var client = factory.CreateClient();

        using var grouped = await client.PutAsJsonAsync(
            TieFormatEditsUri(stageId),
            new ApplyStageTieFormatEditsRequest(
                ReplaceDefault: true,
                Default: new ReplaceStageDefaultTieFormatRequest(
                    Clear: false,
                    NumberOfLegs: TieFormat.TwoLegs,
                    HasAwayGoalsRule: false),
                RoundEdits: []),
            HostJson.Options);
        grouped.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var scope = factory.Services.CreateScope();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var stage = await stages.GetByIdForUpdateAsync(stageId);
        stage!.Status.Should().Be(StageStatus.Ready);

        using var defaultRoute = await client.PutAsJsonAsync(
            new Uri($"/api/stages/{stageId.Value}/tie-format", UriKind.Relative),
            new ReplaceStageDefaultTieFormatRequest(
                Clear: false,
                NumberOfLegs: TieFormat.TwoLegs,
                HasAwayGoalsRule: false),
            HostJson.Options);
        defaultRoute.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var roundRoute = await client.PutAsJsonAsync(
            new Uri($"/api/stages/{stageId.Value}/rounds/{roundId.Value}/tie-format", UriKind.Relative),
            new ReplaceRoundTieFormatRequest(Clear: true),
            HostJson.Options);
        roundRoute.StatusCode.Should().Be(HttpStatusCode.NoContent);

        stage = await stages.GetByIdForUpdateAsync(stageId);
        stage!.Status.Should().Be(StageStatus.Ready);
        stage.Rounds[0].TieFormat.Should().BeNull();
    }

    [IntegrationFact]
    public async Task Ready_real_change_returns_409_StructureLocked_on_grouped_default_and_round_routesAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (stageId, roundId) = await SeedReadyCupWithoutMatchesAsync(
            factory,
            defaultLegs: TieFormat.SingleLeg);

        using var client = factory.CreateClient();
        var before = await LoadTieFormatSnapshotAsync(factory, stageId);

        using var grouped = await client.PutAsJsonAsync(
            TieFormatEditsUri(stageId),
            new ApplyStageTieFormatEditsRequest(
                ReplaceDefault: true,
                Default: new ReplaceStageDefaultTieFormatRequest(Clear: false, NumberOfLegs: TieFormat.TwoLegs),
                RoundEdits: []),
            HostJson.Options);
        grouped.StatusCode.Should().Be(HttpStatusCode.Conflict);
        GetCode(await grouped.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options))
            .Should().Be(StageErrorCodes.StructureLocked);
        AssertTieFormatSnapshotUnchanged(before, await LoadTieFormatSnapshotAsync(factory, stageId));

        using var defaultRoute = await client.PutAsJsonAsync(
            new Uri($"/api/stages/{stageId.Value}/tie-format", UriKind.Relative),
            new ReplaceStageDefaultTieFormatRequest(Clear: false, NumberOfLegs: TieFormat.TwoLegs),
            HostJson.Options);
        defaultRoute.StatusCode.Should().Be(HttpStatusCode.Conflict);
        GetCode(await defaultRoute.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options))
            .Should().Be(StageErrorCodes.StructureLocked);
        AssertTieFormatSnapshotUnchanged(before, await LoadTieFormatSnapshotAsync(factory, stageId));

        using var roundRoute = await client.PutAsJsonAsync(
            new Uri($"/api/stages/{stageId.Value}/rounds/{roundId.Value}/tie-format", UriKind.Relative),
            new ReplaceRoundTieFormatRequest(Clear: false, NumberOfLegs: TieFormat.TwoLegs),
            HostJson.Options);
        roundRoute.StatusCode.Should().Be(HttpStatusCode.Conflict);
        GetCode(await roundRoute.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options))
            .Should().Be(StageErrorCodes.StructureLocked);
        AssertTieFormatSnapshotUnchanged(before, await LoadTieFormatSnapshotAsync(factory, stageId));
    }

    [IntegrationFact]
    public async Task Ready_with_matches_returns_409_TieFormatFrozenByMatches_on_all_three_routesAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (stageId, roundId) = await SeedReadyCupWithMatchesAsync(factory);

        using var client = factory.CreateClient();
        var before = await LoadTieFormatSnapshotAsync(factory, stageId);
        var noEffectDefault = new ReplaceStageDefaultTieFormatRequest(
            Clear: false,
            NumberOfLegs: TieFormat.SingleLeg,
            HasAwayGoalsRule: false);

        using var grouped = await client.PutAsJsonAsync(
            TieFormatEditsUri(stageId),
            new ApplyStageTieFormatEditsRequest(
                ReplaceDefault: true,
                Default: noEffectDefault,
                RoundEdits: []),
            HostJson.Options);
        grouped.StatusCode.Should().Be(HttpStatusCode.Conflict);
        GetCode(await grouped.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options))
            .Should().Be(ApplicationErrorCodes.TieFormatFrozenByMatches);
        AssertTieFormatSnapshotUnchanged(before, await LoadTieFormatSnapshotAsync(factory, stageId));

        using var defaultRoute = await client.PutAsJsonAsync(
            new Uri($"/api/stages/{stageId.Value}/tie-format", UriKind.Relative),
            noEffectDefault,
            HostJson.Options);
        defaultRoute.StatusCode.Should().Be(HttpStatusCode.Conflict);
        GetCode(await defaultRoute.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options))
            .Should().Be(ApplicationErrorCodes.TieFormatFrozenByMatches);
        AssertTieFormatSnapshotUnchanged(before, await LoadTieFormatSnapshotAsync(factory, stageId));

        using var roundRoute = await client.PutAsJsonAsync(
            new Uri($"/api/stages/{stageId.Value}/rounds/{roundId.Value}/tie-format", UriKind.Relative),
            new ReplaceRoundTieFormatRequest(Clear: true),
            HostJson.Options);
        roundRoute.StatusCode.Should().Be(HttpStatusCode.Conflict);
        GetCode(await roundRoute.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options))
            .Should().Be(ApplicationErrorCodes.TieFormatFrozenByMatches);
        AssertTieFormatSnapshotUnchanged(before, await LoadTieFormatSnapshotAsync(factory, stageId));
    }

    private sealed record TieFormatSnapshot(
        StageStatus Status,
        TieFormat? DefaultTieFormat,
        IReadOnlyList<TieFormat?> RoundTieFormats);

    private static async Task<TieFormatSnapshot> LoadTieFormatSnapshotAsync(
        PlayUpWebApplicationFactory factory,
        StageId stageId)
    {
        using var scope = factory.Services.CreateScope();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var stage = await stages.GetByIdForUpdateAsync(stageId);
        stage.Should().NotBeNull();
        return new TieFormatSnapshot(
            stage.Status,
            stage.Regulation.TieFormat,
            [.. stage.Rounds.Select(round => round.TieFormat)]);
    }

    private static void AssertTieFormatSnapshotUnchanged(
        TieFormatSnapshot before,
        TieFormatSnapshot after)
    {
        after.Status.Should().Be(before.Status);
        after.DefaultTieFormat.Should().Be(before.DefaultTieFormat);
        after.RoundTieFormats.Should().HaveCount(before.RoundTieFormats.Count);
        for (var i = 0; i < before.RoundTieFormats.Count; i++)
        {
            after.RoundTieFormats[i].Should().Be(before.RoundTieFormats[i]);
        }
    }

    private static Uri TieFormatEditsUri(StageId stageId) =>
        new($"/api/stages/{stageId.Value}/tie-format-edits", UriKind.Relative);

    private static string? GetCode(ProblemDetails? problem) =>
        problem is null || !problem.Extensions.TryGetValue("code", out var raw) || raw is null
            ? null
            : raw switch
            {
                string text => text,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
                _ => raw.ToString()
            };

    private async Task<(StageId StageId, RoundId RoundId)> SeedReadyCupWithoutMatchesAsync(
        PlayUpWebApplicationFactory factory,
        int defaultLegs = TieFormat.TwoLegs)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Cup TF", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(2));
        var stage = situation.RequirePrimaryStage();
        stage.ReplaceDefaultTieFormat(
            new TieFormat(defaultLegs, aggregateScoring: defaultLegs == TieFormat.TwoLegs),
            _clock);
        stage.Prepare(_clock);
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return (stage.Id, stage.Rounds[0].Id);
    }

    private async Task<(StageId StageId, RoundId RoundId)> SeedReadyCupWithMatchesAsync(
        PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Cup TF m", _clock)
            .WithTeams("A", "B")
            .WithStructure(StructureIntent.Cup(2));
        var stage = situation.RequirePrimaryStage();
        var entryIds = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry(stage.Slots[0].SlotKey, entryIds[0], _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry(stage.Slots[1].SlotKey, entryIds[1], _clock, ResolutionProvenance.Unverified());
        stage.Prepare(_clock);
        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            new StageDraws(stage.Id),
            [],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        foreach (var match in materialized.CreatedMatches)
        {
            situation.TrackMatch(match);
        }

        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return (stage.Id, stage.Rounds[0].Id);
    }
}
