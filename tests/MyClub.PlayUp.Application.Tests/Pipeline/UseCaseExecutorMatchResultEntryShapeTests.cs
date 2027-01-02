// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutorMatchResultEntryShapeTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using Moq;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Matches;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Pipeline;

public sealed class UseCaseExecutorMatchResultEntryShapeTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 28, 18, 0, 0, TimeSpan.Zero));

    [Fact]
    [SuppressMessage("Roslynator", "RCS1021:Convert lambda expression body to expression body", Justification = "Test")]
    public async Task FinishMatchFromEntryAsync_faults_task_when_result_type_unknownAsync()
    {
        var executor = CreateStrictExecutor();
        var entry = new MatchResultEntry((ResultType)99, 1, 0);
        Task? task = null;
        var synchronousException = Record.Exception(() =>
        {
            task = executor.FinishMatchFromEntryAsync(MatchId.New(), entry, expectedRunningScore: null);
        });

        synchronousException.Should().BeNull();
        task!.IsFaulted.Should().BeTrue();
        var awaitFaulted = async () => await task!.ConfigureAwait(false);
        (await awaitFaulted.Should().ThrowAsync<DomainException>())
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }

    [SuppressMessage("Roslynator", "RCS1021:Convert lambda expression body to expression body", Justification = "Test")]
    [Fact]
    public async Task CorrectMatchResultFromEntryAsync_faults_task_when_shootout_partialAsync()
    {
        var executor = CreateStrictExecutor();
        var entry = new MatchResultEntry(ResultType.Played, 1, 0, PenaltyShootoutHomeGoals: 5);
        Task? task = null;
        var synchronousException = Record.Exception(() =>
        {
            var expected = new MatchResultExpectation(ResultType.Played, 1, 0, false, null, null, Guid.NewGuid(), Guid.NewGuid());
            task = executor.CorrectMatchResultFromEntryAsync(MatchId.New(), entry, expected);
        });

        synchronousException.Should().BeNull();
        task!.IsFaulted.Should().BeTrue();
        var awaitFaulted = async () => await task!.ConfigureAwait(false);
        (await awaitFaulted.Should().ThrowAsync<DomainException>())
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }

    private UseCaseExecutor CreateStrictExecutor() =>
        UseCaseExecutorTestFactory.Create(
            new Mock<IStageRepository>(MockBehavior.Strict),
            new Mock<IMatchRepository>(MockBehavior.Strict),
            new Mock<ICompetitionRepository>(MockBehavior.Strict),
            new Mock<IUnitOfWork>(MockBehavior.Strict),
            _clock,
            stageSchedules: new Mock<IStageScheduleRepository>(MockBehavior.Strict),
            stageDraws: new Mock<IStageDrawsRepository>(MockBehavior.Strict),
            stageStandingPenalties: new Mock<IStageStandingPenaltiesRepository>(MockBehavior.Strict));
}
