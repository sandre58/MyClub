// -----------------------------------------------------------------------
// <copyright file="StructureAppliedDrawPoolChangeGate.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Refuses affectation pool <see cref="EntryId"/> set changes when a non-cancelled draw is Applied on the stage.
/// </summary>
internal static class StructureAppliedDrawPoolChangeGate
{
    internal static void EnsurePoolChangeAllowed(Stage stage, StageDraws draws, IReadOnlyList<EntryId> proposedEntryIds)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(proposedEntryIds);

        var current = stage.ManualEntries.Select(entry => entry.EntryId).ToHashSet();
        var proposed = proposedEntryIds.ToHashSet();
        if (current.SetEquals(proposed))
        {
            return;
        }

        if (!draws.Draws.Any(draw => draw.Status != DrawStatus.Cancelled && DrawAppliedState.IsApplied(draw, stage)))
        {
            return;
        }

        if (AllowsFreedSlotPoolChange(stage, draws, current, proposed))
        {
            return;
        }

        throw new ApplicationFailureException(
            "Manual entry pool cannot change while an applied draw is on this stage.",
            ApplicationErrorCodes.AppliedDrawPoolChangeBlocked);
    }

    /// <summary>
    /// While a drawn slot is freed, the phase may add teams and remove an unplaced team
    /// that the applied slot draw does not cite.
    /// </summary>
    internal static bool AllowsFreedSlotPoolChange(
        Stage stage,
        StageDraws draws,
        IReadOnlySet<EntryId>? current = null,
        IReadOnlySet<EntryId>? proposed = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(draws);

        if (!FreedDrawnSlot.TryGetAppliedSlotDraw(stage, draws, out var applied)
            || !FreedDrawnSlot.HasFreedSlot(stage, draws))
        {
            return false;
        }

        if (current is null || proposed is null)
        {
            return true;
        }

        var cited = applied.Resolution.SlotResults.Select(placement => placement.EntryId).ToHashSet();
        foreach (var removed in current.Except(proposed))
        {
            if (cited.Contains(removed) || OccupiesSlot(stage, removed))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Manual entries the write path accepts removing while a drawn slot is freed.
    /// </summary>
    internal static IReadOnlyList<EntryId> RemovableManualEntryIds(Stage stage, StageDraws draws)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(draws);

        if (!AllowsFreedSlotPoolChange(stage, draws)
            || !FreedDrawnSlot.TryGetAppliedSlotDraw(stage, draws, out var applied))
        {
            return [];
        }

        var cited = applied.Resolution.SlotResults.Select(placement => placement.EntryId).ToHashSet();
        return
        [
            .. stage.ManualEntries
                .Select(entry => entry.EntryId)
                .Where(entryId => !cited.Contains(entryId) && !OccupiesSlot(stage, entryId))
        ];
    }

    private static bool OccupiesSlot(Stage stage, EntryId entryId) =>
        stage.Slots.Any(slot => slot.EntryId is { } occupant && occupant.Equals(entryId));
}
