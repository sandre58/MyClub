// -----------------------------------------------------------------------
// <copyright file="DrawAppliedState.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application-derived draw “Applied” state (Publish ≠ Apply).
/// </summary>
/// <remarks>
/// Domain has no Applied status. Applied means a <see cref="DrawStatus.Published"/> draw's
/// resolution occupancy already matches the stage — Publish ≠ Apply.
/// Draft/Cancelled draws never report Applied even if stage occupancy still matches a prior Apply
/// (Cancel does not unwind materialization).
/// </remarks>
public static class DrawAppliedState
{
    /// <summary>
    /// Returns whether a published resolved draw appears already applied on the stage.
    /// </summary>
    /// <param name="draw">Draw entity.</param>
    /// <param name="stage">Owning stage.</param>
    /// <returns><see langword="true" /> when the draw is Published and placements match.</returns>
    public static bool IsApplied(Draw draw, Stage stage)
    {
        ArgumentNullException.ThrowIfNull(draw);
        ArgumentNullException.ThrowIfNull(stage);

        return draw is { Status: DrawStatus.Published, Resolution.State: DrawResolutionState.Resolved } &&
               draw.Kind switch
               {
                   DrawResolutionKind.Slot => IsSlotApplied(draw, stage),
                   DrawResolutionKind.Group => IsGroupApplied(draw, stage),
                   _ => false
               };
    }

    private static bool IsGroupApplied(Draw draw, Stage stage)
    {
        var required = AppliedGroupDrawScope.PlacementsThatKeepApplied(draw);
        return required.Count != 0 && required.All(placement =>
        {
            var group = stage.FindGroup(placement.GroupId);
            return group?.EntryIds.Contains(placement.EntryId) == true;
        });
    }

    private static bool IsSlotApplied(Draw draw, Stage stage)
    {
        var placements = draw.Resolution.SlotResults;
        if (placements.Count == 0)
        {
            return false;
        }

        var byKey = stage.Slots.ToDictionary(slot => slot.SlotKey, StringComparer.Ordinal);
        var effectivePool = EffectiveEntryPool(stage);
        foreach (var placement in placements)
        {
            if (!byKey.TryGetValue(placement.SlotKey, out var slot))
            {
                return false;
            }

            if (slot.EntryId is { } occupant && occupant.Equals(placement.EntryId))
            {
                continue;
            }

            // A deleted team leaves its drawn slot empty. The applied draw stays valid
            // when that team is gone from the phase pool and occupies no other slot.
            if (slot.EntryId is null
                && !effectivePool.Contains(placement.EntryId)
                && stage.Slots.All(candidate =>
                    candidate.EntryId is not { } held || !held.Equals(placement.EntryId)))
            {
                continue;
            }

            return false;
        }

        return true;
    }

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
