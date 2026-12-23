// -----------------------------------------------------------------------
// <copyright file="ScheduleGenerator.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Scheduling;

/// <summary>
/// Pure Domain service: exhaustive deterministic scheduling under Required constraints.
/// Does not mutate Existing; no IClock, RNG, Stage, Match aggregate, Draw, Qualification, Progression, or Standing.
/// </summary>
public static partial class ScheduleGenerator
{
    /// <summary>
    /// Generates a complete schedule for the targets, or NoSolution / InvalidRequest / SearchLimitReached.
    /// </summary>
    /// <param name="request">Self-contained scheduling request.</param>
    /// <param name="cancellationToken">Stops the search with <see cref="OperationCanceledException"/>.</param>
    /// <returns>The scheduling result.</returns>
    public static SchedulingResult Generate(SchedulingRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new List<SchedulingValidationError>();
        if (!TryValidateRequest(request, errors))
        {
            return SchedulingResult.InvalidRequest(errors);
        }

        var matchById = request.Matches.ToDictionary(m => m.MatchId);
        var resourceById = request.Resources.ToDictionary(r => r.ResourceId);
        var targets = request.TargetMatchIds.ToArray();
        var targetSet = targets.ToHashSet();

        var fixedAssignments = request.Existing.Assignments
            .Where(a => !targetSet.Contains(a.MatchId))
            .ToArray();

        if (!TryValidateFixed(request, fixedAssignments, matchById, resourceById, errors))
        {
            return SchedulingResult.InvalidRequest(errors);
        }

        var sameStartParent = BuildSameStartParents(request.SameStarts, matchById.Keys);
        var componentBound = new Dictionary<MatchId, DateTimeOffset?>();
        foreach (var root in matchById.Keys.Select(matchId => FindRoot(sameStartParent, matchId)))
        {
            componentBound.TryAdd(root, null);
        }

        foreach (var fixedAssignment in fixedAssignments)
        {
            var root = FindRoot(sameStartParent, fixedAssignment.MatchId);
            if (componentBound.TryGetValue(root, out var bound) && bound is not null && bound != fixedAssignment.Start)
            {
                return SchedulingResult.InvalidRequest(
                [
                    Err(SchedulingErrorCodes.FixedSameStartConflict, "Fixed SameStart starts conflict.", fixedAssignment.MatchId.ToString())
                ]);
            }

            componentBound[root] = fixedAssignment.Start;
        }

        var precedences = NormalizePrecedences(request.Precedences);
        var separations = NormalizeSeparations(request.MinimumSeparations);
        var gap = request.MinimumGapBetweenMatches;

        if (!TryValidateFixedConstraints(
                fixedAssignments,
                matchById,
                gap,
                precedences,
                separations,
                errors))
        {
            return SchedulingResult.InvalidRequest(errors);
        }

        var search = new ScheduleSearch(
            request,
            targets,
            fixedAssignments,
            matchById,
            resourceById,
            componentBound,
            sameStartParent,
            precedences,
            separations,
            cancellationToken);
        return search.Run();
    }

    private static bool RespectsSeparation(
        DateTimeOffset aStart,
        DateTimeOffset aEnd,
        DateTimeOffset bStart,
        DateTimeOffset bEnd,
        TimeSpan separation) =>
        aEnd + separation <= bStart || bEnd + separation <= aStart;

    private static bool Overlaps(
        DateTimeOffset aStart,
        DateTimeOffset aEnd,
        DateTimeOffset bStart,
        DateTimeOffset bEnd) =>
        aStart < bEnd && bStart < aEnd;

    private static Candidate[] BuildDomain(
        SchedulingRequest request,
        MatchSchedulingContext match,
        Dictionary<ResourceId, ResourceSchedulingContext> resourceById)
    {
        var duration = match.Duration.AsTimeSpan();
        var rawStarts = BuildRawStarts(request, match, duration);
        var resources = ResolveResources(match, request.Resources);

        var result = new List<Candidate>();
        foreach (var resourceId in resources)
        {
            var availability = resourceById[resourceId].AvailabilityWindows;
            result.AddRange(from start in rawStarts let end = start + duration where FitsAvailability(availability, start, end) select new Candidate(resourceId, start));
        }

        return [.. result];
    }

