// -----------------------------------------------------------------------
// <copyright file="CascadeReplace.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages.CascadeReplace;

/// <summary>
/// Replaces one stale resolution and the stale resolutions that depend on it, in topological order.
/// Direct assignments are never written. A completed phase blocks the command.
/// </summary>
public static class CascadeReplace
{
    /// <summary>
    /// Computes the version token, the played matches, and the replacements.
    /// The stages and matches passed in are not modified.
    /// </summary>
    public static CascadeReplaceResult Plan(
        Competition competition,
        StageId originStageId,
        CascadeReplaceTarget target,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Match> matches,
        IClock clock,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        Require(competition, target, stages, matches, clock);
        var token = CascadeReplaceVersion.Compute(stages, matches, drawsByStage, penaltiesByStage);
        var scratchStages = stages.Select(CascadeAggregateCopy.Copy).ToList();
        var scratchMatches = matches.Select(CascadeAggregateCopy.Copy).ToList();
        var (played, replacements) = ApplyAll(
            competition,
            originStageId,
            target,
            scratchStages,
            drawsByStage,
            scratchMatches,
            clock,
            penaltiesByStage);
        return new CascadeReplaceResult(token, Describe(competition, stages, played), replacements);
    }

    /// <summary>
    /// Replays the confirmed occupant and the stale chain around it.
    /// Callers persist with a single save. This method does not.
    /// </summary>
    public static CascadeReplaceResult Execute(
        Competition competition,
        StageId originStageId,
        CascadeReplaceTarget target,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Match> matches,
        IClock clock,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        Require(competition, target, stages, matches, clock);
        var token = CascadeReplaceVersion.Compute(stages, matches, drawsByStage, penaltiesByStage);
        var (played, replacements) = ApplyAll(
            competition,
            originStageId,
            target,
            stages,
            drawsByStage,
            matches,
            clock,
            penaltiesByStage);
        return new CascadeReplaceResult(token, Describe(competition, stages, played), replacements);
    }

    private static (List<CascadePlayedMatch> Played, List<CascadeReplacement> Replacements) ApplyAll(
        Competition competition,
        StageId originStageId,
        CascadeReplaceTarget target,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Match> matches,
        IClock clock,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var summaries = Summaries(matches);
        var inspection = ResolutionFreshnessInspection.Inspect(
            competition,
            stages,
            drawsByStage,
            summaries,
            penaltiesByStage);
        var layers = Order(competition, originStageId, target, stages, drawsByStage, inspection.Assessments);
        var played = new List<CascadePlayedMatch>();
        var replacements = new List<CascadeReplacement>();
        var touchedStages = new HashSet<Guid>();
        foreach (var layer in layers)
        {
            summaries = Summaries(matches);
            inspection.Refresh(competition, stages, drawsByStage, summaries, penaltiesByStage);
            var assessments = inspection.Assessments;
            touchedStages.Clear();
            foreach (var stage in stages)
            {
                var nodes = layer
                    .Where(node => node.StageId == stage.Id.Value)
                    .OrderBy(node => node.SourcePathId, StringComparer.Ordinal)
                    .ToList();
                if (nodes.Count == 0)
                {
                    continue;
                }

                var playedBefore = played.Count;
                Apply(stage, nodes, assessments, matches, clock, played, replacements);
                touchedStages.Add(stage.Id.Value);
                var newlyInvalidated = played
                    .Skip(playedBefore)
                    .Where(row => row.StageId == stage.Id.Value)
                    .Select(row => CascadeReplaceTreeDownstream.BracketPairKeyForMatch(stage, row.MatchId))
                    .OfType<string>();
                CascadeReplaceTreeDownstream.PropagateFromInvalidatedPairs(
                    stage,
                    newlyInvalidated,
                    matches,
                    clock,
                    played);
            }

            summaries = Summaries(matches);
            inspection.Refresh(competition, stages, drawsByStage, summaries, penaltiesByStage);
            CascadeReplaceDownstreamRelease.ReleaseIndeterminateSlots(
                competition,
                touchedStages,
                stages,
                drawsByStage,
                matches,
                clock,
                penaltiesByStage,
                inspection.Assessments);
        }

        WithdrawnEntryForfeit.SettlePlacedMatches(competition, stages, matches, clock);
        return (played, replacements);
    }

