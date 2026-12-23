// -----------------------------------------------------------------------
// <copyright file="ScheduleConflicts.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Scheduling;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Checks the calendar that an apply would produce. Only conflicts involving a placement that the apply changes are
/// reported, so that an already inconsistent calendar can still be repaired match by match.
/// </summary>
internal static class ScheduleConflicts
{
    /// <summary>
    /// Returns one reason per conflict; empty when the apply is accepted.
    /// </summary>
    /// <param name="stage">Stage owning the attachments.</param>
    /// <param name="matches">Matches of the stage.</param>
    /// <param name="placements">Current placements.</param>
    /// <param name="assignments">Proposed assignments.</param>
    /// <param name="targets">Match identities being written.</param>
    /// <param name="duration">Duration used for every match.</param>
    /// <returns>Human-readable reasons.</returns>
    public static IReadOnlyList<string> Find(
        Stage stage,
        IReadOnlyList<Match> matches,
        IReadOnlyList<MatchPlacement> placements,
        IReadOnlyList<ScheduleAssignment> assignments,
        IReadOnlyList<MatchId> targets,
        TimeSpan duration)
    {
        var matchById = matches.ToDictionary(m => m.Id);
        var calendar = placements.ToDictionary(p => p.MatchId);
        var changed = new HashSet<MatchId>();
        var targetSet = targets.ToHashSet();
        foreach (var assignment in assignments.Where(a => targetSet.Contains(a.MatchId)))
        {
            var placement = new MatchPlacement(assignment.MatchId, assignment.Start, assignment.ResourceId);
            if (calendar.TryGetValue(assignment.MatchId, out var current) && current.Equals(placement))
            {
                continue;
            }

            calendar[assignment.MatchId] = placement;
            changed.Add(assignment.MatchId);
        }

        var reasons = new List<string>();
        reasons.AddRange(
            from id in changed
            where matchById.TryGetValue(id, out var match) && !IsSchedulable(match)
            select $"Match '{id}' is {matchById[id].Status} and cannot be rescheduled.");

        foreach (var id in matchById.Values.Where(m => m.Status == MatchStatus.Cancelled).Select(m => m.Id))
        {
            calendar.Remove(id);
        }

        var checkedPairs = new HashSet<MatchId>();
        foreach (var id in changed.Where(calendar.ContainsKey))
        {
            checkedPairs.Add(id);
            var placement = calendar[id];
            foreach (var other in calendar.Values.Where(p => !checkedPairs.Contains(p.MatchId)))
            {
                if (placement.Start >= other.Start + duration || other.Start >= placement.Start + duration)
                {
                    continue;
                }

                if (placement.ResourceId.Equals(other.ResourceId))
                {
                    reasons.Add($"Matches '{id}' and '{other.MatchId}' overlap on resource '{placement.ResourceId}'.");
                }

                if (matchById.TryGetValue(id, out var match)
                    && matchById.TryGetValue(other.MatchId, out var otherMatch)
                    && ShareParticipant(match, otherMatch))
                {
                    reasons.Add($"Matches '{id}' and '{other.MatchId}' overlap for the same participant.");
                }
            }
        }

        reasons.AddRange(FindOrderViolations(stage, calendar, changed, duration));
        return reasons;
    }

    /// <summary>
    /// Returns whether a match can still receive a new date.
    /// </summary>
    public static bool IsSchedulable(Match match) =>
        match.Status is MatchStatus.Scheduled or MatchStatus.Postponed;

    private static bool ShareParticipant(Match first, Match second) =>
        new[] { first.HomeEntryId, first.AwayEntryId }
            .Any(entry => entry is not null && (entry == second.HomeEntryId || entry == second.AwayEntryId));

    private static HashSet<string> FindOrderViolations(
        Stage stage,
        Dictionary<MatchId, MatchPlacement> calendar,
        HashSet<MatchId> changed,
        TimeSpan duration)
    {
        var reasons = new HashSet<string>(StringComparer.Ordinal);
        foreach (var sequence in StageMatchOrder.Sequences(stage))
        {
            var earlier = new List<MatchPlacement>();
            foreach (var step in sequence)
            {
                var current = step.Where(calendar.ContainsKey).Select(id => calendar[id]).ToArray();
                reasons.UnionWith(
                    from after in current
                    from before in earlier
                    where (changed.Contains(before.MatchId) || changed.Contains(after.MatchId))
                          && after.Start < before.Start + duration
                    select $"Match '{after.MatchId}' must start after match '{before.MatchId}' ends.");
                earlier.AddRange(current);
            }
        }

        return reasons;
    }
}