    private static List<DateTimeOffset> BuildRawStarts(
        SchedulingRequest request,
        MatchSchedulingContext match,
        TimeSpan duration)
    {
        var h0 = request.Horizon.Start;
        var h1 = request.Horizon.End;
        var starts = new List<DateTimeOffset>();

        if (match.ImposedStart is { } imposed)
        {
            if (imposed + duration <= h1 && imposed >= h0)
            {
                starts.Add(imposed);
            }
        }
        else
        {
            var step = request.TimeGranularity.AsTimeSpan();
            for (var start = h0; start + duration <= h1; start += step)
            {
                starts.Add(start);
            }
        }

        return match.AllowedStartWindows is null ? starts : [.. starts.Where(start => match.AllowedStartWindows.Any(w => w.ContainsOccupation(start, start + duration)))];
    }

    private static IReadOnlyList<ResourceId> ResolveResources(
        MatchSchedulingContext match,
        IReadOnlyList<ResourceSchedulingContext> resources) =>
        match.AllowedResourceIds ?? [.. resources.Select(r => r.ResourceId)];

    private static bool FitsAvailability(
        IReadOnlyList<TimeWindow> windows,
        DateTimeOffset start,
        DateTimeOffset end) =>
        windows.Any(window => window.ContainsOccupation(start, end));