    // Names come from the entry ids stored on the row. Stages supply the phase and the leg.
    // Matches are left unread: Execute may already have replaced the participants.
    private static CascadePlayedMatch[] Describe(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyList<CascadePlayedMatch> played) =>
    [
        .. played
            .Select(row => row with
            {
                HomeName = EntryDisplayName(competition, row.HomeEntryId),
                AwayName = EntryDisplayName(competition, row.AwayEntryId),
                StageName = PhaseName(stages, row.StageId),
                LegIndex = LegWhenMultiLeg(stages, row.StageId, row.MatchId)
            })
    ];

    private static string? EntryDisplayName(Competition competition, Guid? entryId)
    {
        if (entryId is not { } id)
        {
            return null;
        }

        var name = competition.Entries.FirstOrDefault(entry => entry.Id.Value == id)?.DisplayName;
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }

    private static string? PhaseName(IReadOnlyList<Stage> stages, Guid stageId)
    {
        var name = stages.FirstOrDefault(stage => stage.Id.Value == stageId)?.Name.Value;
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }

    // A single attachment stays null, including a lone leg 1.
    // More than one leg in the format, or more than one attachment on the fixture, exposes the leg.
    private static int? LegWhenMultiLeg(IReadOnlyList<Stage> stages, Guid stageId, Guid matchId)
    {
        var stage = stages.FirstOrDefault(candidate => candidate.Id.Value == stageId);
        if (stage is null)
        {
            return null;
        }

        foreach (var round in stage.Rounds)
        {
            foreach (var fixture in round.Fixtures)
            {
                var attachment = fixture.Attachments.FirstOrDefault(row => row.MatchId.Value == matchId);
                if (attachment is null)
                {
                    continue;
                }

                var legs = Stage.ResolveEffectiveTieFormat(round, stage.Regulation).NumberOfLegs;
                var multiLeg = legs > 1 || fixture.Attachments.Count > 1;
                return multiLeg ? attachment.LegIndex : null;
            }
        }

        return null;
    }

    private static void Require(
        Competition competition,
        CascadeReplaceTarget target,
        IReadOnlyList<Stage> stages,
        IReadOnlyList<Match> matches,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(clock);
    }

    private static List<List<ResolutionNode>> Order(
        Competition competition,
        StageId originStageId,
        CascadeReplaceTarget target,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<ResolutionOccupantAssessment> assessments)
    {
        var selected = assessments.FirstOrDefault(assessment => IsTarget(assessment, originStageId, target));
        if (selected is null)
        {
            throw Fail("The resolution occupant was not found.", ApplicationErrorCodes.CascadeReplaceOccupantNotFound);
        }

        if (selected.Kind == ResolutionProvenanceKind.Direct)
        {
            throw Fail(
                "A direct assignment is never replaced.",
                ApplicationErrorCodes.CascadeReplaceDirectAssignment);
        }

        if (selected.Kind is not (ResolutionProvenanceKind.Qualification or ResolutionProvenanceKind.Progression))
        {
            throw Fail(
                "Only a qualification or progression occupant can be replaced.",
                ApplicationErrorCodes.CascadeReplaceNotReplayable);
        }

        if (selected.State != StructureResolutionFreshness.Perime)
        {
            throw Fail(
                "The occupant is not stale.",
                ApplicationErrorCodes.CascadeReplaceNotStale);
        }

        var nodes = assessments
            .Where(assessment => assessment.Kind is ResolutionProvenanceKind.Qualification
                or ResolutionProvenanceKind.Progression)
            .GroupBy(assessment => (assessment.StageId, assessment.SourcePathId))
            .Select(group => new ResolutionNode(group.Key.StageId, group.Key.SourcePathId, [.. group]))
            .ToList();
        var origin = nodes.Single(node =>
            node.StageId == selected.StageId && node.SourcePathId == selected.SourcePathId);
        origin.IsOrigin = true;

        var forward = Edges(stages, nodes);
        var closure = Closure(origin, nodes, forward);
        if (HasCycle(closure, forward))
        {
            throw Fail("The resolution chain contains a cycle.", ApplicationErrorCodes.CascadeReplaceCycle);
        }

        foreach (var node in closure)
        {
            var stage = stages.First(candidate => candidate.Id.Value == node.StageId);
            if (stage.Status == StageStatus.Completed)
            {
                throw Fail(
                    $"Phase '{stage.Id}' is completed and blocks the cascade.",
                    ApplicationErrorCodes.CascadeReplaceCompleted);
            }

            if (node.Members.Any(member =>
                    member is { Target: StructureResolutionOccupantTarget.Slot, SlotKey: { } slotKey }
                    && stage.DirectAssignments.Any(assignment =>
                        string.Equals(assignment.SlotKey, slotKey, StringComparison.Ordinal))))
            {
                throw Fail(
                    "A direct assignment is never replaced.",
                    ApplicationErrorCodes.CascadeReplaceDirectAssignment);
            }
        }

        return Layers(closure, forward);
    }

