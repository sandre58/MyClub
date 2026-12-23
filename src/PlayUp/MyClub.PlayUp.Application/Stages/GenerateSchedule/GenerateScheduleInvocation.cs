// -----------------------------------------------------------------------
// <copyright file="GenerateScheduleInvocation.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Host-facing GenerateSchedule parameters validated before repository loads.
/// </summary>
public sealed record GenerateScheduleInvocation(
    DateTimeOffset HorizonStart,
    DateTimeOffset HorizonEnd,
    int GranularityMinutes,
    IReadOnlyList<Guid>? TargetMatchIds,
    IReadOnlyList<Guid> ResourceIds,
    int MatchDurationMinutes)
{
    /// <summary>
    /// Validates duplicates, resources and static limits without stage or match data.
    /// </summary>
    public void EnsureValidBeforeLoad()
    {
        ArgumentNullException.ThrowIfNull(ResourceIds);
        if (ResourceIds.Count == 0)
        {
            throw new ApplicationFailureException(
                "GenerateSchedule requires at least one resource.",
                ApplicationErrorCodes.ScheduleGenerationFailure);
        }

        var duplicateViolations = ScheduleRequestDuplicates.Find(TargetMatchIds, ResourceIds);
        if (duplicateViolations.Count > 0)
        {
            throw new ApplicationFailureException(
                "GenerateSchedule request repeats an id.",
                ApplicationErrorCodes.ScheduleRequestDuplicateId,
                duplicateViolations);
        }

        var staticLimitViolations = ScheduleGenerationLimits.CheckStaticInputs(
            HorizonStart,
            HorizonEnd,
            GranularityMinutes,
            MatchDurationMinutes);
        if (staticLimitViolations.Count > 0)
        {
            throw new ApplicationFailureException(
                "GenerateSchedule request exceeds the generation limits.",
                ApplicationErrorCodes.ScheduleGenerationLimitExceeded,
                staticLimitViolations);
        }
    }

    /// <summary>
    /// Validates candidate placement limits once target and resource counts are known.
    /// </summary>
    public void EnsureValidPlacementLimits(int targetCount)
    {
        var placementLimitViolations = ScheduleGenerationLimits.CheckCandidatePlacementLimits(
            HorizonStart,
            HorizonEnd,
            GranularityMinutes,
            MatchDurationMinutes,
            targetCount,
            ResourceIds.Count);
        if (placementLimitViolations.Count > 0)
        {
            throw new ApplicationFailureException(
                "GenerateSchedule request exceeds the generation limits.",
                ApplicationErrorCodes.ScheduleGenerationLimitExceeded,
                placementLimitViolations);
        }
    }
}
