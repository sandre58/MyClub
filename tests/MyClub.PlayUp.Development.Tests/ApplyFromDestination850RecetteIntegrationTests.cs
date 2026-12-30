// -----------------------------------------------------------------------
// <copyright file="ApplyFromDestination850RecetteIntegrationTests.cs" company="Stéphane ANDRE">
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
public sealed class ApplyFromDestination850RecetteIntegrationTests(DevelopmentPostgresFixture fixture)
{
    [Fact]
    public async Task Apply_from_destination_850_states_match_structure_and_overview_readsAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse(ApplyFromDestination850RecetteNames.ScenarioId)]);
        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();

        var listed = await competitions.ListAsync();
        listed.Select(competition => competition.Name.Value).Should().BeEquivalentTo(ApplyFromDestination850RecetteChecks.Names);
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

            ApplyFromDestination850RecetteChecks.Check(
                competition,
                stageList,
                await scope.LoadDrawsAsync(stageList),
                matchList);
        }
    }
}