    // Writes every replacement of one stage as a whole: matches first, then the composition.
    private static void Apply(
        Stage stage,
        IReadOnlyList<ResolutionNode> nodes,
        IReadOnlyList<ResolutionOccupantAssessment> assessments,
        IReadOnlyList<Match> matches,
        IClock clock,
        List<CascadePlayedMatch> played,
        List<CascadeReplacement> replacements)
    {
        var paths = ResolvePaths(stage, nodes, assessments);
        if (paths.Count == 0)
        {
            return;
        }

        var moves = new Dictionary<EntryId, EntryId>();
        foreach (var path in paths)
        {
            foreach (var previous in path.Previous.Where(previous => !previous.Equals(path.Next)))
            {
                moves.TryAdd(previous, path.Next);
            }
        }

        var previousEntries = paths.SelectMany(path => path.Previous).Distinct().ToList();
        var nextEntries = paths.Select(path => path.Next).ToHashSet();
        var departures = previousEntries.Where(previous => !nextEntries.Contains(previous)).ToList();
        var arrivals = nextEntries.Where(next => !previousEntries.Contains(next)).ToHashSet();
        EnsureNotClaimedElsewhere(stage, paths, assessments, arrivals);

        var slots = SlotWrites(stage, paths, departures, moves, arrivals);
        var groups = GroupWrites(paths);
        var alignment = new CascadeMatchAlignment(stage, matches);
        foreach (var write in slots)
        {
            alignment.TargetSlot(write.SlotKey, write.EntryId);
        }

        TargetGroupMatches(stage, groups, alignment);

        var placedAfter = PlacedAfter(stage, slots, groups);
        var leaving = departures.Where(previous => !placedAfter.Contains(previous)).ToList();
        EnsureNoMatchesOfHandAddedTeam(stage, paths, leaving, alignment);
        TargetPopulationMatches(stage, leaving, moves, arrivals, alignment);
        alignment.Apply(clock, played);

        var slotsBefore = stage.Slots.ToDictionary(slot => slot.SlotKey, slot => slot.EntryId, StringComparer.Ordinal);
        stage.ApplyResolvedReplacements(
            new ResolvedReplacementBatch(
                [.. paths.Select(path => (path.Next, path.Provenance))],
                slots,
                groups,
                moves,
                departures),
            clock,
            MaterializedParticipantSnapshots.FromMatches(matches.Where(match => match.StageId.Equals(stage.Id))));

        foreach (var write in slots)
        {
            if (slotsBefore[write.SlotKey] is { } previous && !previous.Equals(write.EntryId))
            {
                replacements.Add(new CascadeReplacement(
                    stage.Id.Value,
                    StructureResolutionOccupantTarget.Slot,
                    write.SlotKey,
                    null,
                    previous.Value,
                    write.EntryId.Value));
            }
        }

        replacements.AddRange(groups
            .Where(write => !write.PreviousEntryId.Equals(write.EntryId))
            .Select(write => new CascadeReplacement(
                stage.Id.Value,
                StructureResolutionOccupantTarget.Group,
                null,
                write.GroupId.Value,
                write.PreviousEntryId.Value,
                write.EntryId.Value)));

        replacements.AddRange(departures
            .Where(previous => !Referenced(stage, previous))
            .Select(previous => new CascadeReplacement(
                stage.Id.Value,
                StructureResolutionOccupantTarget.Population,
                null,
                null,
                previous.Value,
                Successor(previous, moves, arrivals).Value)));
    }

