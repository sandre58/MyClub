// -----------------------------------------------------------------------
// <copyright file="ScheduleGenerator.Search.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Scheduling;

/// <content>
/// Depth-first search over target candidates in request order (Target → Resource → Start).
/// </content>
public static partial class ScheduleGenerator
{
    private const int CancellationCheckInterval = 1024;

    private enum StepResult
    {
        Placed,
        Exhausted,
        LimitReached,
    }

    private enum CapacityCheck
    {
        Sufficient,
        Insufficient,
        LimitReached,
    }

    /// <summary>
    /// Iterative backtracking search. Every pruning rule below only removes subtrees that cannot contain
    /// the first complete schedule in exploration order, so the returned schedule is the same as a plain
    /// exhaustive search would return:
    /// <list type="bullet">
    /// <item>Matches that share a known entry are separated by the minimum gap (no overlap when it is unset),
    /// whatever their resources. Two Fixed matches are never re-checked against each other.</item>
    /// <item>Interchangeable targets (same domain inputs and known entries, referenced by no typed constraint) take
    /// strictly increasing candidate positions in target order. Swapping two of them in any schedule gives
    /// another valid schedule, and the earliest one in exploration order already satisfies the rule.</item>
    /// <item>A group of two or more interchangeable targets is cut off when the free capacity left after the
    /// current partial schedule cannot hold its remaining members (greedy count, exact for equal durations).
    /// Single targets are not checked: without interchangeable peers the plain search finds the same dead ends
    /// at the same cost.</item>
    /// <item>Groups with the same candidate domain but different known entries form a capacity class. A class
    /// is cut off when the free capacity of the whole domain cannot hold its remaining members. Entry
    /// separations are ignored there, so the count can only overestimate the capacity.</item>
    /// </list>
    /// </summary>
    private sealed class ScheduleSearch
    {
        private readonly MatchId[] _targets;
        private readonly TimeSpan[] _durations;
        private readonly Candidate[][] _domains;
        private readonly MatchId[] _roots;
        private readonly int[] _groupOf;
        private readonly Dictionary<DateTimeOffset, List<int>>?[] _positionsByStart;
        private readonly int[] _cursor;

        private readonly Candidate[][] _groupDomains;
        private readonly TimeSpan[] _groupDurations;
        private readonly int[] _groupSizes;
        private readonly int[] _groupRemaining;
        private readonly int[] _groupLastPosition;
        private readonly int[][] _classGroups;

        private readonly Dictionary<MatchId, List<PrecedenceLink>> _precedencesByMatch = [];
        private readonly Dictionary<MatchId, List<MatchSeparation>> _separationsByMatch = [];
        private readonly Dictionary<ResourceId, List<Occupation>> _timelines = [];
        private readonly Dictionary<MatchId, Occupation> _occupations = [];
        private readonly Dictionary<MatchId, DateTimeOffset?> _componentBound;
        private readonly List<Effect> _undo = [];
        private readonly TimeSpan _gap;
        private readonly long? _maxSteps;
        private readonly CancellationToken _cancellationToken;

        private long _steps;
        private long _nextCancellationCheck = CancellationCheckInterval;

