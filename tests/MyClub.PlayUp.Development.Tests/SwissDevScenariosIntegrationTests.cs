// -----------------------------------------------------------------------
// <copyright file="SwissDevScenariosIntegrationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

[Collection("DevelopmentPostgres")]
[Trait("Category", "Integration")]
public sealed class SwissDevScenariosIntegrationTests(DevelopmentPostgresFixture fixture)
{
    [Theory]
    [InlineData("swiss-draft-empty", CompetitionStatus.Draft, StageStatus.Draft, 8, 0, 0, 4)]
    [InlineData("swiss-ready-odd-7", CompetitionStatus.Ready, StageStatus.Ready, 7, 0, 0, 3)]
    [InlineData("swiss-ready-manual-partial", CompetitionStatus.Ready, StageStatus.Ready, 8, 2, 0, 4)]
    [InlineData("swiss-ready-cases-full", CompetitionStatus.Ready, StageStatus.Ready, 8, 8, 0, 4)]
    [InlineData("swiss-ready-partial-matches", CompetitionStatus.Ready, StageStatus.Ready, 8, 2, 1, 4)]
    [InlineData("swiss-ready-r1-complete", CompetitionStatus.Ready, StageStatus.Ready, 8, 8, 4, 4)]
    [InlineData("swiss-running-r1-unplayed", CompetitionStatus.Running, StageStatus.Running, 8, 8, 4, 4)]
    [InlineData("swiss-running-r1-complete", CompetitionStatus.Running, StageStatus.Running, 8, 8, 4, 4)]
    [InlineData("swiss-suspended", CompetitionStatus.Suspended, StageStatus.Suspended, 8, 8, 8, 4)]
    public async Task Swiss_dev_scenario_reaches_expected_stateAsync(
        string scenarioId,
        CompetitionStatus competitionStatus,
        StageStatus stageStatus,
        int expectedSlots,
        int expectedFilledSlots,
        int expectedMatches,
        int expectedPairs)
    {
        var runner = fixture.Services.GetRequiredService<ScenarioRunner>();
        await runner.ResetAndRunAsync([SeedSpec.Parse(scenarioId)]);

        using var scope = fixture.Services.CreateScope();
        var (competition, stage, matches) = await LoadPrimaryAsync(scope);

        competition.Status.Should().Be(competitionStatus);
        stage.Status.Should().Be(stageStatus);
        stage.IsSwiss.Should().BeTrue();
        stage.SwissSettings.Should().NotBeNull();
        stage.SwissSettings!.TeamCount.Should().Be(expectedSlots);
        stage.Slots.Should().HaveCount(expectedSlots);
        stage.BracketPairs.Should().HaveCount(expectedPairs);
        CountFilledSwissCases(stage).Should().Be(expectedFilledSlots);
        matches.Should().HaveCount(expectedMatches);

        if (scenarioId == "swiss-running-r1-unplayed")
        {
            matches.Should().OnlyContain(match => match.Status == MatchStatus.Scheduled);
        }

        if (scenarioId == "swiss-running-r1-complete")
        {
            matches.Should().HaveCount(4);
            matches.Should().OnlyContain(match => match.Status == MatchStatus.Finished);
            stage.Matchdays.Should().ContainSingle(md => md.Number == 1);
        }

        if (scenarioId == "swiss-suspended")
        {
            stage.Matchdays.Should().HaveCount(2);
            matches.Count(match => match.Status == MatchStatus.Finished).Should().BeGreaterThan(0);
            matches.Count(match => match.Status == MatchStatus.Scheduled).Should().BeGreaterThan(0);
        }
    }

    [Fact]
    public async Task Swiss_8x3_covers_mid_and_finished_progress_variantsAsync()
    {
        var runner = fixture.Services.GetRequiredService<ScenarioRunner>();

        await runner.ResetAndRunAsync([SeedSpec.Parse("swiss-8x3:running")]);
        using (var scope = fixture.Services.CreateScope())
        {
            var (competition, stage, matches) = await LoadPrimaryAsync(scope);
            competition.Status.Should().Be(CompetitionStatus.Running);
            stage.Matchdays.Should().HaveCount(2);
            matches.Should().HaveCount(8);
        }

        await runner.ResetAndRunAsync([SeedSpec.Parse("swiss-8x3:finished")]);
        using (var scope = fixture.Services.CreateScope())
        {
            var (competition, stage, matches) = await LoadPrimaryAsync(scope);
            competition.Status.Should().Be(CompetitionStatus.Completed);
            stage.Matchdays.Should().HaveCount(3);
            matches.Should().HaveCount(12);
        }
    }

    private static int CountFilledSwissCases(Stage stage) =>
        stage.Slots.Count(slot => slot.EntryId is not null);

    private static async Task<(Competition Competition, Stage Stage, IReadOnlyList<Match> Matches)>
        LoadPrimaryAsync(IServiceScope scope)
    {
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(competition!.StageIds[0]);
        stage.Should().NotBeNull();
        var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
            .ListByStageForUpdateAsync(stage!.Id);
        return (competition, stage, matches);
    }
}
