// -----------------------------------------------------------------------
// <copyright file="ReleaseDrawAlignedPlacementsEndpointTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class ReleaseDrawAlignedPlacementsEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 29, 16, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Get_stage_exposes_actions_and_release_persistsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedSlotDrawAsync(factory, cancel: true, running: false);

        using var client = factory.CreateClient();
        using var overviewResponse = await client.GetAsync(new Uri($"/stages/{seed.StageId.Value}", UriKind.Relative));
        overviewResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var overview = await overviewResponse.Content.ReadFromJsonAsync<StageOverviewDto>(HostJson.Options);
        overview.Should().NotBeNull();
        overview.ReleaseCandidateDrawId.Should().Be(seed.DrawId.Value);
        var draw = overview.Draws.Should().ContainSingle().Subject;
        draw.Actions.Should().NotBeNull();
        draw.Actions!.Release.State.Should().Be(StageDrawActionState.Available);
        draw.Actions.Release.ReleasableCount.Should().Be(1);

        using var release = await client.PostAsync(ReleaseUri(seed.StageId, seed.DrawId), content: null);
        release.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await release.Content.ReadFromJsonAsync<ReleaseDrawAlignedPlacementsDto>(HostJson.Options);
        body!.ReleasedCount.Should().Be(1);
        body.SkippedCount.Should().Be(0);
    }

    [IntegrationFact]
    public async Task Release_when_draw_is_not_cancelled_returns_409Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedSlotDrawAsync(factory, cancel: false, running: false);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(ReleaseUri(seed.StageId, seed.DrawId), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.DrawReleaseRequiresCancelled);
    }

    [IntegrationFact]
    public async Task Get_overview_release_candidate_null_after_applied_collisionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedCollisionDrawsAsync(factory);

        using var client = factory.CreateClient();
        using var overviewResponse = await client.GetAsync(new Uri($"/stages/{seed.StageId.Value}", UriKind.Relative));
        overviewResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var overview = await overviewResponse.Content.ReadFromJsonAsync<StageOverviewDto>(HostJson.Options);
        overview.Should().NotBeNull();
        overview.ReleaseCandidateDrawId.Should().BeNull();
        var older = overview.Draws.Single(d => d.Id == seed.OlderDrawId.Value);
        older.Actions!.Release.ReleasableCount.Should().Be(0);
        older.Actions.Release.State.Should().Be(StageDrawActionState.Blocked);
        older.Actions.Release.BlockCode.Should().Be(ApplicationErrorCodes.DrawReleaseFailure);

        using var release = await client.PostAsync(ReleaseUri(seed.StageId, seed.OlderDrawId), content: null);
        release.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await release.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(ApplicationErrorCodes.DrawReleaseFailure);
    }

    [IntegrationFact]
    public async Task Release_when_stage_is_running_returns_409_structure_lockedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedSlotDrawAsync(factory, cancel: true, running: true);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(ReleaseUri(seed.StageId, seed.DrawId), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(StageErrorCodes.StructureLocked);
    }

    private static Uri ReleaseUri(StageId stageId, DrawId drawId) =>
        new($"/stages/{stageId.Value}/draws/{drawId.Value}/release-aligned-placements", UriKind.Relative);

    private static string? GetCode(ProblemDetails problem) =>
        !problem.Extensions.TryGetValue("code", out var raw) || raw is null
            ? null
            : raw switch
            {
                string text => text,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
                _ => raw.ToString()
            };

    private async Task<DrawSeed> SeedSlotDrawAsync(PlayUpWebApplicationFactory factory, bool cancel, bool running)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

        var stageDrawsRepository = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();
        var stageDraws = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Release Draw"), SampleRegulations.Standard(), _clock);
        competitions.Add(competition);

        var stage = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        stage.AddRound("Tour", _clock);
        stage.AddSlot("A");
        var entry = EntryId.New();
        stage.ReplaceManualEntries([entry], _clock);
        var draws = new StageDraws(stage.Id);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, DrawInputs.ForSlot([entry]));
        StageDrawService.RecordDrawResolution(
            stage,
            draws,
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entry, "A")]),
            _clock);
        StageDrawService.PublishDraw(stage, draws, draw.Id, _clock);
        ApplyDraw.Execute(stage, draws, draw.Id, _clock);
        if (cancel)
        {
            StageDrawService.CancelDraw(stage, draws, draw.Id, _clock);
        }

        if (running)
        {
            stage.Prepare(_clock);
            stage.Start(_clock, []);
        }

        competition.AddStage(stage.Id, _clock);
        stages.Add(stage);
        stageDrawsRepository.AddDraws(draws);
        await unitOfWork.SaveChangesAsync();
        return new DrawSeed(stage.Id, draw.Id);
    }

    private async Task<CollisionDrawSeed> SeedCollisionDrawsAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

        var stageDrawsRepository = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Release collision"), SampleRegulations.Standard(), _clock);
        competitions.Add(competition);

        var stage = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        stage.AddRound("Tour", _clock);
        stage.AddSlot("A");
        var entry = EntryId.New();
        stage.ReplaceManualEntries([entry], _clock);
        var draws = new StageDraws(stage.Id);
        var older = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        StageDrawService.ConfigureDrawInputs(stage, draws, older.Id, DrawInputs.ForSlot([entry]));
        StageDrawService.RecordDrawResolution(
            stage,
            draws,
            older.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entry, "A")]),
            _clock);
        StageDrawService.PublishDraw(stage, draws, older.Id, _clock);
        ApplyDraw.Execute(stage, draws, older.Id, _clock);
        StageDrawService.CancelDraw(stage, draws, older.Id, _clock);

        var active = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        StageDrawService.ConfigureDrawInputs(stage, draws, active.Id, DrawInputs.ForSlot([entry]));
        StageDrawService.RecordDrawResolution(
            stage,
            draws,
            active.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entry, "A")]),
            _clock);
        StageDrawService.PublishDraw(stage, draws, active.Id, _clock);
        ApplyDraw.Execute(stage, draws, active.Id, _clock);

        competition.AddStage(stage.Id, _clock);
        stages.Add(stage);
        stageDrawsRepository.AddDraws(draws);
        await unitOfWork.SaveChangesAsync();
        return new CollisionDrawSeed(stage.Id, older.Id);
    }

    private sealed record DrawSeed(StageId StageId, DrawId DrawId);

    private sealed record CollisionDrawSeed(StageId StageId, DrawId OlderDrawId);
}
