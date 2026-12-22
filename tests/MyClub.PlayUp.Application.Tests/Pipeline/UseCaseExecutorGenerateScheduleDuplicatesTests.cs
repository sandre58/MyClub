// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutorGenerateScheduleDuplicatesTests.cs" company="Stéphane ANDRE">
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

public sealed class UseCaseExecutorGenerateScheduleDuplicatesTests
{
    private static readonly DateTimeOffset H0 = new(2026, 9, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GenerateScheduleAsync_rejects_duplicate_resource_ids_before_stage_or_match_loadAsync()
    {
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var executor = CreateExecutor(stages, matches);
        var resourceId = Guid.CreateVersion7();

        var act = async () => await executor.GenerateScheduleAsync(
            StageId.New(),
            H0,
            H0.AddDays(7),
            granularityMinutes: 5,
            timeZoneId: "Europe/Paris",
            targetMatchIds: null,
            resourceIds: [resourceId, resourceId],
            matchDurationMinutes: 90);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.ScheduleRequestDuplicateId);
        exception.Which.Reasons.Should().ContainSingle().Which.Should().Contain(resourceId.ToString());

        matches.Verify(
            repository => repository.ListByStageForUpdateAsync(It.IsAny<StageId>(), It.IsAny<CancellationToken>()),
            Times.Never);
        stages.Verify(
            repository => repository.GetByIdForUpdateAsync(It.IsAny<StageId>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GenerateScheduleAsync_rejects_duplicate_target_ids_before_stage_or_match_loadAsync()
    {
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var executor = CreateExecutor(stages, matches);
        var matchId = Guid.CreateVersion7();

        var act = async () => await executor.GenerateScheduleAsync(
            StageId.New(),
            H0,
            H0.AddDays(7),
            granularityMinutes: 5,
            timeZoneId: "Europe/Paris",
            targetMatchIds: [matchId, matchId],
            resourceIds: [Guid.CreateVersion7()],
            matchDurationMinutes: 90);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.ScheduleRequestDuplicateId);
        exception.Which.Reasons.Should().ContainSingle().Which.Should().Contain(matchId.ToString());

        matches.Verify(
            repository => repository.ListByStageForUpdateAsync(It.IsAny<StageId>(), It.IsAny<CancellationToken>()),
            Times.Never);
        stages.Verify(
            repository => repository.GetByIdForUpdateAsync(It.IsAny<StageId>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GenerateScheduleAsync_reports_duplicates_before_placement_limitsAsync()
    {
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var executor = CreateExecutor(stages, matches);
        var resourceId = Guid.CreateVersion7();

        // One-minute grid over 400 days exceeds the limits; the duplicate must still be the reported error.
        var act = async () => await executor.GenerateScheduleAsync(
            StageId.New(),
            H0,
            H0.AddDays(400),
            granularityMinutes: 1,
            timeZoneId: "Europe/Paris",
            targetMatchIds: null,
            resourceIds: [resourceId, resourceId],
            matchDurationMinutes: 90);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.ScheduleRequestDuplicateId);
    }

    [Fact]
    public async Task GenerateScheduleAsync_ignores_null_target_list_when_checking_duplicatesAsync()
    {
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(It.IsAny<StageId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Stage?)null);
        var executor = CreateExecutor(stages, matches);

        // Distinct resources and no explicit targets: the duplicate check passes and the stage lookup runs.
        var act = async () => await executor.GenerateScheduleAsync(
            StageId.New(),
            H0,
            H0.AddDays(7),
            granularityMinutes: 5,
            timeZoneId: "Europe/Paris",
            targetMatchIds: null,
            resourceIds: [Guid.CreateVersion7(), Guid.CreateVersion7()],
            matchDurationMinutes: 90);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().NotBe(ApplicationErrorCodes.ScheduleRequestDuplicateId);
        stages.Verify(
            repository => repository.GetByIdForUpdateAsync(It.IsAny<StageId>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    private static UseCaseExecutor CreateExecutor(Mock<IStageRepository> stages, Mock<IMatchRepository> matches) =>
        new(
            stages.Object,
            matches.Object,
            new Mock<ICompetitionRepository>(MockBehavior.Strict).Object,
            new Mock<IUnitOfWork>(MockBehavior.Strict).Object,
            new FakeClock(H0),
            AlwaysExistingMedia.Instance,
            VersionSevenIdentityGenerator.Instance,
            new SystemRandomSource(),
            NullLogger<UseCaseExecutor>.Instance);
}