    private static List<PathReplacement> ResolvePaths(
        Stage stage,
        IReadOnlyList<ResolutionNode> nodes,
        IReadOnlyList<ResolutionOccupantAssessment> assessments)
    {
        var paths = new List<PathReplacement>(nodes.Count);
        foreach (var node in nodes)
        {
            var members = assessments
                .Where(assessment =>
                    assessment.StageId == stage.Id.Value
                    && assessment.SourcePathId == node.SourcePathId
                    && assessment.Kind is ResolutionProvenanceKind.Qualification or ResolutionProvenanceKind.Progression)
                .ToList();
            if (members.Count == 0)
            {
                continue;
            }

            var replay = members.FirstOrDefault(member =>
                member.ReplayEntryId is not null && member.ReplayFingerprint is not null);
            if (replay?.ReplayEntryId is not { } replayId || replay.ReplayFingerprint is not { } fingerprint)
            {
                if (node.IsOrigin)
                {
                    throw Fail(
                        "The selection is indeterminate and cannot be replaced.",
                        ApplicationErrorCodes.CascadeReplaceIndeterminate);
                }

                continue;
            }

            paths.Add(new PathReplacement(
                new EntryId(replayId),
                new ResolutionProvenance(replay.Kind, replay.SourcePathId, fingerprint),
                [.. members.Select(member => new EntryId(member.EntryId)).Distinct()],
                members.FirstOrDefault(member =>
                    member is { Target: StructureResolutionOccupantTarget.Slot, SlotKey: not null }),
                members.FirstOrDefault(member =>
                    member is { Target: StructureResolutionOccupantTarget.Group, GroupId: not null })));
        }

        return paths;
    }

    // A team added to the phase by hand stays in it, so nothing says whether its matches follow it or the path.
    private static void EnsureNoMatchesOfHandAddedTeam(
        Stage stage,
        IReadOnlyList<PathReplacement> paths,
        IReadOnlyList<EntryId> leaving,
        CascadeMatchAlignment alignment)
    {
        if (stage.IsSwiss)
        {
            return;
        }

        var fromPopulation = paths
            .Where(path => path.Slot is null && path.Group is null)
            .SelectMany(path => path.Previous)
            .ToHashSet();
        if (leaving.Any(previous =>
                fromPopulation.Contains(previous)
                && stage.ManualEntries.Any(entry => entry.EntryId.Equals(previous))
                && alignment.HasMatchFor(previous)))
        {
            throw Fail(
                "A team that would leave was also added to the phase by hand and has matches.",
                ApplicationErrorCodes.CascadeReplaceDirectAssignment);
        }
    }

    // Cases and groups refuse a duplicate on their own. Two population paths would silently share one entry,
    // so one without a readable successor that still holds an arriving team blocks the replacement.
    private static void EnsureNotClaimedElsewhere(
        Stage stage,
        IReadOnlyList<PathReplacement> paths,
        IReadOnlyList<ResolutionOccupantAssessment> assessments,
        HashSet<EntryId> arrivals)
    {
        var incoming = paths
            .Where(path => path.Slot is null && path.Group is null && arrivals.Contains(path.Next))
            .Select(path => path.Next)
            .ToHashSet();
        var placedPaths = assessments
            .Where(assessment =>
                assessment.StageId == stage.Id.Value
                && assessment.Target != StructureResolutionOccupantTarget.Population)
            .Select(assessment => assessment.SourcePathId)
            .ToHashSet(StringComparer.Ordinal);
        if (assessments.Any(assessment =>
                assessment.StageId == stage.Id.Value
                && assessment.Kind is ResolutionProvenanceKind.Qualification or ResolutionProvenanceKind.Progression
                && (assessment.State == StructureResolutionFreshness.Indetermine
                    || (assessment.State == StructureResolutionFreshness.Perime && assessment.ReplayEntryId is null))
                && !placedPaths.Contains(assessment.SourcePathId)
                && incoming.Contains(new EntryId(assessment.EntryId))))
        {
            throw Fail(
                "A linked selection has no readable successor and cannot be replaced.",
                ApplicationErrorCodes.CascadeReplaceIndeterminate);
        }
    }

