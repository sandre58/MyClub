// -----------------------------------------------------------------------
// <copyright file="SwissHostTestSeed.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;

namespace MyClub.PlayUp.Host.Tests;

internal static class SwissHostTestSeed
{
    internal static async Task<StageId> SeedReadySwissWithPublishedDrawAsync(
        PlayUpWebApplicationFactory factory,
        FakeClock clock,
        int participantCount = 4,
        int roundCount = 3)
    {
        var (competition, stage) = BuildReadySwiss(competitionName: "Swiss Host", clock, participantCount, roundCount);
        competition.Prepare(clock);
        competition.Start(clock);

        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        competitions.Add(competition);
        stages.Add(stage);
        await unitOfWork.SaveChangesAsync();
        return stage.Id;
    }

    internal static async Task<StageId> SeedRunningSwissWithPublishedDrawAsync(
        PlayUpWebApplicationFactory factory,
        FakeClock clock,
        int participantCount = 4,
        int roundCount = 3)
    {
        var (competition, stage) = BuildReadySwiss(competitionName: "Swiss Host", clock, participantCount, roundCount);
        stage.Start(clock, []);
        competition.Prepare(clock);
        competition.Start(clock);

        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        competitions.Add(competition);
        stages.Add(stage);
        await unitOfWork.SaveChangesAsync();
        return stage.Id;
    }

    private static (Competition Competition, Stage Stage) BuildReadySwiss(
        string competitionName,
        FakeClock clock,
        int participantCount,
        int roundCount)
    {
        var competition = CreateCompetition.Execute(competitionName, clock);
        for (var i = 0; i < participantCount; i++)
        {
            AddEntry.Execute(competition, $"T{i}", clock);
        }

        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), clock);
        stage.SetSwissSettings(new SwissSettings(roundCount));
        competition.AddStage(stage.Id, clock);
        StageLifecycleTestSupport.EnsureReadyForMaterialize(competition, stage, [stage], clock);
        SwissRoundOneDrawTestSupport.CreatePublishRandomDraw(competition, stage, [stage], clock);
        return (competition, stage);
    }
}