    private static bool TryValidateRequest(SchedulingRequest request, List<SchedulingValidationError> errors)
    {
        if (request.Horizon.Start > request.Horizon.End)
        {
            errors.Add(Err(SchedulingErrorCodes.HorizonInvalid, "Horizon start must not be greater than end."));
        }

        if (request.Matches.Select(m => m.MatchId).Distinct().Count() != request.Matches.Count)
        {
            errors.Add(Err(SchedulingErrorCodes.DuplicateMatchContext, "Match contexts must have unique match identities.", DuplicateIds(request.Matches.Select(m => m.MatchId))));
        }

        if (request.Resources.Select(r => r.ResourceId).Distinct().Count() != request.Resources.Count)
        {
            errors.Add(Err(SchedulingErrorCodes.DuplicateResourceContext, "Resource contexts must have unique resource identities.", DuplicateIds(request.Resources.Select(r => r.ResourceId))));
        }

        if (request.TargetMatchIds.Distinct().Count() != request.TargetMatchIds.Count)
        {
            errors.Add(Err(SchedulingErrorCodes.DuplicateTargetMatch, "Target match ids cannot contain duplicates.", DuplicateIds(request.TargetMatchIds)));
        }

        var matchIds = request.Matches.Select(m => m.MatchId).ToHashSet();
        var resourceIds = request.Resources.Select(r => r.ResourceId).ToHashSet();

        foreach (var match in request.Matches)
        {
            if (match.Home.Kind == ScheduledParticipantKind.MissingExpected
                || match.Away.Kind == ScheduledParticipantKind.MissingExpected)
            {
                errors.Add(Err(SchedulingErrorCodes.MatchParticipantMissing, "Participant is missing but expected.", match.MatchId.ToString()));
            }

            if (match.AllowedStartWindows is { Count: 0 })
            {
                errors.Add(Err(SchedulingErrorCodes.AllowedStartWindowsEmpty, "AllowedStartWindows cannot be an empty list.", match.MatchId.ToString()));
            }

            if (match.AllowedStartWindows is not null
                && !AreWindowsStrictlyDisjointNonAdjacent(match.AllowedStartWindows))
            {
                errors.Add(Err(SchedulingErrorCodes.AllowedStartWindowsOverlap, "AllowedStartWindows must be strictly disjoint and non-adjacent.", match.MatchId.ToString()));
            }

            if (match.AllowedResourceIds is not null)
            {
                errors.AddRange(from resourceId in match.AllowedResourceIds where !resourceIds.Contains(resourceId) select Err(SchedulingErrorCodes.AllowedResourceUnknown, "Allowed resource is unknown.", match.MatchId.ToString(), resourceId.ToString()));
            }
        }

        errors.AddRange(from resource in request.Resources where !AreWindowsStrictlyDisjointNonAdjacent(resource.AvailabilityWindows) select Err(SchedulingErrorCodes.ResourceAvailabilityOverlap, "Availability windows must be strictly disjoint and non-adjacent.", resource.ResourceId.ToString()));

        errors.AddRange(from targetId in request.TargetMatchIds where !matchIds.Contains(targetId) select Err(SchedulingErrorCodes.TargetMatchUnknown, "Target match has no scheduling context.", targetId.ToString()));

        foreach (var assignment in request.Existing.Assignments)
        {
            if (!matchIds.Contains(assignment.MatchId))
            {
                errors.Add(Err(SchedulingErrorCodes.ExistingAssignmentMatchUnknown, "Existing assignment match has no scheduling context.", assignment.MatchId.ToString()));
            }

            if (!resourceIds.Contains(assignment.ResourceId))
            {
                errors.Add(Err(SchedulingErrorCodes.ExistingAssignmentResourceUnknown, "Existing assignment resource is unknown.", assignment.ResourceId.ToString()));
            }
        }

        var referenced = new HashSet<MatchId>(request.TargetMatchIds);
        foreach (var assignment in request.Existing.Assignments)
        {
            referenced.Add(assignment.MatchId);
        }

        foreach (var precedence in request.Precedences)
        {
            referenced.Add(precedence.PredecessorMatchId);
            referenced.Add(precedence.SuccessorMatchId);
            if (!matchIds.Contains(precedence.PredecessorMatchId)
                || !matchIds.Contains(precedence.SuccessorMatchId))
            {
                errors.Add(Err(
                    SchedulingErrorCodes.PrecedenceEndpointUnknown,
                    "Precedence references an unknown match context.",
                    precedence.PredecessorMatchId.ToString(),
                    precedence.SuccessorMatchId.ToString()));
            }
        }

        foreach (var sameStart in request.SameStarts)
        {
            referenced.Add(sameStart.MatchA);
            referenced.Add(sameStart.MatchB);
            if (!matchIds.Contains(sameStart.MatchA) || !matchIds.Contains(sameStart.MatchB))
            {
                errors.Add(Err(SchedulingErrorCodes.SameStartEndpointUnknown, "SameStart references an unknown match context.", sameStart.MatchA.ToString(), sameStart.MatchB.ToString()));
            }
        }

        foreach (var separation in request.MinimumSeparations)
        {
            referenced.Add(separation.MatchA);
            referenced.Add(separation.MatchB);
            if (!matchIds.Contains(separation.MatchA) || !matchIds.Contains(separation.MatchB))
            {
                errors.Add(Err(SchedulingErrorCodes.MinimumSeparationEndpointUnknown, "MinimumSeparation references an unknown match context.", separation.MatchA.ToString(), separation.MatchB.ToString()));
            }
        }

        errors.AddRange(from match in request.Matches where !referenced.Contains(match.MatchId) select Err(SchedulingErrorCodes.MatchContextUnused, "Match context is unused (ghost context).", match.MatchId.ToString()));

        // Fixed ∪ Targets: every constraint endpoint must be schedulable (assigned as Fixed or searched as Target).
        var schedulable = new HashSet<MatchId>(request.TargetMatchIds);
        foreach (var assignment in request.Existing.Assignments)
        {
            schedulable.Add(assignment.MatchId);
        }

        foreach (var precedence in request.Precedences)
        {
            var known = matchIds.Contains(precedence.PredecessorMatchId) && matchIds.Contains(precedence.SuccessorMatchId);
            if (known && (!schedulable.Contains(precedence.PredecessorMatchId) || !schedulable.Contains(precedence.SuccessorMatchId)))
            {
                errors.Add(Err(
                    SchedulingErrorCodes.PrecedenceEndpointUnschedulable,
                    "Precedence endpoints must belong to Fixed ∪ Targets.",
                    precedence.PredecessorMatchId.ToString(),
                    precedence.SuccessorMatchId.ToString()));
            }
        }

        errors.AddRange(from sameStart in request.SameStarts where matchIds.Contains(sameStart.MatchA) && matchIds.Contains(sameStart.MatchB) && (!schedulable.Contains(sameStart.MatchA) || !schedulable.Contains(sameStart.MatchB)) select Err(SchedulingErrorCodes.SameStartEndpointUnschedulable, "SameStart endpoints must belong to Fixed ∪ Targets.", sameStart.MatchA.ToString(), sameStart.MatchB.ToString()));

        errors.AddRange(from separation in request.MinimumSeparations where matchIds.Contains(separation.MatchA) && matchIds.Contains(separation.MatchB) && (!schedulable.Contains(separation.MatchA) || !schedulable.Contains(separation.MatchB)) select Err(SchedulingErrorCodes.MinimumSeparationEndpointUnschedulable, "MinimumSeparation endpoints must belong to Fixed ∪ Targets.", separation.MatchA.ToString(), separation.MatchB.ToString()));

        if (TryFindPrecedenceCycle(request.Precedences, out var cycle))
        {
            errors.Add(Err(SchedulingErrorCodes.PrecedenceCycle, "Precedence graph contains a cycle.", cycle.Select(id => id.ToString()).ToArray()));
        }

        return errors.Count == 0;
    }

