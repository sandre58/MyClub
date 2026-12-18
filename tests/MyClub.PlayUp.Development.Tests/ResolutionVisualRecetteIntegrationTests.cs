// -----------------------------------------------------------------------
// <copyright file="ResolutionVisualRecetteIntegrationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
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
public sealed class ResolutionVisualRecetteIntegrationTests(DevelopmentPostgresFixture fixture)
{
    [Fact]
    public async Task Resolution_visual_states_survive_a_PostgreSQL_round_tripAsync()
    {
        var runner = fixture.Services.GetRequiredService<ScenarioRunner>();
        await runner.ResetAndRunAsync([SeedSpec.Parse(ResolutionVisualRecetteNames.ScenarioId)]);
        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();

        var listed = await competitions.ListAsync();
        listed.Select(competition => competition.Name.Value).Should().BeEquivalentTo(ResolutionVisualRecetteChecks.Names);
        foreach (var summary in listed)
        {
            var competition = (await competitions.GetByIdForUpdateAsync(summary.Id))!;
            var stageList = new List<Stage>();
            var matchList = new List<Match>();
            foreach (var stageId in competition.StageIds)
            {
                stageList.Add((await stages.GetByIdForUpdateAsync(stageId))!);
                matchList.AddRange(await matches.ListByStageForUpdateAsync(stageId));
            }

            ResolutionVisualRecetteChecks.Check(competition, stageList, matchList);
        }
    }
}