    private static List<ResolvedSlotReplacement> SlotWrites(
        Stage stage,
        IReadOnlyList<PathReplacement> paths,
        IReadOnlyList<EntryId> departures,
        Dictionary<EntryId, EntryId> moves,
        HashSet<EntryId> arrivals)
    {
        var writes = paths
            .Where(path => path.Slot?.SlotKey is not null)
            .Select(path => new ResolvedSlotReplacement(path.Slot!.SlotKey!, path.Next, path.Provenance, false))
            .ToList();
        if (!stage.IsSwiss)
        {
            return writes;
        }

        // A Swiss team that leaves hands its case, filled by hand or by draw, to its successor.
        // A team that only changes rank keeps its case.
        var targeted = writes.Select(write => write.SlotKey).ToHashSet(StringComparer.Ordinal);
        foreach (var previous in departures)
        {
            var occupied = stage.Slots.FirstOrDefault(slot => Nullable.Equals(slot.EntryId, previous));
            if (occupied is null || !targeted.Add(occupied.SlotKey))
            {
                continue;
            }

            var next = Successor(previous, moves, arrivals);
            var provenance = paths.First(path => path.Next.Equals(next)).Provenance;
            writes.Add(new ResolvedSlotReplacement(occupied.SlotKey, next, provenance, true));
        }

        return writes;
    }

    private static List<ResolvedGroupReplacement> GroupWrites(IReadOnlyList<PathReplacement> paths) =>
    [
        .. paths
            .Where(path => path.Group?.GroupId is not null)
            .Select(path => new ResolvedGroupReplacement(
                new GroupId(path.Group!.GroupId!.Value),
                new EntryId(path.Group.EntryId),
                path.Next,
                path.Provenance))
    ];

    // Membership is compared per group: two paths exchanging places inside one group change no match.
    private static void TargetGroupMatches(
        Stage stage,
        IReadOnlyList<ResolvedGroupReplacement> writes,
        CascadeMatchAlignment alignment)
    {
        foreach (var batch in writes.GroupBy(write => write.GroupId))
        {
            var group = stage.Groups.FirstOrDefault(candidate => candidate.Id.Equals(batch.Key));
            if (group is null)
            {
                continue;
            }

            var members = group.EntryIds.ToHashSet();
            var moves = new Dictionary<EntryId, EntryId>();
            foreach (var write in batch.Where(write => !write.PreviousEntryId.Equals(write.EntryId)))
            {
                moves.TryAdd(write.PreviousEntryId, write.EntryId);
            }

            var incoming = batch.Select(write => write.EntryId).ToHashSet();
            var arrivals = incoming.Where(entry => !members.Contains(entry)).ToHashSet();
            var successors = moves.Keys
                .Where(previous => !incoming.Contains(previous))
                .ToDictionary(previous => previous, previous => Successor(previous, moves, arrivals));
            alignment.TargetSuccessors(
                successors,
                match => (match.HomeEntryId is not { } home || members.Contains(home))
                         && (match.AwayEntryId is not { } away || members.Contains(away)));
        }
    }

    // Swiss pairings are produced round by round: the domain refuses the change instead of rewriting them.
    private static void TargetPopulationMatches(
        Stage stage,
        IReadOnlyList<EntryId> leaving,
        Dictionary<EntryId, EntryId> moves,
        HashSet<EntryId> arrivals,
        CascadeMatchAlignment alignment)
    {
        if (stage.IsSwiss)
        {
            return;
        }

        var successors = new Dictionary<EntryId, EntryId>();
        foreach (var previous in leaving.Where(alignment.HasMatchFor))
        {
            var next = Successor(previous, moves, arrivals);
            if (!arrivals.Contains(next) || stage.CompositionEntries.Any(entry => entry.EntryId.Equals(next)))
            {
                throw new DomainException(
                    $"Entry '{next}' is already in the phase and cannot take over the matches of '{previous}'.",
                    StageErrorCodes.DuplicateEntry);
            }

            successors.Add(previous, next);
        }

        alignment.TargetSuccessors(successors, _ => true);
    }

    // Follows the paths from a leaving team until one that brings a team in.
    private static EntryId Successor(
        EntryId previous,
        Dictionary<EntryId, EntryId> moves,
        HashSet<EntryId> arrivals)
    {
        var current = previous;
        var visited = new HashSet<EntryId>();
        while (visited.Add(current) && moves.TryGetValue(current, out var next))
        {
            current = next;
            if (arrivals.Contains(current))
            {
                break;
            }
        }

        return current;
    }

