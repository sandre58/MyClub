// -----------------------------------------------------------------------
// <copyright file="SwissDrawEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class SwissDrawEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 3, 12, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Create_swiss_draw_without_regulation_draw_rules_returns_201Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SwissHostTestSeed.SeedReadySwissWithPublishedDrawAsync(factory, _clock);
        using var scope = factory.Services.CreateScope();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(stageId);
        stage!.CancelDraw(stage.Draws[0].Id, _clock);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync(
            $"/stages/{stageId.Value}/draws",
            new CreateDrawRequest("Swiss", Intent: null));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [IntegrationFact]
    public async Task Cancel_draw_when_round_one_exists_returns_409_consumedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SwissHostTestSeed.SeedRunningSwissWithPublishedDrawAsync(factory, _clock);

        using var client = factory.CreateClient();
        await client.PostAsync($"/stages/{stageId.Value}/swiss/generate-next-round", null);

        using var scope = factory.Services.CreateScope();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(stageId);
        var draw = stage!.Draws.First(draw => draw.Kind == DrawResolutionKind.Swiss);

        using var response = await client.PostAsync(
            $"/stages/{stageId.Value}/draws/{draw.Id.Value}/cancel",
            null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem!.Extensions["code"]!.ToString().Should().Be(ApplicationErrorCodes.SwissRoundOneDrawConsumed);
    }

    [IntegrationFact]
    public async Task Generate_twice_returns_new_draw_idAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SwissHostTestSeed.SeedReadySwissWithPublishedDrawAsync(factory, _clock);
        using var scope = factory.Services.CreateScope();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(stageId);
        stage!.CancelDraw(stage.Draws[0].Id, _clock);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

        using var client = factory.CreateClient();
        using var create = await client.PostAsJsonAsync(
            $"/stages/{stageId.Value}/draws",
            new CreateDrawRequest("Swiss", Intent: null));
        var createdJson = await create.Content.ReadAsStringAsync();
        var createdDrawId = Guid.Parse(
            System.Text.Json.JsonDocument.Parse(createdJson).RootElement.GetProperty("drawId").GetString()!);
        await client.PostAsync($"/stages/{stageId.Value}/draws/{createdDrawId}/inputs", null);
        var firstGenerate = await client.PostAsync(
            $"/stages/{stageId.Value}/draws/{createdDrawId}/generate",
            null);
        var firstJson = await firstGenerate.Content.ReadAsStringAsync();
        var firstDrawId = Guid.Parse(
            System.Text.Json.JsonDocument.Parse(firstJson).RootElement.GetProperty("drawId").GetString()!);
        var secondGenerate = await client.PostAsync(
            $"/stages/{stageId.Value}/draws/{firstDrawId}/generate",
            null);
        var secondJson = await secondGenerate.Content.ReadAsStringAsync();
        var secondDrawId = Guid.Parse(
            System.Text.Json.JsonDocument.Parse(secondJson).RootElement.GetProperty("drawId").GetString()!);
        secondDrawId.Should().NotBe(firstDrawId);
    }
}