        public ScheduleSearch(
            SchedulingRequest request,
            MatchId[] targets,
            IReadOnlyList<ScheduleAssignment> fixedAssignments,
            Dictionary<MatchId, MatchSchedulingContext> matchById,
            Dictionary<ResourceId, ResourceSchedulingContext> resourceById,
            Dictionary<MatchId, DateTimeOffset?> componentBound,
            Dictionary<MatchId, MatchId> sameStartParent,
            IReadOnlyList<Precedence> precedences,
            IReadOnlyList<MinimumSeparation> separations,
            CancellationToken cancellationToken)
        {
            _targets = targets;
            _gap = request.MinimumGapBetweenMatches?.AsTimeSpan() ?? TimeSpan.Zero;
            _maxSteps = request.SearchBudget?.MaxSteps;
            _cancellationToken = cancellationToken;
            _componentBound = new Dictionary<MatchId, DateTimeOffset?>(componentBound);

            IndexConstraints(precedences, separations);
            IndexSharedEntries(request.Matches);

            var constrained = new HashSet<MatchId>();
            foreach (var precedence in precedences)
            {
                constrained.Add(precedence.PredecessorMatchId);
                constrained.Add(precedence.SuccessorMatchId);
            }

            foreach (var separation in separations)
            {
                constrained.Add(separation.MatchA);
                constrained.Add(separation.MatchB);
            }

            foreach (var sameStart in request.SameStarts)
            {
                constrained.Add(sameStart.MatchA);
                constrained.Add(sameStart.MatchB);
            }

            var count = targets.Length;
            _durations = new TimeSpan[count];
            _domains = new Candidate[count][];
            _roots = new MatchId[count];
            _groupOf = new int[count];
            _positionsByStart = new Dictionary<DateTimeOffset, List<int>>?[count];
            _cursor = new int[count];

            var representatives = new List<MatchSchedulingContext>();
            var groupDomains = new List<Candidate[]>();
            var groupSizes = new List<int>();

            for (var level = 0; level < count; level++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var context = matchById[targets[level]];
                _durations[level] = context.Duration.AsTimeSpan();
                _roots[level] = FindRoot(sameStartParent, targets[level]);

                if (constrained.Contains(targets[level]))
                {
                    _groupOf[level] = -1;
                    _domains[level] = BuildDomain(request, context, resourceById);
                    if (request.SameStarts.Count > 0)
                    {
                        _positionsByStart[level] = IndexByStart(_domains[level]);
                    }

                    continue;
                }

                var group = representatives.FindIndex(other => HaveSameDomainInputs(other, context));
                if (group < 0)
                {
                    group = representatives.Count;
                    representatives.Add(context);
                    groupDomains.Add(BuildDomain(request, context, resourceById));
                    groupSizes.Add(0);
                }

                _groupOf[level] = group;
                _domains[level] = groupDomains[group];
                groupSizes[group]++;
            }

            _groupDomains = [.. groupDomains];
            _groupDurations = [.. representatives.Select(context => context.Duration.AsTimeSpan())];
            _groupSizes = [.. groupSizes];
            _groupRemaining = [.. groupSizes];
            _groupLastPosition = [.. groupSizes.Select(_ => -1)];
            _classGroups = BuildCapacityClasses(representatives);

            foreach (var assignment in fixedAssignments)
            {
                var end = assignment.Start + matchById[assignment.MatchId].Duration.AsTimeSpan();
                AddOccupation(assignment.MatchId, new Occupation(assignment.ResourceId, assignment.Start, end));
            }
        }

        public SchedulingResult Run()
        {
            switch (CheckGroupCapacity())
            {
                case CapacityCheck.Insufficient:
                    return SchedulingResult.NoSolution();
                case CapacityCheck.LimitReached:
                    return SchedulingResult.SearchLimitReached();
            }

            var level = 0;
            if (_targets.Length > 0)
            {
                _cursor[0] = EntryPosition(0);
            }

            while (level < _targets.Length)
            {
                switch (PlaceNext(level))
                {
                    case StepResult.Placed:
                        level++;
                        if (level < _targets.Length)
                        {
                            _cursor[level] = EntryPosition(level);
                        }

                        break;

                    case StepResult.LimitReached:
                        return SchedulingResult.SearchLimitReached();

                    default:
                        if (level == 0)
                        {
                            return SchedulingResult.NoSolution();
                        }

                        level--;
                        Undo();
                        break;
                }
            }

            return SchedulingResult.Success(ToSchedule());
        }

        private static bool HaveSameDomainInputs(MatchSchedulingContext a, MatchSchedulingContext b) =>
            ScheduleGenerator.HaveSameDomainInputs(a, b);

