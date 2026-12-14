// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneDrawDevelopmentSeedTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// A9 — development scenarios expose a published Swiss round-1 draw where round 1 is expected.
/// </summary>
[Collection("DevelopmentPostgres")]
[Trait("Category", "Integration")]
public sealed class SwissRoundOneDrawDevelopmentSeedTests(DevelopmentPostgresFixture fixture)
{
    [Fact]
    public async Task SwissReadyScenario_seed_has_published_draw_and_zero_roundsAsync()
    {
        var runner = fixture.Services.GetRequiredService<ScenarioRunner>();
        await runner.ResetAndRunAsync([SeedSpec.Parse("swiss-ready")]);

        using var scope = fixture.Services.CreateScope();
        var stage = await LoadSingleSwissStageAsync(scope);
        stage.Status.Should().Be(StageStatus.Ready);
        stage.Matchdays.Should().BeEmpty();
        stage.Draws.Should().ContainSingle(draw =>
            draw.Kind == DrawResolutionKind.Swiss && draw.Status == DrawStatus.Published);
    }

    [Fact]
    public async Task Swiss8X3Scenario_prepared_has_published_draw_before_roundsAsync()
    {
        var runner = fixture.Services.GetRequiredService<ScenarioRunner>();
        await runner.ResetAndRunAsync([SeedSpec.Parse("swiss-8x3:prepared")]);

        using var scope = fixture.Services.CreateScope();
        var stage = await LoadSingleSwissStageAsync(scope);
        stage.Matchdays.Should().BeEmpty();
        stage.Draws.Should().Contain(draw =>
            draw.Kind == DrawResolutionKind.Swiss && draw.Status == DrawStatus.Published);
    }

    [Fact]
    public async Task ScenarioOrchestration_swiss_8x3_running_consumed_published_drawAsync()
    {
        // SeedLifecycle.ApplySwissProgress + ScenarioOrchestration.PlayMatches — no separate seed id.
        var runner = fixture.Services.GetRequiredService<ScenarioRunner>();
        await runner.ResetAndRunAsync([SeedSpec.Parse("swiss-8x3:running")]);

        using var scope = fixture.Services.CreateScope();
        var stage = await LoadSingleSwissStageAsync(scope);
        stage.Matchdays.Should().NotBeEmpty();
        stage.Draws.Should().Contain(draw =>
            draw.Kind == DrawResolutionKind.Swiss && draw.Status == DrawStatus.Published);
    }

    private static async Task<Stage> LoadSingleSwissStageAsync(IServiceScope scope)
    {
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var list = await competitions.ListAsync();
        var summary = list.Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        var stageId = competition!.StageIds.Should().ContainSingle().Subject;
        var stage = await stages.GetByIdForUpdateAsync(stageId);
        stage.Should().NotBeNull();
        stage!.IsSwiss.Should().BeTrue();
        return stage;
    }
}