    private static bool TryValidateFixed(
        SchedulingRequest request,
        IReadOnlyList<ScheduleAssignment> fixedAssignments,
        Dictionary<MatchId, MatchSchedulingContext> matchById,
        Dictionary<ResourceId, ResourceSchedulingContext> resourceById,
        List<SchedulingValidationError> errors)
    {
        foreach (var assignment in fixedAssignments)
        {
            var match = matchById[assignment.MatchId];
            var end = assignment.Start + match.Duration.AsTimeSpan();
            if (!request.Horizon.ContainsOccupation(assignment.Start, end))
            {
                errors.Add(Err(SchedulingErrorCodes.FixedOutsideHorizon, "Fixed assignment is outside the horizon.", assignment.MatchId.ToString()));
            }

            // Existing resources are checked in TryValidateRequest, so the lookup cannot miss here.
            var resource = resourceById[assignment.ResourceId];
            if (!FitsAvailability(resource.AvailabilityWindows, assignment.Start, end))
            {
                errors.Add(Err(SchedulingErrorCodes.FixedOutsideAvailability, "Fixed assignment is outside resource availability.", assignment.MatchId.ToString()));
            }
        }

        return errors.Count == 0;
    }

    private static bool TryValidateFixedConstraints(
        IReadOnlyList<ScheduleAssignment> fixedAssignments,
        Dictionary<MatchId, MatchSchedulingContext> matchById,
        MinimumGapBetweenMatches? gap,
        IReadOnlyList<Precedence> precedences,
        IReadOnlyList<MinimumSeparation> separations,
        List<SchedulingValidationError> errors)
    {
        var occupations = fixedAssignments.ToDictionary(
            a => a.MatchId,
            a => new Occupation(a.ResourceId, a.Start, a.Start + matchById[a.MatchId].Duration.AsTimeSpan()));

        foreach (var group in occupations.GroupBy(o => o.Value.ResourceId))
        {
            var ordered = group.OrderBy(o => o.Value.Start).ToArray();
            for (var i = 0; i < ordered.Length; i++)
            {
                for (var j = i + 1; j < ordered.Length; j++)
                {
                    var first = ordered[i].Value;
                    var second = ordered[j].Value;
                    string[] subjects = [ordered[i].Key.ToString(), ordered[j].Key.ToString()];
                    if (Overlaps(first.Start, first.End, second.Start, second.End))
                    {
                        errors.Add(Err(SchedulingErrorCodes.FixedOverlap, "Fixed assignments overlap on the same resource.", subjects));
                    }
                    else if (gap is not null
                             && !RespectsSeparation(first.Start, first.End, second.Start, second.End, gap.AsTimeSpan()))
                    {
                        errors.Add(Err(SchedulingErrorCodes.FixedMinimumGap, "Fixed assignments violate minimum gap on the same resource.", subjects));
                    }
                }
            }
        }

        foreach (var precedence in precedences)
        {
            if (occupations.TryGetValue(precedence.PredecessorMatchId, out var pred)
                && occupations.TryGetValue(precedence.SuccessorMatchId, out var succ)
                && succ.Start < pred.End + precedence.MinimumDelay)
            {
                errors.Add(Err(
                    SchedulingErrorCodes.FixedPrecedenceViolation,
                    "Fixed assignments violate precedence.",
                    precedence.PredecessorMatchId.ToString(),
                    precedence.SuccessorMatchId.ToString()));
            }
        }

        foreach (var separation in separations)
        {
            if (occupations.TryGetValue(separation.MatchA, out var a)
                && occupations.TryGetValue(separation.MatchB, out var b)
                && !RespectsSeparation(a.Start, a.End, b.Start, b.End, separation.AsTimeSpan()))
            {
                errors.Add(Err(
                    SchedulingErrorCodes.FixedSeparationViolation,
                    "Fixed assignments violate minimum separation.",
                    separation.MatchA.ToString(),
                    separation.MatchB.ToString()));
            }
        }

        return errors.Count == 0;
    }

