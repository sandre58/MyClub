// -----------------------------------------------------------------------
// <copyright file="ScheduleExistingPlacements.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Scheduling;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Decides which current Stage placements constrain a GenerateSchedule request.
/// </summary>
/// <remarks>
/// Rules: placements of target matches are ignored (apply replaces them). Placements that do not overlap
/// the horizon are ignored. A placement that overlaps the horizon is kept as a fixed occupation only when it
/// lies fully inside the horizon and on a requested resource; otherwise it is a conflict and the request
/// must be rejected, so that a generated schedule never double-books a physical resource.
/// </remarks>
internal static class ScheduleExistingPlacements
{
    /// <summary>
    /// Splits the Stage placements into kept fixed assignments and conflict reasons.
    /// </summary>
    /// <param name="placements">Current Stage placements.</param>
    /// <param name="targetMatchIds">Matches being generated.</param>
    /// <param name="requestedResourceIds">Resources of the request.</param>
    /// <param name="horizonStart">Horizon start.</param>
    /// <param name="horizonEnd">Horizon end.</param>
    /// <param name="matchDuration">Duration used for every match in the request.</param>
    /// <returns>The kept assignments and one reason per conflicting placement.</returns>
    public static (IReadOnlyList<ScheduleAssignment> Kept, IReadOnlyList<string> Conflicts) Partition(
        IReadOnlyList<MatchPlacement> placements,
        IReadOnlySet<MatchId> targetMatchIds,
        IReadOnlySet<ResourceId> requestedResourceIds,
        DateTimeOffset horizonStart,
        DateTimeOffset horizonEnd,
        TimeSpan matchDuration)
    {
        var kept = new List<ScheduleAssignment>();
        var conflicts = new List<string>();
        foreach (var placement in placements)
        {
            if (targetMatchIds.Contains(placement.MatchId))
            {
                continue;
            }

            var end = placement.Start + matchDuration;
            if (end <= horizonStart || placement.Start >= horizonEnd)
            {
                continue;
            }

            if (!requestedResourceIds.Contains(placement.ResourceId))
            {
                conflicts.Add($"Match '{placement.MatchId}' is placed on resource '{placement.ResourceId}', which is not in the request.");
            }
            else if (placement.Start < horizonStart || end > horizonEnd)
            {
                conflicts.Add($"Match '{placement.MatchId}' overlaps the horizon without being fully inside it.");
            }
            else
            {
                kept.Add(new ScheduleAssignment(placement.MatchId, placement.ResourceId, placement.Start));
            }
        }

        return (kept, conflicts);
    }
}
