// -----------------------------------------------------------------------
// <copyright file="DrawConsumptionConformance.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Whether a draw resolution is obsolete for consumption (stored inputs and the effective entry pool).
/// </summary>
/// <remarks>
/// Distinct from <see cref="DrawAppliedState"/> (occupancy) and from refusing pool changes while a draw is Applied.
/// Rules comparison is out of scope for this predicate.
/// </remarks>
public static class DrawConsumptionConformance
{
    /// <summary>
    /// Returns whether <paramref name="draw" /> is obsolete for Apply/Materialize consumption.
    /// </summary>
    public static bool IsObsoleteForConsumption(Draw draw, Stage stage)
    {
        ArgumentNullException.ThrowIfNull(draw);
        ArgumentNullException.ThrowIfNull(stage);

        return draw.Status is not (DrawStatus.Cancelled or DrawStatus.Draft) &&
               draw.Resolution.State is not DrawResolutionState.NoSolution &&
               draw is { Status: DrawStatus.Published, Resolution.State: DrawResolutionState.Resolved } &&
               !DrawAppliedState.IsApplied(draw, stage) && ResolutionEntriesDiverge(draw, stage);
    }

    /// <summary>
    /// Pool and fixed-placement divergence, ignoring draw status.
    /// Publish-and-apply evaluates this on a Draft draw because Apply runs only after Publish.
    /// </summary>
    internal static bool ResolutionEntriesDiverge(Draw draw, Stage stage)
    {
        ArgumentNullException.ThrowIfNull(draw);
        ArgumentNullException.ThrowIfNull(stage);

        if (draw.Inputs is null)
        {
            return true;
        }

        if (draw.Inputs.FixedGroups.Any(placement => stage.FindGroup(placement.GroupId) is null))
        {
            return true;
        }

        if (draw is { Kind: DrawResolutionKind.Group, Resolution.State: DrawResolutionState.Resolved }
            && GroupResolutionDiverges(stage, draw.Inputs.FixedGroups, draw.Resolution.GroupResults))
        {
            return true;
        }

        if (draw.Inputs.FixedSlots.Any(placement => stage.FindSlot(placement.SlotKey) is null))
        {
            return true;
        }

        if (draw is { Kind: DrawResolutionKind.Slot, Resolution.State: DrawResolutionState.Resolved }
            && SlotResolutionDiverges(stage, draw.Resolution.SlotResults))
        {
            return true;
        }

        var effectivePool = EffectiveEntryPool(stage);

        var resolutionEntries = draw.Kind switch
        {
            DrawResolutionKind.Group => draw.Resolution.GroupResults.Select(p => p.EntryId),
            DrawResolutionKind.Slot => draw.Resolution.SlotResults.Select(p => p.EntryId),
            _ => []
        };

        foreach (var entry in resolutionEntries)
        {
            if (!draw.Inputs.Entries.Contains(entry))
            {
                return true;
            }

            if (!effectivePool.Contains(entry))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A fixed team that is no longer in its group, or a drawn team already sitting in another group,
    /// makes the resolution obsolete. An unassigned drawn team is not a divergence.
    /// </summary>
    internal static bool GroupResolutionDiverges(
        Stage stage,
        IReadOnlyList<GroupDrawPlacement> fixedGroups,
        IReadOnlyList<GroupDrawPlacement> resolution)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(fixedGroups);
        ArgumentNullException.ThrowIfNull(resolution);

        var fixedGroupByEntry = new Dictionary<EntryId, GroupId>(fixedGroups.Count);
        foreach (var placement in fixedGroups)
        {
            fixedGroupByEntry[placement.EntryId] = placement.GroupId;
        }

        foreach (var placement in resolution)
        {
            var current = stage.Groups.FirstOrDefault(group => group.EntryIds.Contains(placement.EntryId));
            if (fixedGroupByEntry.TryGetValue(placement.EntryId, out var fixedGroupId))
            {
                if (current?.Id.Equals(fixedGroupId) != true)
                {
                    return true;
                }

                continue;
            }

            if (current?.Id.Equals(placement.GroupId) == false)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A drawn slot held by another team, or a drawn team already sitting in another placeable slot,
    /// makes the resolution obsolete. A slot already holding its drawn team is not a divergence.
    /// </summary>
    private static bool SlotResolutionDiverges(Stage stage, IReadOnlyList<SlotDrawPlacement> resolution) =>
        resolution.Any(placement => stage.FindSlot(placement.SlotKey) is { } slot
            && (slot.EntryId is { } occupant
                ? !occupant.Equals(placement.EntryId)
                : stage.IsEntryOccupiedOnAnotherPlaceableSlot(placement.EntryId, slot.SlotKey)));

    private static HashSet<EntryId> EffectiveEntryPool(Stage stage)
    {
        var affectation = stage.ManualEntries.Select(entry => entry.EntryId).ToHashSet();
        var composition = stage.CompositionEntries.Select(entry => entry.EntryId).ToHashSet();
        if (affectation.Count == 0)
        {
            return composition;
        }

        affectation.IntersectWith(composition);
        return affectation;
    }
}