    private static bool AreWindowsStrictlyDisjointNonAdjacent(IReadOnlyList<TimeWindow> windows)
    {
        if (windows.Count <= 1)
        {
            return true;
        }

        var ordered = windows.OrderBy(w => w.Start).ToArray();
        for (var i = 1; i < ordered.Length; i++)
        {
            if (ordered[i].Start <= ordered[i - 1].End)
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryFindPrecedenceCycle(IReadOnlyList<Precedence> precedences, out IReadOnlyList<MatchId> cycle)
    {
        var adjacency = new Dictionary<MatchId, List<MatchId>>();
        foreach (var precedence in precedences)
        {
            if (!adjacency.TryGetValue(precedence.PredecessorMatchId, out var list))
            {
                list = [];
                adjacency[precedence.PredecessorMatchId] = list;
            }

            list.Add(precedence.SuccessorMatchId);
        }

        var path = new List<MatchId>();
        var visiting = new HashSet<MatchId>();
        var visited = new HashSet<MatchId>();
        foreach (var root in adjacency.Keys)
        {
            var found = FindCycleFrom(root, adjacency, path, visiting, visited);
            if (found is not null)
            {
                cycle = found;
                return true;
            }
        }

        cycle = [];
        return false;
    }

    private static MatchId[]? FindCycleFrom(
        MatchId node,
        Dictionary<MatchId, List<MatchId>> adjacency,
        List<MatchId> path,
        HashSet<MatchId> visiting,
        HashSet<MatchId> visited)
    {
        if (visiting.Contains(node))
        {
            return [.. path.Skip(path.IndexOf(node))];
        }

        if (!visited.Add(node))
        {
            return null;
        }

        visiting.Add(node);
        path.Add(node);
        if (adjacency.TryGetValue(node, out var next))
        {
            foreach (var successor in next)
            {
                var found = FindCycleFrom(successor, adjacency, path, visiting, visited);
                if (found is not null)
                {
                    return found;
                }
            }
        }

        path.RemoveAt(path.Count - 1);
        visiting.Remove(node);
        return null;
    }

    private static Dictionary<MatchId, MatchId> BuildSameStartParents(
        IReadOnlyList<SameStart> sameStarts,
        IEnumerable<MatchId> allMatchIds)
    {
        var parent = allMatchIds.ToDictionary(id => id, id => id);
        foreach (var sameStart in sameStarts)
        {
            Union(parent, sameStart.MatchA, sameStart.MatchB);
        }

        return parent;
    }

    private static void Union(Dictionary<MatchId, MatchId> parent, MatchId a, MatchId b)
    {
        var rootA = FindRoot(parent, a);
        var rootB = FindRoot(parent, b);
        if (!rootA.Equals(rootB))
        {
            parent[rootB] = rootA;
        }
    }

    private static MatchId FindRoot(Dictionary<MatchId, MatchId> parent, MatchId id)
    {
        var root = id;
        while (!parent[root].Equals(root))
        {
            root = parent[root];
        }

        var current = id;
        while (!current.Equals(root))
        {
            var next = parent[current];
            parent[current] = root;
            current = next;
        }

        return root;
    }

    private static Precedence[] NormalizePrecedences(IReadOnlyList<Precedence> precedences)
    {
        var map = new Dictionary<(MatchId, MatchId), int>();
        foreach (var precedence in precedences)
        {
            var key = (precedence.PredecessorMatchId, precedence.SuccessorMatchId);
            map[key] = map.TryGetValue(key, out var existing)
                ? Math.Max(existing, precedence.MinimumDelayMinutes)
                : precedence.MinimumDelayMinutes;
        }

        return [.. map.Select(pair => new Precedence(pair.Key.Item1, pair.Key.Item2, pair.Value))];
    }

    private static MinimumSeparation[] NormalizeSeparations(IReadOnlyList<MinimumSeparation> separations)
    {
        var map = new Dictionary<(MatchId, MatchId), int>();
        foreach (var separation in separations)
        {
            var a = separation.MatchA;
            var b = separation.MatchB;
            var key = a.Value.CompareTo(b.Value) <= 0 ? (a, b) : (b, a);
            map[key] = map.TryGetValue(key, out var existing)
                ? Math.Max(existing, separation.Minutes)
                : separation.Minutes;
        }

        return [.. map.Select(pair => new MinimumSeparation(pair.Key.Item1, pair.Key.Item2, pair.Value))];
    }

    private static SchedulingValidationError Err(string code, string message, params string[] subjects) =>
        new(code, message, subjects);

    private static string[] DuplicateIds<T>(IEnumerable<T> ids)
        where T : notnull =>
        ids.GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key.ToString() ?? string.Empty).ToArray();

    /// <summary>
    /// Whether two targets share the same scheduling domain inputs for interchangeability grouping.
    /// </summary>
    /// <remarks>
    /// Known entries are compared as a set: matches sharing an entry are separated from each other, so only
    /// targets with the same known entries are linked to the same other matches and can be swapped.
    /// </remarks>
    internal static bool HaveSameDomainInputs(MatchSchedulingContext a, MatchSchedulingContext b) =>
        HaveSameCandidateInputs(a, b)
        && KnownEntries(a).ToHashSet().SetEquals(KnownEntries(b));

    /// <summary>
    /// Whether two targets build the same candidate domain, whatever their participants.
    /// </summary>
    private static bool HaveSameCandidateInputs(MatchSchedulingContext a, MatchSchedulingContext b) =>
        a.Duration.Minutes == b.Duration.Minutes
        && SameImposedStart(a.ImposedStart, b.ImposedStart)
        && SameSequence(a.AllowedResourceIds, b.AllowedResourceIds)
        && SameSequence(a.AllowedStartWindows, b.AllowedStartWindows);

    private static IEnumerable<EntryId> KnownEntries(MatchSchedulingContext match)
    {
        if (match.Home.EntryId is { } home)
        {
            yield return home;
        }

        if (match.Away.EntryId is { } away)
        {
            yield return away;
        }
    }

    /// <summary>
    /// Compares instant and offset: grouped targets share one domain, so a returned start keeps the
    /// representative's offset.
    /// </summary>
    private static bool SameImposedStart(DateTimeOffset? a, DateTimeOffset? b) =>
        a is { } left ? b is { } right && left.EqualsExact(right) : b is null;

    private static bool SameSequence<T>(IReadOnlyList<T>? a, IReadOnlyList<T>? b) =>
        a is null ? b is null : b is not null && a.SequenceEqual(b);

    private readonly record struct Candidate(ResourceId ResourceId, DateTimeOffset Start);

    private readonly record struct Occupation(ResourceId ResourceId, DateTimeOffset Start, DateTimeOffset End);
}
