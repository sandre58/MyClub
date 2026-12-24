// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutorTestFactory.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Tests.Common;

/// <summary>
/// Builds <see cref="UseCaseExecutor"/> instances for unit tests with consistent port wiring.
/// </summary>
internal static class UseCaseExecutorTestFactory
{
    public static UseCaseExecutor Create(
        Mock<IStageRepository> stages,
        Mock<IMatchRepository> matches,
        Mock<ICompetitionRepository> competitions,
        Mock<IUnitOfWork> unitOfWork,
        IClock clock,
        Mock<IStageScheduleRepository>? stageSchedules = null,
        Mock<IStageDrawsRepository>? stageDraws = null,
        Mock<IStageStandingPenaltiesRepository>? stageStandingPenalties = null,
        IMediaReferenceChecker? mediaReferences = null,
        IIdentityGenerator? identities = null,
        IRandomSource? randomSource = null,
        ILogger<UseCaseExecutor>? logger = null)
    {
        stageSchedules ??= CreateDefaultStageSchedulesMock();
        stageDraws ??= CreateDefaultStageDrawsMock();
        stageStandingPenalties ??= CreateDefaultStageStandingPenaltiesMock();

        return new UseCaseExecutor(
            stages.Object,
            stageSchedules.Object,
            stageDraws.Object,
            stageStandingPenalties.Object,
            matches.Object,
            competitions.Object,
            unitOfWork.Object,
            clock,
            mediaReferences ?? AlwaysExistingMedia.Instance,
            identities ?? VersionSevenIdentityGenerator.Instance,
            randomSource ?? new SystemRandomSource(),
            logger ?? NullLogger<UseCaseExecutor>.Instance);
    }

    public static Mock<IStageScheduleRepository> CreateDefaultStageSchedulesMock()
    {
        var stageSchedules = new Mock<IStageScheduleRepository>(MockBehavior.Strict);
        stageSchedules
            .Setup(repository => repository.FindScheduleForUpdateAsync(It.IsAny<StageId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((StageId _, CancellationToken _) => null);
        stageSchedules
            .Setup(repository => repository.GetSchedulesForUpdateAsync(
                It.IsAny<IReadOnlyCollection<StageId>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageSchedule>());
        stageSchedules
            .Setup(repository => repository.GetSchedulesReadOnlyAsync(
                It.IsAny<IReadOnlyCollection<StageId>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageSchedule>());
        stageSchedules
            .Setup(repository => repository.AddSchedule(It.IsAny<StageSchedule>()));
        return stageSchedules;
    }

    public static Mock<IStageDrawsRepository> CreateDefaultStageDrawsMock() =>
        new Mock<IStageDrawsRepository>(MockBehavior.Loose).WithDraws();

    public static Mock<IStageStandingPenaltiesRepository> CreateDefaultStageStandingPenaltiesMock() =>
        new Mock<IStageStandingPenaltiesRepository>(MockBehavior.Strict).WithEmptyStandingPenalties();
}
