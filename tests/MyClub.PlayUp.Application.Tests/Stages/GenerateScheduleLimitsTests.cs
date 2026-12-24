// -----------------------------------------------------------------------
// <copyright file="GenerateScheduleLimitsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Scheduling;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class GenerateScheduleLimitsTests
{
    private static readonly DateTimeOffset H0 = new(2026, 9, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 13, 16, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Issue_sized_request_is_within_limits()
    {
        var reasons = ScheduleGenerationLimitsTestSupport.Check(H0, H0.AddDays(7), 5, 90, targetCount: 30, resourceCount: 4);

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Horizon_of_exactly_the_maximum_days_is_accepted()
    {
        var reasons = ScheduleGenerationLimitsTestSupport.Check(
            H0,
            H0.AddDays(ScheduleGenerationLimits.MaximumHorizonDays),
            60,
            90,
            targetCount: 1,
            resourceCount: 1);

        reasons.Should().BeEmpty();
    }

    public static TheoryData<int, int, int> OutOfRangeScheduleLimitInputs => new()
    {
        { 4, 90, 7 },
        { 5, 0, 7 },
        { 5, 1441, 7 },
        { 60, 90, 367 }
    };

    [Theory]
    [MemberData(nameof(OutOfRangeScheduleLimitInputs))]
    public void Out_of_range_inputs_are_rejected(int granularityMinutes, int matchDurationMinutes, int horizonDays)
    {
        var reasons = ScheduleGenerationLimitsTestSupport.Check(
            H0,
            H0.AddDays(horizonDays),
            granularityMinutes,
            matchDurationMinutes,
            targetCount: 1,
            resourceCount: 1);

        reasons.Should().ContainSingle();
    }

    [Fact]
    public void Too_many_candidate_placements_are_rejected()
    {
        // One year on a 5-minute grid ≈ 105,000 starts × 10 resources × 30 targets.
        var reasons = ScheduleGenerationLimitsTestSupport.Check(H0, H0.AddDays(365), 5, 90, targetCount: 30, resourceCount: 10);

        reasons.Should().ContainSingle().Which.Should().Contain("2000000");
    }

    [Fact]
    public void Execute_propagates_search_limit_reached()
    {
        var (stage, first, second) = CreateStageWithTwoMatches();
        var schedule = new StageSchedule(stage.Id);
        var resource = ResourceId.New();

        var result = GenerateSchedule.Execute(
            new GenerateScheduleInput(
                stage,
                schedule.Placements,
                [first, second],
                new Horizon(H0, H0.AddHours(8)),
                new TimeGranularity(60),
                [MatchContext(first), MatchContext(second)],
                [new ResourceSchedulingContext(resource, [new TimeWindow(H0, H0.AddHours(8))])],
                SearchBudget: new SearchBudget(1)));

        result.Outcome.Should().Be(SchedulingOutcome.SearchLimitReached);
        result.IsSearchLimitReached.Should().BeTrue();
        result.IsSuccess.Should().BeFalse();
        result.IsNoSolution.Should().BeFalse();
        result.IsInvalidRequest.Should().BeFalse();
        schedule.Placements.Should().BeEmpty();
    }

    [Fact]
    public void Horizon_shorter_than_match_duration_skips_candidate_placement_limit()
    {
        var reasons = ScheduleGenerationLimitsTestSupport.Check(
            H0,
            H0.AddMinutes(30),
            granularityMinutes: 5,
            matchDurationMinutes: 90,
            targetCount: 30,
            resourceCount: 10);

        reasons.Should().BeEmpty(
            "candidate placement count is not computed when the horizon cannot host a full match");
    }

    [Fact]
    public void Execute_cancelled_token_throws_operation_canceled()
    {
        var (stage, first, second) = CreateStageWithTwoMatches();
        var schedule = new StageSchedule(stage.Id);
        var resource = ResourceId.New();
        var cancelled = new CancellationToken(canceled: true);

        var act = () => GenerateSchedule.Execute(
            new GenerateScheduleInput(
                stage,
                schedule.Placements,
                [first, second],
                new Horizon(H0, H0.AddHours(8)),
                new TimeGranularity(60),
                [MatchContext(first), MatchContext(second)],
                [new ResourceSchedulingContext(resource, [new TimeWindow(H0, H0.AddHours(8))])]),
            cancelled);

        act.Should().Throw<OperationCanceledException>();
    }

    private static MatchSchedulingContext MatchContext(MatchId matchId) =>
        new(matchId, new SchedulingDuration(90));

    private (Stage Stage, MatchId First, MatchId Second) CreateStageWithTwoMatches()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("League"), SampleRegulations.Standard(), _clock);
        var matchday = stage.AddMatchday(1, _clock);
        var f1 = stage.AddFixture(matchday.Id, _clock);
        var f2 = stage.AddFixture(matchday.Id, _clock);
        var m1 = MatchId.New();
        var m2 = MatchId.New();
        stage.AttachMatch(f1.Id, m1, legIndex: 1, _clock);
        stage.AttachMatch(f2.Id, m2, legIndex: 1, _clock);
        return (stage, m1, m2);
    }
}