        /// <summary>
        /// Gathers groups with the same candidate domain; only classes of two or more groups are kept, a single
        /// group being already checked on its own.
        /// </summary>
        private static int[][] BuildCapacityClasses(List<MatchSchedulingContext> representatives)
        {
            var classes = new List<List<int>>();
            for (var group = 0; group < representatives.Count; group++)
            {
                var existing = classes.Find(members => HaveSameCandidateInputs(representatives[members[0]], representatives[group]));
                if (existing is null)
                {
                    classes.Add([group]);
                }
                else
                {
                    existing.Add(group);
                }
            }

            return [.. classes.Where(members => members.Count > 1).Select(members => members.ToArray())];
        }

        private static Dictionary<DateTimeOffset, List<int>> IndexByStart(Candidate[] domain)
        {
            var index = new Dictionary<DateTimeOffset, List<int>>();
            for (var position = 0; position < domain.Length; position++)
            {
                if (!index.TryGetValue(domain[position].Start, out var positions))
                {
                    positions = [];
                    index[domain[position].Start] = positions;
                }

                positions.Add(position);
            }

            return index;
        }

        /// <summary>
        /// Returns the index of the first occupation whose start is not before <paramref name="start"/>.
        /// </summary>
        private static int LowerBound(List<Occupation> timeline, DateTimeOffset start)
        {
            var low = 0;
            var high = timeline.Count;
            while (low < high)
            {
                var middle = low + ((high - low) / 2);
                if (timeline[middle].Start < start)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }

        private static void Link<T>(Dictionary<MatchId, List<T>> index, MatchId matchId, T link)
        {
            if (!index.TryGetValue(matchId, out var links))
            {
                links = [];
                index[matchId] = links;
            }

            links.Add(link);
        }

        private void IndexConstraints(IReadOnlyList<Precedence> precedences, IReadOnlyList<MinimumSeparation> separations)
        {
            foreach (var precedence in precedences)
            {
                Link(_precedencesByMatch, precedence.PredecessorMatchId, new PrecedenceLink(precedence.SuccessorMatchId, true, precedence.MinimumDelay));
                Link(_precedencesByMatch, precedence.SuccessorMatchId, new PrecedenceLink(precedence.PredecessorMatchId, false, precedence.MinimumDelay));
            }

            foreach (var separation in separations)
            {
                Link(_separationsByMatch, separation.MatchA, new MatchSeparation(separation.MatchB, separation.AsTimeSpan()));
                Link(_separationsByMatch, separation.MatchB, new MatchSeparation(separation.MatchA, separation.AsTimeSpan()));
            }
        }

        /// <summary>
        /// Links every pair of matches that share a known entry with a separation equal to the minimum gap.
        /// </summary>
        private void IndexSharedEntries(IReadOnlyList<MatchSchedulingContext> matches)
        {
            var matchesByEntry = new Dictionary<EntryId, List<MatchId>>();
            foreach (var match in matches)
            {
                foreach (var entryId in KnownEntries(match).Distinct())
                {
                    if (!matchesByEntry.TryGetValue(entryId, out var entryMatches))
                    {
                        entryMatches = [];
                        matchesByEntry[entryId] = entryMatches;
                    }

                    entryMatches.Add(match.MatchId);
                }
            }

            var linked = new HashSet<(MatchId, MatchId)>();
            foreach (var entryMatches in matchesByEntry.Values)
            {
                for (var i = 0; i < entryMatches.Count; i++)
                {
                    for (var j = i + 1; j < entryMatches.Count; j++)
                    {
                        if (linked.Add((entryMatches[i], entryMatches[j])))
                        {
                            Link(_separationsByMatch, entryMatches[i], new MatchSeparation(entryMatches[j], _gap));
                            Link(_separationsByMatch, entryMatches[j], new MatchSeparation(entryMatches[i], _gap));
                        }
                    }
                }
            }
        }

        private int EntryPosition(int level) =>
            _groupOf[level] is var group and >= 0 ? _groupLastPosition[group] + 1 : 0;

        private StepResult PlaceNext(int level)
        {
            var domain = _domains[level];
            var root = _roots[level];
            var bound = _componentBound[root];

            if (bound is { } start)
            {
                if (_positionsByStart[level] is not { } index || !index.TryGetValue(start, out var positions))
                {
                    return StepResult.Exhausted;
                }

                foreach (var position in positions)
                {
                    if (position < _cursor[level])
                    {
                        continue;
                    }

                    _cursor[level] = position + 1;
                    var result = TryPlace(level, position, domain[position], root, setBound: false);
                    if (result != StepResult.Exhausted)
                    {
                        return result;
                    }
                }

                _cursor[level] = domain.Length;
                return StepResult.Exhausted;
            }

            while (_cursor[level] < domain.Length)
            {
                var position = _cursor[level]++;
                var result = TryPlace(level, position, domain[position], root, setBound: true);
                if (result != StepResult.Exhausted)
                {
                    return result;
                }
            }

            return StepResult.Exhausted;
        }

        /// <summary>
        /// Tries one candidate; <see cref="StepResult.Exhausted"/> here means "rejected, try the next one".
        /// </summary>
        private StepResult TryPlace(int level, int position, Candidate candidate, MatchId root, bool setBound)
        {
            if (!Step())
            {
                return StepResult.LimitReached;
            }

            if (!IsFeasible(level, candidate))
            {
                return StepResult.Exhausted;
            }

            Apply(level, position, candidate, root, setBound);
            switch (CheckGroupCapacity())
            {
                case CapacityCheck.Sufficient:
                    return StepResult.Placed;
                case CapacityCheck.LimitReached:
                    return StepResult.LimitReached;
                default:
                    Undo();
                    return StepResult.Exhausted;
            }
        }

        private bool Step()
        {
            _steps++;
            if (_steps >= _nextCancellationCheck)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                _nextCancellationCheck = _steps + CancellationCheckInterval;
            }

            return _maxSteps is not { } max || _steps <= max;
        }