    private static HashSet<EntryId> PlacedAfter(
        Stage stage,
        IReadOnlyList<ResolvedSlotReplacement> slots,
        IReadOnlyList<ResolvedGroupReplacement> groups)
    {
        var occupants = MaterializedOpponentCoherenceValidator.CopySlotOccupants(stage);
        foreach (var write in slots)
        {
            occupants[write.SlotKey] = write.EntryId;
        }

        var placed = occupants.Values.OfType<EntryId>().ToHashSet();
        foreach (var group in stage.Groups)
        {
            var removed = groups.Where(write => write.GroupId.Equals(group.Id)).Select(write => write.PreviousEntryId);
            placed.UnionWith(group.EntryIds.Except(removed));
        }

        placed.UnionWith(groups.Select(write => write.EntryId));
        placed.UnionWith(stage.DirectAssignments.Select(assignment => assignment.EntryId));
        return placed;
    }

    internal static bool Referenced(Stage stage, EntryId entryId) =>
        stage.Slots.Any(slot => slot.EntryId is { } occupant && occupant.Equals(entryId))
        || stage.Groups.Any(group => group.EntryIds.Contains(entryId))
        || stage.DirectAssignments.Any(assignment => assignment.EntryId.Equals(entryId));

    private static bool IsTarget(
        ResolutionOccupantAssessment assessment,
        StageId originStageId,
        CascadeReplaceTarget target) =>
        assessment.StageId == originStageId.Value
        && assessment.Target == target.Target
        && assessment.EntryId == target.EntryId
        && (target.Target != StructureResolutionOccupantTarget.Slot
            || string.Equals(assessment.SlotKey, target.SlotKey, StringComparison.Ordinal))
        && (target.Target != StructureResolutionOccupantTarget.Group
            || assessment.GroupId == target.GroupId);

    private static bool ShareCupFormSourcePair(ResolutionNode left, ResolutionNode right) =>
        CupFormFeedPath.TryParse(left.SourcePathId, out var leftPath)
        && CupFormFeedPath.TryParse(right.SourcePathId, out var rightPath)
            && leftPath.SourceStageId == rightPath.SourceStageId
              && string.Equals(leftPath.SourcePairKey, rightPath.SourcePairKey, StringComparison.Ordinal);

    private static Dictionary<ResolutionNode, List<ResolutionNode>> Edges(
        IReadOnlyList<Stage> stages,
        IReadOnlyList<ResolutionNode> nodes)
    {
        var edges = nodes.ToDictionary(node => node, _ => new List<ResolutionNode>());
        var stagesById = stages.ToDictionary(stage => stage.Id.Value);
        foreach (var upstream in nodes)
        {
            foreach (var downstream in nodes)
            {
                if (ReferenceEquals(upstream, downstream))
                {
                    continue;
                }

                if (ShareCupFormSourcePair(upstream, downstream))
                {
                    continue;
                }

                if (TryCupFormStructuralEdge(stagesById, upstream, downstream, out var structural))
                {
                    if (structural)
                    {
                        edges[upstream].Add(downstream);
                    }

                    continue;
                }

                if (downstream.DependsOnStageIds.Contains(upstream.StageId)
                    && downstream.DependsOnEntryIds.Contains(upstream.EntryId))
                {
                    edges[upstream].Add(downstream);
                }
            }
        }

        return edges;
    }

    private static bool TryCupFormStructuralEdge(
        Dictionary<Guid, Stage> stagesById,
        ResolutionNode upstream,
        ResolutionNode downstream,
        out bool isEdge)
    {
        isEdge = false;
        if (!CupFormFeedPath.TryParse(downstream.SourcePathId, out var downstreamPath))
        {
            return false;
        }

        if (!CupFormFeedPath.TryParse(upstream.SourcePathId, out var upstreamPath))
        {
            return false;
        }

        if (downstreamPath.SourceStageId != upstreamPath.SourceStageId)
        {
            return true;
        }

        if (!stagesById.TryGetValue(downstreamPath.SourceStageId, out var stage))
        {
            return true;
        }

        if (stage.FindBracketPair(downstreamPath.SourcePairKey) is not { } confrontation)
        {
            return true;
        }

        isEdge = string.Equals(
                     upstreamPath.DestinationSlotKey,
                     confrontation.SlotAKey,
                     StringComparison.Ordinal)
                 || string.Equals(
                     upstreamPath.DestinationSlotKey,
                     confrontation.SlotBKey,
                     StringComparison.Ordinal);
        return true;
    }

