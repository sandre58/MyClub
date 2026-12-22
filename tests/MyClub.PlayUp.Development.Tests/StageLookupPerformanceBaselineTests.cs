// -----------------------------------------------------------------------
// <copyright file="StageLookupPerformanceBaselineTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;
using FluentAssertions;
using MyClub.PlayUp.Development.Tests.Diagnostics;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;
using Xunit.Abstractions;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// Domain in-memory guard for lazy <see cref="Stage"/> lookup indexes (#370).
/// Validates <see cref="Stage.ApplyMatchPlacements"/> stays linear on ~380 attached matches.
/// </summary>
[Trait("Category", "Integration")]
[Trait("Category", "PerformanceBaseline")]
public sealed class StageLookupPerformanceBaselineTests(ITestOutputHelper output)
{
    private const int AttachedMatchCount = 380;
    private const int WarmupCallCount = 2;
    private const int MeasuredCallCount = 9;

    /// <summary>
    /// Ceiling for median latency on indexed path (ms). A linear scan per lookup would exceed this on ~380 matches.
    /// </summary>
    private const int MedianLatencyCeilingMilliseconds = 75;

    private static readonly TimeSpan MedianLatencyCeiling =
        TimeSpan.FromMilliseconds(MedianLatencyCeilingMilliseconds);

    [Fact]
    public void Baseline_apply_match_placements_on_380_attached_matches_stays_sub_quadratic()
    {
        var (stage, placements, matchIds, resourceId) = BuildStageWithAttachedMatches(AttachedMatchCount);
        matchIds.Should().HaveCount(AttachedMatchCount);

        var measured = new List<TimeSpan>(MeasuredCallCount);
        var targets = matchIds.ToArray();
        var schedule = new StageSchedule(stage.Id);
        for (var callIndex = 0; callIndex < WarmupCallCount + MeasuredCallCount; callIndex++)
        {
            var sw = Stopwatch.StartNew();
            schedule.ApplyMatchPlacements(placements, targets, stage.AttachedMatchIds);
            sw.Stop();

            if (callIndex < WarmupCallCount)
            {
                continue;
            }

            measured.Add(sw.Elapsed);
        }

        schedule.Placements.Should().HaveCount(AttachedMatchCount);
        var median = PerformanceBaselineStatistics.Median(measured);
        WriteReport(measured, median);

        median.Should().BeLessThan(
            MedianLatencyCeiling,
            $"indexed ApplyMatchPlacements on {AttachedMatchCount} matches should stay under {MedianLatencyCeilingMilliseconds} ms median");
    }

    private static (
        Stage Stage,
        IReadOnlyList<MatchPlacement> Placements,
        IReadOnlyList<MatchId> MatchIds,
        ResourceId ResourceId) BuildStageWithAttachedMatches(int count)
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 9, 1, 10, 0, 0, TimeSpan.Zero));
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Large league"),
            StandardCompetitionRegulation(),
            clock);
        var matchday = stage.AddMatchday(1, clock);
        var resourceId = ResourceId.New();
        var kickoff = new DateTimeOffset(2026, 10, 1, 14, 0, 0, TimeSpan.Zero);

        var matchIds = new List<MatchId>(count);
        var placements = new List<MatchPlacement>(count);
        for (var index = 0; index < count; index++)
        {
            var fixture = stage.AddFixture(matchday.Id, clock);
            var matchId = MatchId.New();
            stage.AttachMatch(fixture.Id, matchId, 1, clock);
            matchIds.Add(matchId);
            placements.Add(new MatchPlacement(matchId, kickoff.AddMinutes(index), resourceId));
        }

        return (stage, placements, matchIds, resourceId);
    }

    private static Regulation StandardCompetitionRegulation() =>
        new(
            new EntryRules(2, EntryRules.DefaultMaximumTeams),
            new MatchRules(
                new MatchDuration(45, 2, 15),
                new AdministrativeResultPolicy(3, 0)),
            new StandingRules(
                new PointsPolicy(3, 1, 0),
                [
                    RankingCriterion.Points,
                    RankingCriterion.GoalDifference,
                    RankingCriterion.GoalsFor,
                    RankingCriterion.HeadToHead
                ]));

    private void WriteReport(List<TimeSpan> samples, TimeSpan median)
    {
        output.WriteLine(string.Empty);
        output.WriteLine($"Stage lookup baseline — ApplyMatchPlacements ({AttachedMatchCount} matches)");
        output.WriteLine(new string('-', 72));
        for (var index = 0; index < samples.Count; index++)
        {
            output.WriteLine($"  sample {index + 1}: {samples[index].TotalMilliseconds:F2} ms");
        }

        output.WriteLine($"  median: {median.TotalMilliseconds:F2} ms (ceiling {MedianLatencyCeilingMilliseconds} ms)");
    }
}