        private bool IsFeasible(int level, Candidate candidate)
        {
            var matchId = _targets[level];
            var end = candidate.Start + _durations[level];

            if (!FitsTimeline(candidate.ResourceId, candidate.Start, end))
            {
                return false;
            }

            if (_precedencesByMatch.TryGetValue(matchId, out var precedences))
            {
                foreach (var link in precedences)
                {
                    if (!_occupations.TryGetValue(link.OtherMatchId, out var other))
                    {
                        continue;
                    }

                    var violated = link.IsPredecessor
                        ? end + link.MinimumDelay > other.Start
                        : candidate.Start < other.End + link.MinimumDelay;
                    if (violated)
                    {
                        return false;
                    }
                }
            }

            if (_separationsByMatch.TryGetValue(matchId, out var separations))
            {
                foreach (var link in separations)
                {
                    if (_occupations.TryGetValue(link.OtherMatchId, out var other)
                        && !RespectsSeparation(candidate.Start, end, other.Start, other.End, link.Separation))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Occupations on one resource never overlap and respect the gap pairwise (validated for Fixed,
        /// enforced for Targets), so checking the two chronological neighbours is enough.
        /// </summary>
        private bool FitsTimeline(ResourceId resourceId, DateTimeOffset start, DateTimeOffset end)
        {
            if (!_timelines.TryGetValue(resourceId, out var timeline) || timeline.Count == 0)
            {
                return true;
            }

            var next = LowerBound(timeline, start);
            if (next < timeline.Count && end + _gap > timeline[next].Start)
            {
                return false;
            }

            return next == 0 || timeline[next - 1].End + _gap <= start;
        }

        private CapacityCheck CheckGroupCapacity()
        {
            for (var group = 0; group < _groupRemaining.Length; group++)
            {
                if (_groupSizes[group] < 2 || _groupRemaining[group] == 0)
                {
                    continue;
                }

                var check = CheckCapacity(group, _groupLastPosition[group] + 1, _groupRemaining[group]);
                if (check != CapacityCheck.Sufficient)
                {
                    return check;
                }
            }

            foreach (var groups in _classGroups)
            {
                var needed = groups.Sum(group => _groupRemaining[group]);
                if (needed < 2)
                {
                    continue;
                }

                var check = CheckCapacity(groups[0], 0, needed);
                if (check != CapacityCheck.Sufficient)
                {
                    return check;
                }
            }

            return CapacityCheck.Sufficient;
        }

        /// <summary>
        /// Counts, from <paramref name="firstPosition"/> in the group's domain, how many occupations still fit
        /// together (earliest-first greedy per resource, which is optimal for equal durations).
        /// </summary>
        private CapacityCheck CheckCapacity(int group, int firstPosition, int needed)
        {
            var domain = _groupDomains[group];
            var duration = _groupDurations[group];
            var fitting = 0;
            ResourceId? resource = null;
            DateTimeOffset? lastEnd = null;

            for (var position = firstPosition; position < domain.Length; position++)
            {
                if (!Step())
                {
                    return CapacityCheck.LimitReached;
                }

                var candidate = domain[position];
                if (!candidate.ResourceId.Equals(resource))
                {
                    resource = candidate.ResourceId;
                    lastEnd = null;
                }

                var end = candidate.Start + duration;
                if ((lastEnd is { } previousEnd && previousEnd + _gap > candidate.Start)
                    || !FitsTimeline(candidate.ResourceId, candidate.Start, end))
                {
                    continue;
                }

                lastEnd = end;
                fitting++;
                if (fitting >= needed)
                {
                    return CapacityCheck.Sufficient;
                }
            }

            return CapacityCheck.Insufficient;
        }

        private void Apply(int level, int position, Candidate candidate, MatchId root, bool setBound)
        {
            var matchId = _targets[level];
            AddOccupation(matchId, new Occupation(candidate.ResourceId, candidate.Start, candidate.Start + _durations[level]));

            var previousBound = _componentBound[root];
            if (setBound)
            {
                _componentBound[root] = candidate.Start;
            }

            var group = _groupOf[level];
            var previousGroupPosition = -1;
            if (group >= 0)
            {
                previousGroupPosition = _groupLastPosition[group];
                _groupLastPosition[group] = position;
                _groupRemaining[group]--;
            }

            _undo.Add(new Effect(matchId, root, setBound, previousBound, group, previousGroupPosition));
        }

        private void Undo()
        {
            var effect = _undo[^1];
            _undo.RemoveAt(_undo.Count - 1);

            var occupation = _occupations[effect.MatchId];
            _occupations.Remove(effect.MatchId);
            var timeline = _timelines[occupation.ResourceId];
            timeline.RemoveAt(LowerBound(timeline, occupation.Start));

            if (effect.BoundChanged)
            {
                _componentBound[effect.Root] = effect.PreviousBound;
            }

            if (effect.Group >= 0)
            {
                _groupLastPosition[effect.Group] = effect.PreviousGroupPosition;
                _groupRemaining[effect.Group]++;
            }
        }

        private void AddOccupation(MatchId matchId, Occupation occupation)
        {
            _occupations[matchId] = occupation;
            if (!_timelines.TryGetValue(occupation.ResourceId, out var timeline))
            {
                timeline = [];
                _timelines[occupation.ResourceId] = timeline;
            }

            timeline.Insert(LowerBound(timeline, occupation.Start), occupation);
        }

        private Schedule ToSchedule()
        {
            var assignments = _occupations
                .Select(pair => new ScheduleAssignment(pair.Key, pair.Value.ResourceId, pair.Value.Start))
                .OrderBy(a => a.MatchId.Value)
                .ToArray();
            return new Schedule(assignments);
        }

        private readonly record struct PrecedenceLink(MatchId OtherMatchId, bool IsPredecessor, TimeSpan MinimumDelay);

        private readonly record struct MatchSeparation(MatchId OtherMatchId, TimeSpan Separation);

        private readonly record struct Effect(
            MatchId MatchId,
            MatchId Root,
            bool BoundChanged,
            DateTimeOffset? PreviousBound,
            int Group,
            int PreviousGroupPosition);
    }
}
