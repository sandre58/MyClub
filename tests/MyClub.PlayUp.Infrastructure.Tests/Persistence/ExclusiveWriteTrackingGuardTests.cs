// -----------------------------------------------------------------------
// <copyright file="ExclusiveWriteTrackingGuardTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

public sealed class ExclusiveWriteTrackingGuardTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 18, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    [SuppressMessage("ReSharper", "AccessToDisposedClosure", Justification = "Asserting on a captured disposable scope.")]
    public async Task ExecuteExclusive_throws_when_a_stage_is_already_trackedAsync()
    {
        await using var context = PlayUpInMemory.CreateContext();
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Poules"),
            SampleRegulations.Standard(),
            _clock);
        _ = context.Attach(stage);

        var act = () => ((IUnitOfWork)context).ExecuteExclusiveAsync(
            stage.CompetitionId,
            _ => Task.CompletedTask);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    [SuppressMessage("ReSharper", "AccessToDisposedClosure", Justification = "Asserting on a captured disposable scope.")]
    public async Task ExecuteExclusive_throws_when_a_match_is_already_trackedAsync()
    {
        await using var context = PlayUpInMemory.CreateContext();
        var competitionId = CompetitionId.New();
        var match = Match.Create(competitionId, StageId.New(), null, null, _clock);
        _ = context.Attach(match);

        var act = () => ((IUnitOfWork)context).ExecuteExclusiveAsync(
            competitionId,
            _ => Task.CompletedTask);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    [SuppressMessage("ReSharper", "AccessToDisposedClosure", Justification = "Asserting on a captured disposable scope.")]
    public async Task ExecuteExclusive_throws_when_a_competition_is_already_trackedAsync()
    {
        await using var context = PlayUpInMemory.CreateContext();
        var competition = Competition.Create(
            new CompetitionName("Guard"),
            SampleRegulations.Standard(),
            _clock);
        _ = context.Attach(competition);

        var act = () => ((IUnitOfWork)context).ExecuteExclusiveAsync(
            competition.Id,
            _ => Task.CompletedTask);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    [SuppressMessage("ReSharper", "AccessToDisposedClosure", Justification = "Asserting on a captured disposable scope.")]
    public async Task ExecuteExclusive_throws_when_a_stage_schedule_is_already_trackedAsync()
    {
        await using var context = PlayUpInMemory.CreateContext();
        var competitionId = CompetitionId.New();
        var schedule = new StageSchedule(StageId.New());
        _ = context.Attach(schedule);

        var act = () => ((IUnitOfWork)context).ExecuteExclusiveAsync(
            competitionId,
            _ => Task.CompletedTask);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    [SuppressMessage("ReSharper", "AccessToDisposedClosure", Justification = "Asserting on a captured disposable scope.")]
    public async Task ExecuteExclusive_throws_when_stage_standing_penalties_are_already_trackedAsync()
    {
        await using var context = PlayUpInMemory.CreateContext();
        var competitionId = CompetitionId.New();
        var penalties = new StageStandingPenalties(StageId.New());
        _ = context.Attach(penalties);

        var act = () => ((IUnitOfWork)context).ExecuteExclusiveAsync(
            competitionId,
            _ => Task.CompletedTask);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task ClearTrackedChanges_lets_the_next_exclusive_write_startAsync()
    {
        await using var context = PlayUpInMemory.CreateContext();
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Poules"),
            SampleRegulations.Standard(),
            _clock);
        _ = context.Attach(stage);
        ((IUnitOfWork)context).ClearTrackedChanges();
        var ran = false;

        await ((IUnitOfWork)context).ExecuteExclusiveAsync(
            stage.CompetitionId,
            _ =>
            {
                ran = true;
                return Task.CompletedTask;
            });

        ran.Should().BeTrue();
    }
}
