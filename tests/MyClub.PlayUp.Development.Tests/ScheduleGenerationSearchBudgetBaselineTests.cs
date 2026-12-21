// -----------------------------------------------------------------------
// <copyright file="ScheduleGenerationSearchBudgetBaselineTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;
using FluentAssertions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Scheduling;
using Xunit;
using Xunit.Abstractions;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// Issue #356: pathological unsolvable generation must finish under the production search budget (no hung request).
/// </summary>
[Trait("Category", "Integration")]
[Trait("Category", "PerformanceBaseline")]
public sealed class ScheduleGenerationSearchBudgetBaselineTests(ITestOutputHelper output)
{
    private const int WeekMinutes = 7 * 24 * 60;
    private const int IssueTargetCount = 30;
    private const int IssueAvailabilityMinutes = 600;
    private static readonly DateTimeOffset H0 = new(2026, 8, 13, 10, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Shared CI ceiling for the issue-sized unsolvable case with the HTTP step budget (2,000,000).
    /// Local runs are typically a few seconds; this guards against regressions to unbounded search.
    /// </summary>
    private static readonly TimeSpan CompletionCeiling = TimeSpan.FromSeconds(45);

    [Fact]
    public void Baseline_issue_sized_unsolvable_request_completes_within_search_budget()
    {
        var resources = Enumerable.Range(0, 4).Select(_ => ResourceId.New()).ToArray();
        var targets = Enumerable.Range(0, IssueTargetCount).Select(_ => MatchId.New()).ToArray();
        var request = new SchedulingRequest(
            new Horizon(H0, H0.AddMinutes(WeekMinutes)),
            new TimeGranularity(5),
            "UTC",
            [.. targets.Select(id => new MatchSchedulingContext(id, new SchedulingDuration(90)))],
            [.. resources.Select(id => new ResourceSchedulingContext(id, [new TimeWindow(H0, H0.AddMinutes(IssueAvailabilityMinutes))]))],
            Schedule.Empty,
            targets,
            searchBudget: ScheduleGenerationLimits.SearchBudget);

        var stopwatch = Stopwatch.StartNew();
        var result = ScheduleGenerator.Generate(request);
        stopwatch.Stop();

        output.WriteLine(
            $"issue-356 unsolvable schedule generation: outcome={result.Outcome}, elapsed={stopwatch.Elapsed.TotalMilliseconds:F0} ms, budget={ScheduleGenerationLimits.SearchStepBudget} steps");

        result.Outcome.Should().Be(SchedulingOutcome.NoSolution);
        stopwatch.Elapsed.Should().BeLessThan(
            CompletionCeiling,
            "the production search budget must bound CPU time for the #356 reproduction case");
    }
}
