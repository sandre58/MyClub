// -----------------------------------------------------------------------
// <copyright file="CascadeReplace.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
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
        var order = Order(competition, originStageId, target, stages, drawsByStage, matches, penaltiesByStage);
        var played = new List<CascadePlayedMatch>();
        var replacements = new List<CascadeReplacement>();
        var touchedStages = new HashSet<Guid>();
        foreach (var node in order)
        {
            var playedBefore = played.Count;
            Apply(node, competition, stages, drawsByStage, matches, clock, played, replacements, penaltiesByStage);
            touchedStages.Add(node.StageId);
            var stage = stages.First(candidate => candidate.Id.Value == node.StageId);
            var newlyInvalidated = played
                .Skip(playedBefore)
                .Where(row => row.StageId == node.StageId)
                .Select(row => CascadeReplaceTreeDownstream.BracketPairKeyForMatch(stage, row.MatchId))
                .OfType<string>();
            CascadeReplaceTreeDownstream.PropagateFromInvalidatedPairs(
                stage,
                newlyInvalidated,
                matches,
                clock,
                played);
            CascadeReplaceDownstreamRelease.ReleaseIndeterminateSlots(
                competition,
                touchedStages,
                stages,
                drawsByStage,
                matches,
                clock,
                penaltiesByStage);
        }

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

    private static List<ResolutionNode> Order(
        Competition competition,
        StageId originStageId,
        CascadeReplaceTarget target,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Match> matches,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var assessments = ResolutionFreshnessDetector.Inspect(competition, stages, drawsByStage, Summaries(matches), penaltiesByStage);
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

        return Topological(closure, forward);
    }

    private static void Apply(
        ResolutionNode node,
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Match> matches,
        IClock clock,
        List<CascadePlayedMatch> played,
        List<CascadeReplacement> replacements,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var assessments = ResolutionFreshnessDetector.Inspect(competition, stages, drawsByStage, Summaries(matches), penaltiesByStage);
        var members = assessments
            .Where(assessment =>
                assessment.StageId == node.StageId
                && assessment.SourcePathId == node.SourcePathId
                && assessment.Kind is ResolutionProvenanceKind.Qualification or ResolutionProvenanceKind.Progression)
            .ToList();
        if (members.Count == 0)
        {
            return;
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

            return;
        }

        var stage = stages.First(candidate => candidate.Id.Value == node.StageId);
        var next = new EntryId(replayId);
        var stageMatches = matches.Where(match => match.StageId.Equals(stage.Id)).ToArray();
        var provenance = new ResolutionProvenance(replay.Kind, replay.SourcePathId, fingerprint);
        var slot = members.FirstOrDefault(member =>
            member is { Target: StructureResolutionOccupantTarget.Slot, SlotKey: not null });
        var group = members.FirstOrDefault(member =>
            member is { Target: StructureResolutionOccupantTarget.Group, GroupId: not null });

        if (slot?.SlotKey is { } slotKey)
        {
            CascadeMatchAlignment.AlignSlot(stage, slotKey, next, stageMatches, clock, played);
        }

        if (group is not null)
        {
            CascadeMatchAlignment.AlignEntry(stage, new EntryId(group.EntryId), next, stageMatches, clock, played);
        }

        var snapshots = MaterializedParticipantSnapshots.FromMatches(stageMatches);
        stage.AddResolvedPopulationEntry(next, clock, provenance);

        if (slot?.SlotKey is { } key)
        {
            var before = stage.FindSlot(key)?.EntryId;
            stage.ApplyResolvedEntry(key, next, clock, provenance, snapshots);
            if (before is { } previous && !previous.Equals(next))
            {
                replacements.Add(new CascadeReplacement(
                    stage.Id.Value,
                    StructureResolutionOccupantTarget.Slot,
                    key,
                    null,
                    previous.Value,
                    next.Value));
            }
        }

        if (stage.IsSwiss)
        {
            foreach (var previousId in members.Select(member => member.EntryId).Distinct())
            {
                if (previousId == next.Value)
                {
                    continue;
                }

                var previous = new EntryId(previousId);
                var occupied = stage.Slots.FirstOrDefault(candidate =>
                    candidate.EntryId is { } occupant && occupant.Equals(previous));
                if (occupied is null)
                {
                    continue;
                }

                if (slot?.SlotKey is { } targeted
                    && string.Equals(targeted, occupied.SlotKey, StringComparison.Ordinal))
                {
                    continue;
                }

                stage.ReplaceSlotOccupantKeepingPosition(
                    occupied.SlotKey,
                    next,
                    clock,
                    provenance,
                    snapshots);
                replacements.Add(new CascadeReplacement(
                    stage.Id.Value,
                    StructureResolutionOccupantTarget.Slot,
                    occupied.SlotKey,
                    null,
                    previous.Value,
                    next.Value));
            }
        }

        if (group?.GroupId is { } groupValue)
        {
            var groupId = new GroupId(groupValue);
            var previous = new EntryId(group.EntryId);
            if (!previous.Equals(next))
            {
                stage.RemoveResolvedGroupEntry(groupId, previous, snapshots);
            }

            stage.ApplyResolvedGroupEntry(groupId, next, provenance);
            if (!previous.Equals(next))
            {
                replacements.Add(new CascadeReplacement(
                    stage.Id.Value,
                    StructureResolutionOccupantTarget.Group,
                    null,
                    groupValue,
                    previous.Value,
                    next.Value));
            }
        }

        foreach (var previousId in members.Select(member => member.EntryId).Distinct())
        {
            if (previousId == next.Value)
            {
                continue;
            }

            var previous = new EntryId(previousId);
            foreach (var form in stage.FormPathResolutions.Where(row => row.EntryId.Equals(previous)).ToArray())
            {
                stage.RecordFormPathResolution(form.PathFingerprint, next);
            }

            if (Referenced(stage, previous))
            {
                continue;
            }

            stage.RemoveResolvedPopulationEntry(previous, clock, snapshots);
            replacements.Add(new CascadeReplacement(
                stage.Id.Value,
                StructureResolutionOccupantTarget.Population,
                null,
                null,
                previous.Value,
                next.Value));
        }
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
            foreach (var next in forward[current].Concat(reverse[current]))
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

    private static List<ResolutionNode> Topological(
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

        var queue = new Queue<ResolutionNode>(incoming.Where(pair => pair.Value == 0).Select(pair => pair.Key));
        var ordered = new List<ResolutionNode>(closure.Count);
        while (queue.Count > 0)
        {
            var node = queue.Dequeue();
            ordered.Add(node);
            foreach (var next in forward[node].Where(inSet.Contains))
            {
                incoming[next]--;
                if (incoming[next] == 0)
                {
                    queue.Enqueue(next);
                }
            }
        }

        return ordered;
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

        public HashSet<Guid> DependsOnStageIds { get; } =
        [
            .. members.Where(member => member.DependsOnStageId is not null)
                .Select(member => member.DependsOnStageId!.Value)
        ];

        public HashSet<Guid> DependsOnEntryIds { get; } =
            [.. members.SelectMany(member => member.DependsOnEntryIds)];
    }
}
