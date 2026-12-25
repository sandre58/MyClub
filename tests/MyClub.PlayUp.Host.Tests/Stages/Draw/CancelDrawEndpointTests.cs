// -----------------------------------------------------------------------
// <copyright file="CancelDrawEndpointTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-2")]
[Trait("Category", "Integration")]
public sealed class CancelDrawEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 14, 20, 30, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Cancel_returns_204_and_persists_CancelledAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedPublishedDrawAsync(factory);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(CancelUri(seed.StageId, seed.DrawId), null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var scope = factory.Services.CreateScope();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(seed.StageId);
        stage.Should().NotBeNull();
        var stageDraws = await factory.LoadDrawsAsync(seed.StageId);
        stageDraws.GetDraw(seed.DrawId).Status.Should().Be(DrawStatus.Cancelled);
    }

    [IntegrationFact]
    public async Task Cancel_when_stage_missing_returns_404_StageNotFoundAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(CancelUri(StageId.New(), DrawId.New()), null);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetCode(problem).Should().Be(ApplicationErrorCodes.StageNotFound);
    }

    [IntegrationFact]
    public async Task Cancel_when_already_cancelled_is_idempotent_204Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedPublishedDrawAsync(factory);

        using var client = factory.CreateClient();
        using var first = await client.PostAsync(CancelUri(seed.StageId, seed.DrawId), null);
        first.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var second = await client.PostAsync(CancelUri(seed.StageId, seed.DrawId), null);
        second.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private static Uri CancelUri(StageId stageId, DrawId drawId) =>
        new($"/api/stages/{stageId.Value}/draws/{drawId.Value}/cancel", UriKind.Relative);

    private static string? GetCode(ProblemDetails problem) =>
        !problem.Extensions.TryGetValue("code", out var raw) || raw is null
            ? null
            : raw switch
            {
                string text => text,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
                _ => raw.ToString()
            };

    private async Task<DrawSeed> SeedPublishedDrawAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var stageDrawsRepository = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition =
            Competition.Create(new CompetitionName("Cancel Draw Cup"), SampleRegulations.Standard(), _clock);
        competitions.Add(competition);

        var stage = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        stage.AddSlot("A");
        var entry = EntryId.New();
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

        competition.AddStage(stage.Id, _clock);
        stages.Add(stage);
        stageDrawsRepository.AddDraws(draws);
        await unitOfWork.SaveChangesAsync();

        return new DrawSeed(stage.Id, draw.Id);
    }

    private sealed record DrawSeed(StageId StageId, DrawId DrawId);
}
