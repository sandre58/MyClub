// -----------------------------------------------------------------------
// <copyright file="ScheduleGenerationLimitsTestSupport.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Stages;

namespace MyClub.PlayUp.TestKit;

/// <summary>
/// Test helper combining static and placement limit checks for schedule generation.
/// </summary>
public static class ScheduleGenerationLimitsTestSupport
{
    /// <summary>
    /// Returns the reasons why the inputs exceed the limits; empty when they are accepted.
    /// </summary>
    public static IReadOnlyList<string> Check(
        DateTimeOffset horizonStart,
        DateTimeOffset horizonEnd,
        int granularityMinutes,
        int matchDurationMinutes,
        int targetCount,
        int resourceCount) =>
        [
            .. ScheduleGenerationLimits.CheckStaticInputs(horizonStart, horizonEnd, granularityMinutes, matchDurationMinutes),
            .. ScheduleGenerationLimits.CheckCandidatePlacementLimits(
                horizonStart,
                horizonEnd,
                granularityMinutes,
                matchDurationMinutes,
                targetCount,
                resourceCount)
        ];
}
