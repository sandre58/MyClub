// -----------------------------------------------------------------------
// <copyright file="ScheduleGenerationLimits.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Scheduling;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Input limits and search budget for HTTP-driven schedule generation. They bound memory (candidate domains)
/// and CPU (search steps) per request.
/// </summary>
public static class ScheduleGenerationLimits
{
    /// <summary>
    /// Gets the smallest accepted start grid step, in minutes.
    /// </summary>
    public const int MinimumGranularityMinutes = 5;

    /// <summary>
    /// Gets the match duration used when a request does not give one, in minutes.
    /// </summary>
    public const int DefaultMatchDurationMinutes = 90;

    /// <summary>
    /// Gets the smallest accepted match duration, in minutes.
    /// </summary>
    public const int MinimumMatchDurationMinutes = 1;

    /// <summary>
    /// Gets the largest accepted match duration, in minutes.
    /// </summary>
    public const int MaximumMatchDurationMinutes = 1440;

    /// <summary>
    /// Gets the longest accepted horizon, in days.
    /// </summary>
    public const int MaximumHorizonDays = 366;

    /// <summary>
    /// Gets the largest accepted number of candidate placements over all targets (targets × resources × starts).
    /// </summary>
    public const long MaximumTotalCandidates = 2_000_000;

    /// <summary>
    /// Gets the number of search steps after which generation stops with <see cref="SchedulingOutcome.SearchLimitReached"/>.
    /// </summary>
    public const long SearchStepBudget = 2_000_000;

    /// <summary>
    /// Gets the search budget applied to every HTTP-driven generation.
    /// </summary>
    public static SearchBudget SearchBudget { get; } = new(SearchStepBudget);

    /// <summary>
    /// Returns the reasons why the inputs exceed the limits; empty when they are accepted.
    /// </summary>
    /// <param name="horizonStart">Horizon start.</param>
    /// <param name="horizonEnd">Horizon end.</param>
    /// <param name="granularityMinutes">Start grid step in minutes.</param>
    /// <param name="matchDurationMinutes">Match duration in minutes.</param>
    /// <param name="targetCount">Number of matches to schedule.</param>
    /// <param name="resourceCount">Number of resources.</param>
    /// <returns>Human-readable reasons, in a stable order.</returns>
    public static IReadOnlyList<string> Check(
        DateTimeOffset horizonStart,
        DateTimeOffset horizonEnd,
        int granularityMinutes,
        int matchDurationMinutes,
        int targetCount,
        int resourceCount) =>
        [
            .. CheckStaticInputs(horizonStart, horizonEnd, granularityMinutes, matchDurationMinutes),
            .. CheckCandidatePlacementLimits(
                horizonStart,
                horizonEnd,
                granularityMinutes,
                matchDurationMinutes,
                targetCount,
                resourceCount)
        ];

    /// <summary>
    /// Validates horizon, granularity and match duration without needing attached matches or SQL locks.
    /// </summary>
    public static IReadOnlyList<string> CheckStaticInputs(
        DateTimeOffset horizonStart,
        DateTimeOffset horizonEnd,
        int granularityMinutes,
        int matchDurationMinutes)
    {
        var reasons = new List<string>();
        if (granularityMinutes < MinimumGranularityMinutes)
        {
            reasons.Add($"Granularity must be at least {MinimumGranularityMinutes} minutes.");
        }

        if (matchDurationMinutes is < MinimumMatchDurationMinutes or > MaximumMatchDurationMinutes)
        {
            reasons.Add($"Match duration must be between {MinimumMatchDurationMinutes} and {MaximumMatchDurationMinutes} minutes.");
        }

        var horizon = horizonEnd - horizonStart;
        if (horizon > TimeSpan.FromDays(MaximumHorizonDays))
        {
            reasons.Add($"Horizon must not exceed {MaximumHorizonDays} days.");
        }

        return reasons;
    }

    /// <summary>
    /// Validates candidate placement count once target and resource counts are known.
    /// </summary>
    public static IReadOnlyList<string> CheckCandidatePlacementLimits(
        DateTimeOffset horizonStart,
        DateTimeOffset horizonEnd,
        int granularityMinutes,
        int matchDurationMinutes,
        int targetCount,
        int resourceCount)
    {
        var horizon = horizonEnd - horizonStart;
        if (horizon < TimeSpan.FromMinutes(matchDurationMinutes))
        {
            return [];
        }

        var startsPerResource = ((long)(horizon - TimeSpan.FromMinutes(matchDurationMinutes)).TotalMinutes / granularityMinutes) + 1;
        var totalCandidates = (Int128)startsPerResource * resourceCount * targetCount;
        return totalCandidates > MaximumTotalCandidates
            ? [$"Targets × resources × start slots must not exceed {MaximumTotalCandidates} (requested {totalCandidates})."]
            : [];
    }
}
