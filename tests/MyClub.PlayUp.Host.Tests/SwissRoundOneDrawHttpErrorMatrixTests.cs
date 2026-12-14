// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneDrawHttpErrorMatrixTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Json;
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
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class SwissRoundOneDrawHttpErrorMatrixTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 4, 9, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task SwissRoundOneDrawRequired_after_dematerialize_returns_409Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SwissHostTestSeed.SeedReadySwissWithPublishedDrawAsync(factory, _clock);
        using var client = factory.CreateClient();
        await client.PostAsync($"/stages/{stageId.Value}/swiss/generate-next-round", content: null);
        using var demat = await client.PostAsync(
            $"/stages/{stageId.Value}/matches/dematerialize",
            content: null);
        demat.EnsureSuccessStatusCode();

        using var response = await client.PostAsync(
            $"/stages/{stageId.Value}/swiss/generate-next-round",
            content: null);
        await AssertConflictCodeAsync(response, ApplicationErrorCodes.SwissRoundOneDrawRequired);
    }

    [IntegrationFact]
    public async Task Dematerialize_then_new_published_draw_allows_generate_next_roundAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SwissHostTestSeed.SeedReadySwissWithPublishedDrawAsync(factory, _clock);
        using var client = factory.CreateClient();
        await client.PostAsync($"/stages/{stageId.Value}/swiss/generate-next-round", content: null);
        await client.PostAsync($"/stages/{stageId.Value}/matches/dematerialize", content: null);

        using var create = await client.PostAsJsonAsync(
            $"/stages/{stageId.Value}/draws",
            new CreateDrawRequest("Swiss", Intent: null));
        var createdDrawId = ParseDrawId(await create.Content.ReadAsStringAsync());
        await client.PostAsync($"/stages/{stageId.Value}/draws/{createdDrawId}/inputs", content: null);
        await client.PostAsync($"/stages/{stageId.Value}/draws/{createdDrawId}/generate", content: null);
        using var publish = await client.PostAsync(
            $"/stages/{stageId.Value}/draws/{createdDrawId}/publish",
            content: null);
        publish.EnsureSuccessStatusCode();

        using var generate = await client.PostAsync(
            $"/stages/{stageId.Value}/swiss/generate-next-round",
            content: null);
        generate.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [IntegrationFact]
    public async Task SwissRoundOneDrawConsumed_on_cancel_returns_409Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SwissHostTestSeed.SeedRunningSwissWithPublishedDrawAsync(factory, _clock);
        using var client = factory.CreateClient();
        await client.PostAsync($"/stages/{stageId.Value}/swiss/generate-next-round", content: null);

        using var scope = factory.Services.CreateScope();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(stageId);
        var draw = stage!.Draws.First(draw => draw.Kind == DrawResolutionKind.Swiss);

        using var response = await client.PostAsync(
            $"/stages/{stageId.Value}/draws/{draw.Id.Value}/cancel",
            content: null);
        await AssertConflictCodeAsync(response, ApplicationErrorCodes.SwissRoundOneDrawConsumed);
    }

    [IntegrationFact]
    public async Task SwissDrawPairingInvalid_on_publish_incomplete_shell_returns_409Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SwissHostTestSeed.SeedReadySwissWithPublishedDrawAsync(factory, _clock);
        using var scope = factory.Services.CreateScope();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var stage = await stages.GetByIdForUpdateAsync(stageId);
        stage!.CancelDraw(stage.Draws[0].Id, _clock);
        var draw = CreateDraw.Execute(stage, DrawResolutionKind.Swiss, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            draw.Id,
            DrawInputsFactory.CreateSwiss(
                (await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>()
                    .GetByIdForUpdateAsync(stage.CompetitionId))!,
                stage),
            [stage]);
        var shell = SwissDrawGenerator.CreateEmptyManualShell(4, _clock.UtcNow);
        stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSwiss(shell.Cases, shell.Metadata),
            _clock);
        await unitOfWork.SaveChangesAsync();

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(
            $"/stages/{stageId.Value}/draws/{draw.Id.Value}/publish",
            content: null);
        await AssertConflictCodeAsync(response, StageErrorCodes.SwissDrawPairingInvalid);
    }

    [IntegrationFact]
    public async Task SwissRoundOneRemovalBlockedRunning_returns_409Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SwissHostTestSeed.SeedRunningSwissWithPublishedDrawAsync(factory, _clock);
        using var client = factory.CreateClient();
        await client.PostAsync($"/stages/{stageId.Value}/swiss/generate-next-round", content: null);

        using var response = await client.PostAsync(
            $"/stages/{stageId.Value}/matches/dematerialize",
            content: null);
        await AssertConflictCodeAsync(response, ApplicationErrorCodes.SwissRoundOneRemovalBlockedRunning);
    }

    private static async Task AssertConflictCodeAsync(HttpResponseMessage response, string expectedCode)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        problem!.Extensions["code"]!.ToString().Should().Be(expectedCode);
        response.StatusCode.Should().NotBe(HttpStatusCode.BadRequest);
    }

    private static Guid ParseDrawId(string json)
    {
        using var document = JsonDocument.Parse(json);
        return Guid.Parse(document.RootElement.GetProperty("drawId").GetString()!);
    }
}
