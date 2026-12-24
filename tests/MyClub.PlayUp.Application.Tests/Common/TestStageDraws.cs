// -----------------------------------------------------------------------
// <copyright file="TestStageDraws.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Collections.Concurrent;
using Moq;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Tests;

/// <summary>
/// Keeps one <see cref="StageDraws"/> per stage identity, so a whole scenario reads and writes the same draws.
/// </summary>
internal static class TestStageDraws
{
    private static readonly ConcurrentDictionary<StageId, StageDraws> Registry = new();

    public static IReadOnlyDictionary<StageId, StageDraws> Empty => new Dictionary<StageId, StageDraws>();

    public static void Use(Stage stage, StageDraws draws) => Registry[stage.Id] = draws;

    public static Mock<IStageDrawsRepository> WithDraws(this Mock<IStageDrawsRepository> drawsRepository)
    {
        drawsRepository
            .Setup(repository => repository.FindDrawsForUpdateAsync(It.IsAny<StageId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((StageId id, CancellationToken _) => Registry.GetValueOrDefault(id));
        drawsRepository
            .Setup(repository => repository.GetDrawsForUpdateAsync(
                It.IsAny<IReadOnlyCollection<StageId>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<StageId> ids, CancellationToken _) => Known(ids));
        drawsRepository
            .Setup(repository => repository.GetDrawsReadOnlyAsync(
                It.IsAny<IReadOnlyCollection<StageId>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<StageId> ids, CancellationToken _) => Known(ids));
        drawsRepository
            .Setup(repository => repository.AddDraws(It.IsAny<StageDraws>()))
            .Callback((StageDraws draws) => Registry[draws.Id] = draws);
        return drawsRepository;
    }

    public static Mock<IStageStandingPenaltiesRepository> WithEmptyStandingPenalties(
        this Mock<IStageStandingPenaltiesRepository> penaltiesRepository)
    {
        penaltiesRepository
            .Setup(repository => repository.FindStandingPenaltiesForUpdateAsync(
                It.IsAny<StageId>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((StageId _, CancellationToken _) => null);
        penaltiesRepository
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(
                It.IsAny<IReadOnlyCollection<StageId>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        penaltiesRepository
            .Setup(repository => repository.AddStandingPenalties(It.IsAny<StageStandingPenalties>()));
        return penaltiesRepository;
    }

    public static IReadOnlyDictionary<StageId, StageDraws> DrawsByStage(this IEnumerable<Stage> stages) =>
        stages.DistinctBy(stage => stage.Id).ToDictionary(stage => stage.Id, stage => stage.DrawsOf());

    private static Dictionary<StageId, StageDraws> Known(IEnumerable<StageId> ids) =>
        ids.Distinct().Where(Registry.ContainsKey).ToDictionary(id => id, id => Registry[id]);

    extension(Stage stage)
    {
        public IReadOnlyList<Draw> Draws => stage.DrawsOf().Draws;

        public Draw GetDraw(DrawId drawId) => stage.DrawsOf().GetDraw(drawId);

        public Draw? FindDraw(DrawId drawId) => stage.DrawsOf().FindDraw(drawId);

        public Draw CreateDraw(DrawResolutionKind kind, IClock clock) =>
            StageDrawService.CreateDraw(stage, stage.DrawsOf(), kind, clock);

        public Draw CreateDraw(DrawResolutionKind kind, DrawId drawId, IClock clock) =>
            StageDrawService.CreateDraw(stage, stage.DrawsOf(), kind, drawId, clock);

        public void ConfigureDrawInputs(
            DrawId drawId,
            DrawInputs inputs,
            DrawInputsIntent inputsIntent = DrawInputsIntent.Default) =>
            StageDrawService.ConfigureDrawInputs(stage, stage.DrawsOf(), drawId, inputs, inputsIntent);

        public void RecordDrawResolution(DrawId drawId, DrawResolution resolution, IClock clock) =>
            StageDrawService.RecordDrawResolution(stage, stage.DrawsOf(), drawId, resolution, clock);

        public void MarkDrawNoSolution(DrawId drawId, IClock clock) =>
            StageDrawService.MarkDrawNoSolution(stage, stage.DrawsOf(), drawId, clock);

        public void PublishDraw(DrawId drawId, IClock clock) =>
            StageDrawService.PublishDraw(stage, stage.DrawsOf(), drawId, clock);

        public void CancelDraw(DrawId drawId, IClock clock) =>
            StageDrawService.CancelDraw(stage, stage.DrawsOf(), drawId, clock);

        public void ReplaceDrawRules(DrawRules? drawRules, IClock clock) =>
            StageDrawService.ReplaceDrawRules(stage, stage.DrawsOf(), drawRules, clock);

        public StageDraws DrawsOf() => Registry.GetOrAdd(stage.Id, id => new StageDraws(id));
    }
}
