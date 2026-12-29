// -----------------------------------------------------------------------
// <copyright file="QualificationApplyOpportunity.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Source phases whose qualification can be offered as an Overview action.
/// A source is applicable when at least one of its paths still needs applying and none of its paths is blocked.
/// </summary>
internal static class QualificationApplyOpportunity
{
    /// <summary>
    /// Applicable source phases in competition order.
    /// </summary>
    internal static IReadOnlyList<Stage> ApplicableSources(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchAttentionSlice>> matchesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matchesByStage);
        ArgumentNullException.ThrowIfNull(penaltiesByStage);

        var applicable = new List<Stage>();
        foreach (var source in stages)
        {
            var matches = matchesByStage.TryGetValue(source.Id, out var loaded) ? loaded : [];
            if (QualificationApplyReadiness.HasOpenCountingMatch(source, matches))
            {
                continue;
            }

            var paths = QualificationPathReads.Collect(
                competition,
                source,
                stages,
                matches,
                penaltiesByStage);
            if (paths.Count == 0)
            {
                continue;
            }

            var hasPathToApply = false;
            var blocked = false;
            foreach (var path in paths)
            {
                switch (Classify(path))
                {
                    case PathApplyState.ToApply:
                        hasPathToApply = true;
                        break;
                    case PathApplyState.Blocked:
                        blocked = true;
                        break;
                }
            }

            if (hasPathToApply && !blocked)
            {
                applicable.Add(source);
            }
        }

        return applicable;
    }

    private static PathApplyState Classify(QualificationPathRead path)
    {
        if (path.AppliedBeforeWithdrawal)
        {
            return PathApplyState.AlreadyDone;
        }

        if (path.Destination is null)
        {
            return PathApplyState.Blocked;
        }

        var destination = path.Destination;
        if (path.Satisfaction == DestinationSatisfaction.Kind.Satisfied)
        {
            return PathApplyState.AlreadyDone;
        }

        if (destination.Status == StageStatus.Completed)
        {
            return PathApplyState.Blocked;
        }

        if (path.Path.Destination.TargetsSlot)
        {
            return ClassifySlot(destination, path);
        }

        if (path.Path.Destination.TargetsGroup)
        {
            return ClassifyGroup(destination, path);
        }

        if (path.Path.Destination.TargetsPopulation)
        {
            if (DestinationSatisfaction.HoldsQualificationResolution(
                    destination,
                    path.Source.Id,
                    path.Path))
            {
                return PathApplyState.Blocked;
            }

            return PathApplyState.ToApply;
        }

        // Form: a resolved path with another team stays applicable so Swiss reapply can move the previous team.
        return PathApplyState.ToApply;
    }

    private static PathApplyState ClassifySlot(Stage destination, QualificationPathRead path)
    {
        if (path.Satisfaction == DestinationSatisfaction.Kind.Conflict)
        {
            return PathApplyState.Blocked;
        }

        var slotKey = path.Path.Destination.SlotKey;
        if (string.IsNullOrEmpty(slotKey) || destination.FindSlot(slotKey) is null)
        {
            return PathApplyState.Blocked;
        }

        if (destination.DirectAssignments.Any(assignment =>
                string.Equals(assignment.SlotKey, slotKey, StringComparison.Ordinal)))
        {
            return PathApplyState.Blocked;
        }

        if (destination.Slots.Any(slot =>
                slot.EntryId is { } occupant
                && occupant.Equals(path.ExpectedEntryId)
                && !string.Equals(slot.SlotKey, slotKey, StringComparison.Ordinal)))
        {
            return PathApplyState.Blocked;
        }

        return PathApplyState.ToApply;
    }

    private static PathApplyState ClassifyGroup(Stage destination, QualificationPathRead path)
    {
        if (DestinationSatisfaction.HoldsQualificationResolution(
                destination,
                path.Source.Id,
                path.Path))
        {
            return PathApplyState.Blocked;
        }

        var groupId = path.Path.Destination.GroupId;
        if (groupId is null || destination.FindGroup(groupId.Value) is not { } group)
        {
            return PathApplyState.Blocked;
        }

        var owningGroup = destination.Groups.FirstOrDefault(candidate =>
            candidate.EntryIds.Contains(path.ExpectedEntryId));
        if (owningGroup is not null && !owningGroup.Id.Equals(group.Id))
        {
            return PathApplyState.Blocked;
        }

        if (!group.EntryIds.Contains(path.ExpectedEntryId) && group.EntryIds.Count >= group.Capacity)
        {
            return PathApplyState.Blocked;
        }

        return PathApplyState.ToApply;
    }

    private enum PathApplyState
    {
        ToApply,
        AlreadyDone,
        Blocked
    }
}
