// -----------------------------------------------------------------------
// <copyright file="FreshnessActionsRecetteTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Development.Scenarios;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

[Collection("DevelopmentPostgres")]
[Trait("Category", "Integration")]
public sealed class FreshnessActionsRecetteTests(DevelopmentPostgresFixture fixture)
{
    [Fact]
    public async Task Scenario_shows_each_freshness_action_after_a_PostgreSQL_round_tripAsync()
    {
        var runner = fixture.Services.GetRequiredService<ScenarioRunner>();
        await runner.ResetAndRunAsync([SeedSpec.Parse(FreshnessActionsRecetteNames.ScenarioId)]);
        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stagesRepo = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matchesRepo = scope.ServiceProvider.GetRequiredService<IMatchRepository>();

        var listed = await competitions.ListAsync();
        var competition = (await competitions.GetByIdForUpdateAsync(
            listed.Single(item => item.Name.Value == FreshnessActionsRecetteNames.Competition).Id))!;
        var stages = new List<Stage>();
        var matches = new List<Match>();
        foreach (var stageId in competition.StageIds)
        {
            stages.Add((await stagesRepo.GetByIdForUpdateAsync(stageId))!);
            matches.AddRange(await matchesRepo.ListByStageForUpdateAsync(stageId));
        }

        FreshnessActionsRecetteChecks.Check(competition, stages, matches);
    }
}