    private static List<ResolutionNode> Closure(
        ResolutionNode origin,
        IReadOnlyList<ResolutionNode> nodes,
        Dictionary<ResolutionNode, List<ResolutionNode>> forward)
    {
        var stale = nodes.Where(node => node.Stale).ToHashSet();
        var reverse = nodes.ToDictionary(node => node, _ => new List<ResolutionNode>());
        foreach (var (upstream, destinations) in forward)
        {
            foreach (var downstream in destinations)
            {
                reverse[downstream].Add(upstream);
            }
        }

        var set = new HashSet<ResolutionNode> { origin };
        var queue = new Queue<ResolutionNode>();
        queue.Enqueue(origin);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();

            // Stale paths of one stage that exchange teams cannot be replaced one at a time.
            foreach (var next in forward[current]
                         .Concat(reverse[current])
                         .Concat(nodes.Where(node => node.StageId == current.StageId && node.SharesTeamWith(current))))
            {
                if (!stale.Contains(next) || !set.Add(next))
                {
                    continue;
                }

                queue.Enqueue(next);
            }
        }

        return [.. set];
    }

    private static bool HasCycle(
        IReadOnlyList<ResolutionNode> closure,
        Dictionary<ResolutionNode, List<ResolutionNode>> forward)
    {
        var inSet = closure.ToHashSet();
        var color = closure.ToDictionary(node => node, _ => 0);
        return closure.Any(node => color[node] == 0 && visit(node));

        bool visit(ResolutionNode node)
        {
            color[node] = 1;
            if (forward[node].Any(next =>
                    inSet.Contains(next) && (color[next] == 1 || (color[next] == 0 && visit(next)))))
            {
                return true;
            }

            color[node] = 2;
            return false;
        }
    }

    // Each layer only depends on the layers before it.
    private static List<List<ResolutionNode>> Layers(
        IReadOnlyList<ResolutionNode> closure,
        Dictionary<ResolutionNode, List<ResolutionNode>> forward)
    {
        var inSet = closure.ToHashSet();
        var incoming = closure.ToDictionary(node => node, _ => 0);
        foreach (var node in closure)
        {
            foreach (var next in forward[node].Where(inSet.Contains))
            {
                incoming[next]++;
            }
        }

        var layers = new List<List<ResolutionNode>>();
        var current = closure.Where(node => incoming[node] == 0).ToList();
        while (current.Count > 0)
        {
            layers.Add(current);
            var following = new List<ResolutionNode>();
            foreach (var next in current.SelectMany(node => forward[node]).Where(inSet.Contains))
            {
                if (--incoming[next] == 0)
                {
                    following.Add(next);
                }
            }

            current = following;
        }

        return layers;
    }

    private static Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> Summaries(IReadOnlyList<Match> matches) =>
        matches
            .GroupBy(match => match.StageId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<MatchSummaryRow>)[
                    .. group.Select(match => new MatchSummaryRow(
                        match.Id,
                        match.StageId,
                        match.Status,
                        match.HomeEntryId,
                        match.AwayEntryId,
                        match.Result,
                        match.HasObservedLive))
                ]);

    private static ApplicationFailureException Fail(string message, string code) =>
        new(message, code);

    private sealed record PathReplacement(
        EntryId Next,
        ResolutionProvenance Provenance,
        IReadOnlyList<EntryId> Previous,
        ResolutionOccupantAssessment? Slot,
        ResolutionOccupantAssessment? Group);

    private sealed class ResolutionNode(
        Guid stageId,
        string sourcePathId,
        IReadOnlyList<ResolutionOccupantAssessment> members)
    {
        public Guid StageId { get; } = stageId;

        public string SourcePathId { get; } = sourcePathId;

        public IReadOnlyList<ResolutionOccupantAssessment> Members { get; } = members;

        public bool IsOrigin { get; set; }

        public bool Stale => Members.Any(member => member.State == StructureResolutionFreshness.Perime);

        public Guid EntryId => Members[0].EntryId;

        public bool SharesTeamWith(ResolutionNode other) => Teams.Overlaps(other.Teams);

        // Teams the path holds today and the one it would supply.
        private HashSet<Guid> Teams { get; } =
        [
            .. members.Select(member => member.EntryId),
            .. members.Where(member => member.ReplayEntryId is not null).Select(member => member.ReplayEntryId!.Value)
        ];

        public HashSet<Guid> DependsOnStageIds { get; } =
        [
            .. members.Where(member => member.DependsOnStageId is not null)
                .Select(member => member.DependsOnStageId!.Value)
        ];

        public HashSet<Guid> DependsOnEntryIds { get; } =
            [.. members.SelectMany(member => member.DependsOnEntryIds)];
    }
}
