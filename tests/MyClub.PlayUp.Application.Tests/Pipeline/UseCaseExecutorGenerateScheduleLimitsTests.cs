// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutorGenerateScheduleLimitsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Pipeline;

public sealed class UseCaseExecutorGenerateScheduleLimitsTests
{
    private static readonly DateTimeOffset H0 = new(2026, 9, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GenerateScheduleAsync_rejects_static_limits_before_stage_or_match_loadAsync()
    {
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        var executor = new UseCaseExecutor(
            stages.Object,
            matches.Object,
            competitions.Object,
            unitOfWork.Object,
            new FakeClock(H0),
            AlwaysExistingMedia.Instance,
            VersionSevenIdentityGenerator.Instance,
            new SystemRandomSource(),
            NullLogger<UseCaseExecutor>.Instance);

        var act = async () => await executor.GenerateScheduleAsync(
            StageId.New(),
            H0,
            H0.AddDays(7),
            granularityMinutes: 1,
            timeZoneId: "Europe/Paris",
            targetMatchIds: null,
            resourceIds: [Guid.CreateVersion7()],
            matchDurationMinutes: 90);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.ScheduleGenerationLimitExceeded);

        matches.Verify(
            repository => repository.ListByStageForUpdateAsync(It.IsAny<StageId>(), It.IsAny<CancellationToken>()),
            Times.Never);
        stages.Verify(
            repository => repository.GetByIdForUpdateAsync(It.IsAny<StageId>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
