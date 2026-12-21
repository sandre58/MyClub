// -----------------------------------------------------------------------
// <copyright file="ReferenceScheduleSearch.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Scheduling;

namespace MyClub.PlayUp.Domain.Tests.Scheduling;

/// <summary>
/// Plain exhaustive search without pruning, used as an oracle: targets in request order, resources in order,
/// starts in chronological order, first complete schedule wins. Matches sharing a known entry are separated by
/// the minimum gap. Only for valid requests.
/// </summary>
internal static class ReferenceScheduleSearch
{
    internal static Schedule? FirstSchedule(SchedulingRequest request)
    {
        var matchById = request.Matches.ToDictionary(m => m.MatchId);
        var targets = request.TargetMatchIds.ToHashSet();
        var placed = new Dictionary<MatchId, (ResourceId Resource, DateTimeOffset Start, DateTimeOffset End)>();
        foreach (var assignment in request.Existing.Assignments.Where(a => !targets.Contains(a.MatchId)))
        {
            placed[assignment.MatchId] = (assignment.ResourceId, assignment.Start, assignment.Start + matchById[assignment.MatchId].Duration.AsTimeSpan());
        }

        return Search(0) ? new Schedule([.. placed.Select(p => new ScheduleAssignment(p.Key, p.Value.Resource, p.Value.Start)).OrderBy(a => a.MatchId.Value)]) : null;

        bool Search(int index)
        {
            if (index == request.TargetMatchIds.Count)
            {
                return true;
            }

            var matchId = request.TargetMatchIds[index];
            var match = matchById[matchId];
            var duration = match.Duration.AsTimeSpan();
            foreach (var (resource, start) in Candidates(request, match))
            {
                var end = start + duration;
                if (!Feasible(matchId, resource, start, end))
                {
                    continue;
                }

                placed[matchId] = (resource, start, end);
                if (Search(index + 1))
                {
                    return true;
                }

                placed.Remove(matchId);
            }

            return false;
        }

        bool Feasible(MatchId matchId, ResourceId resource, DateTimeOffset start, DateTimeOffset end)
        {
            var gap = request.MinimumGapBetweenMatches?.AsTimeSpan() ?? TimeSpan.Zero;
            if (placed.Values.Any(o => o.Resource.Equals(resource) && !(end + gap <= o.Start || o.End + gap <= start)))
            {
                return false;
            }

            foreach (var precedence in request.Precedences)
            {
                if (precedence.PredecessorMatchId.Equals(matchId)
                    && placed.TryGetValue(precedence.SuccessorMatchId, out var successor)
                    && end + precedence.MinimumDelay > successor.Start)
                {
                    return false;
                }

                if (precedence.SuccessorMatchId.Equals(matchId)
                    && placed.TryGetValue(precedence.PredecessorMatchId, out var predecessor)
                    && start < predecessor.End + precedence.MinimumDelay)
                {
                    return false;
                }
            }

            foreach (var separation in request.MinimumSeparations)
            {
                if (OtherEnd(separation.MatchA, separation.MatchB, matchId) is { } otherId
                    && placed.TryGetValue(otherId, out var o)
                    && !(end + separation.AsTimeSpan() <= o.Start || o.End + separation.AsTimeSpan() <= start))
                {
                    return false;
                }
            }

            var entries = KnownEntries(matchById[matchId]);
            foreach (var (otherId, o) in placed)
            {
                if (!otherId.Equals(matchId)
                    && KnownEntries(matchById[otherId]).Overlaps(entries)
                    && !(end + gap <= o.Start || o.End + gap <= start))
                {
                    return false;
                }
            }

            foreach (var sameStart in request.SameStarts)
            {
                if (OtherEnd(sameStart.MatchA, sameStart.MatchB, matchId) is { } otherId && placed.TryGetValue(otherId, out var o) && o.Start != start)
                {
                    return false;
                }
            }

            return true;
        }
    }

    private static HashSet<EntryId> KnownEntries(MatchSchedulingContext match) =>
        [.. new[] { match.Home.EntryId, match.Away.EntryId }.OfType<EntryId>()];

    private static MatchId? OtherEnd(MatchId a, MatchId b, MatchId matchId)
    {
        if (a.Equals(matchId))
        {
            return b;
        }

        return b.Equals(matchId) ? a : null;
    }

    private static IEnumerable<(ResourceId Resource, DateTimeOffset Start)> Candidates(
        SchedulingRequest request,
        MatchSchedulingContext match)
    {
        var duration = match.Duration.AsTimeSpan();
        var starts = new List<DateTimeOffset>();
        if (match.ImposedStart is { } imposed)
        {
            if (imposed >= request.Horizon.Start && imposed + duration <= request.Horizon.End)
            {
                starts.Add(imposed);
            }
        }
        else
        {
            for (var start = request.Horizon.Start; start + duration <= request.Horizon.End; start += request.TimeGranularity.AsTimeSpan())
            {
                starts.Add(start);
            }
        }

        if (match.AllowedStartWindows is { } windows)
        {
            starts = [.. starts.Where(s => windows.Any(w => w.ContainsOccupation(s, s + duration)))];
        }

        var resources = match.AllowedResourceIds ?? [.. request.Resources.Select(r => r.ResourceId)];
        foreach (var resourceId in resources)
        {
            var availability = request.Resources.Single(r => r.ResourceId.Equals(resourceId)).AvailabilityWindows;
            foreach (var start in starts.Where(s => availability.Any(w => w.ContainsOccupation(s, s + duration))))
            {
                yield return (resourceId, start);
            }
        }
    }
}
