// -----------------------------------------------------------------------
// <copyright file="ScheduleRequestDuplicates.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Detects repeated ids in a GenerateSchedule request before any load or engine call.
/// </summary>
internal static class ScheduleRequestDuplicates
{
    /// <summary>
    /// Returns one reason per repeated id in <paramref name="targetMatchIds"/> (only when it is non-empty,
    /// because an empty or null list means "all attached matches") and in <paramref name="resourceIds"/>.
    /// An empty result means the request has no duplicates.
    /// </summary>
    /// <param name="targetMatchIds">Requested target match ids, or <see langword="null"/>.</param>
    /// <param name="resourceIds">Requested resource ids.</param>
    /// <returns>Human-readable reasons, one per repeated id.</returns>
    public static IReadOnlyList<string> Find(IReadOnlyList<Guid>? targetMatchIds, IReadOnlyList<Guid> resourceIds)
    {
        var reasons = new List<string>();
        if (targetMatchIds is { Count: > 0 })
        {
            reasons.AddRange(Describe("targetMatchIds", targetMatchIds));
        }

        reasons.AddRange(Describe("resourceIds", resourceIds));
        return reasons;
    }

    private static IEnumerable<string> Describe(string field, IReadOnlyList<Guid> ids) =>
        ids.GroupBy(id => id)
            .Where(group => group.Count() > 1)
            .Select(group => $"{field} contains duplicate '{group.Key}'.");
}
