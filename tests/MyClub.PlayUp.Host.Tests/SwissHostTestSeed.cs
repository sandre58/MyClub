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

    internal static async Task<(StageId StageId, Guid DrawId, Guid CompetitionId, Guid[] EntryIds)>
        SeedReadySwissWithDraftRandomDrawAsync(
            PlayUpWebApplicationFactory factory,
            FakeClock clock,
            int participantCount = 4,
            int roundCount = 3,
            int seed = 100)
    {
        var (competition, stage) = BuildReadySwissCore(
            competitionName: "Swiss draft host",
            clock,
            participantCount,
            roundCount,
            publishDraw: false);
        SwissRoundOneDrawTestSupport.CreateDraftRandomDraw(competition, stage, [stage], clock, seed: seed);
        var draw = stage.Draws.Single(candidate =>
            candidate is { Kind: DrawResolutionKind.Swiss, Status: DrawStatus.Draft });
        var entryIds = competition.Entries.Select(entry => entry.Id.Value).ToArray();

        competition.Prepare(clock);
        competition.Start(clock);

        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        competitions.Add(competition);
        stages.Add(stage);
        await unitOfWork.SaveChangesAsync();
        return (stage.Id, draw.Id.Value, competition.Id.Value, entryIds);
    }

    private static (Competition Competition, Stage Stage) BuildReadySwiss(
        string competitionName,
        FakeClock clock,
        int participantCount,
        int roundCount) =>
        BuildReadySwissCore(competitionName, clock, participantCount, roundCount, publishDraw: true);

    private static (Competition Competition, Stage Stage) BuildReadySwissCore(
        string competitionName,
        FakeClock clock,
        int participantCount,
        int roundCount,
        bool publishDraw)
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
        if (publishDraw)
        {
            SwissRoundOneDrawTestSupport.CreatePublishRandomDraw(competition, stage, [stage], clock);
        }

        return (competition, stage);
    }
}
