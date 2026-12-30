// -----------------------------------------------------------------------
// <copyright file="FreedDrawnSlot.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// A drawn slot whose drawn team has left the phase, while the applied slot draw still holds.
/// </summary>
public static class FreedDrawnSlot
{
    /// <summary>
    /// Returns whether <paramref name="slotKey"/> is a freed drawn slot on <paramref name="stage"/>.
    /// </summary>
    /// <param name="stage">Owning stage.</param>
    /// <param name="draws">Draws of the stage.</param>
    /// <param name="slotKey">Slot to inspect.</param>
    /// <returns><see langword="true"/> when the applied slot draw cites the slot and the slot is freed.</returns>
    public static bool IsFreed(Stage stage, StageDraws draws, string slotKey)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(draws);
        ArgumentException.ThrowIfNullOrWhiteSpace(slotKey);

        return TryGetAppliedSlotDraw(stage, draws, out var draw)
               && TryGetCitedPlacement(stage, draw, slotKey, out var placement)
               && IsFreedCitedSlot(stage, placement)
               && GuardsHold(draw, stage);
    }

    /// <summary>
    /// Returns whether the stage has at least one freed drawn slot under an applied slot draw.
    /// </summary>
    /// <param name="stage">Owning stage.</param>
    /// <param name="draws">Draws of the stage.</param>
    /// <returns><see langword="true"/> when at least one cited slot is freed.</returns>
    public static bool HasFreedSlot(Stage stage, StageDraws draws)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(draws);

        if (!TryGetAppliedSlotDraw(stage, draws, out var draw) || !GuardsHold(draw, stage))
        {
            return false;
        }

        return draw.Resolution.SlotResults.Any(placement => IsFreedCitedSlot(stage, placement));
    }

    /// <summary>
    /// Returns whether a cited slot keeps the applied occupancy because a replacement
    /// was placed by direct assignment.
    /// </summary>
    /// <param name="stage">Owning stage.</param>
    /// <param name="placement">Cited resolution line.</param>
    /// <returns><see langword="true"/> when the slot holds a direct-assignment replacement.</returns>
    internal static bool IsReplacementOccupancy(Stage stage, SlotDrawPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(placement);

        return DrawnTeamHasLeft(stage, placement.EntryId)
               && OccupiesNoSlot(stage, placement.EntryId)
               && HasDirectOccupant(stage, placement.SlotKey);
    }

    /// <summary>
    /// Guard-rails that keep a published never-applied draw from looking applied after deletions.
    /// </summary>
    /// <param name="draw">Published slot draw.</param>
    /// <param name="stage">Owning stage.</param>
    /// <returns><see langword="true"/> when at least one cited slot still holds its drawn team
    /// and every other cited slot is either aligned or freed.</returns>
    internal static bool GuardsHold(Draw draw, Stage stage)
    {
        ArgumentNullException.ThrowIfNull(draw);
        ArgumentNullException.ThrowIfNull(stage);

        var placements = draw.Resolution.SlotResults;
        if (placements.Count == 0)
        {
            return false;
        }

        var alignedCount = 0;
        foreach (var placement in placements)
        {
            if (HoldsDrawnTeam(stage, placement))
            {
                alignedCount++;
                continue;
            }

            if (!IsFreedCitedSlot(stage, placement))
            {
                return false;
            }
        }

        return alignedCount > 0;
    }

    /// <summary>
    /// Effective phase pool used by applied-draw occupancy.
    /// </summary>
    /// <param name="stage">Owning stage.</param>
    /// <returns>Manual entries intersected with composition, or composition when affectation is empty.</returns>
    internal static HashSet<EntryId> EffectiveEntryPool(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        var affectation = stage.ManualEntries.Select(entry => entry.EntryId).ToHashSet();
        var composition = stage.CompositionEntries.Select(entry => entry.EntryId).ToHashSet();
        if (affectation.Count == 0)
        {
            return composition;
        }

        affectation.IntersectWith(composition);
        return affectation;
    }

    /// <summary>
    /// Applied non-cancelled slot draw on the stage, if any.
    /// </summary>
    /// <param name="stage">Owning stage.</param>
    /// <param name="draws">Draws of the stage.</param>
    /// <param name="draw">The applied slot draw when found.</param>
    /// <returns><see langword="true"/> when an applied slot draw exists.</returns>
    internal static bool TryGetAppliedSlotDraw(Stage stage, StageDraws draws, out Draw draw)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(draws);

        foreach (var candidate in draws.Draws)
        {
            if (candidate.Status == DrawStatus.Cancelled
                || candidate.Kind != DrawResolutionKind.Slot
                || !DrawAppliedState.IsApplied(candidate, stage))
            {
                continue;
            }

            draw = candidate;
            return true;
        }

        draw = null!;
        return false;
    }

    private static bool IsFreedCitedSlot(Stage stage, SlotDrawPlacement placement)
    {
        if (!DrawnTeamHasLeft(stage, placement.EntryId) || !OccupiesNoSlot(stage, placement.EntryId))
        {
            return false;
        }

        var slot = stage.FindSlot(placement.SlotKey);
        if (slot is null)
        {
            return false;
        }

        return slot.EntryId is null || HasDirectOccupant(stage, slot.SlotKey);
    }

    private static bool TryGetCitedPlacement(
        Stage stage,
        Draw draw,
        string slotKey,
        out SlotDrawPlacement placement)
    {
        var slot = stage.FindSlot(slotKey);
        if (slot is null)
        {
            placement = null!;
            return false;
        }

        foreach (var candidate in draw.Resolution.SlotResults)
        {
            if (stage.FindSlot(candidate.SlotKey) is { SlotKey: var resolved }
                && string.Equals(resolved, slot.SlotKey, StringComparison.Ordinal))
            {
                placement = candidate;
                return true;
            }
        }

        placement = null!;
        return false;
    }

    private static bool HoldsDrawnTeam(Stage stage, SlotDrawPlacement placement) =>
        stage.FindSlot(placement.SlotKey) is { EntryId: { } occupant }
        && occupant.Equals(placement.EntryId);

    private static bool DrawnTeamHasLeft(Stage stage, EntryId drawnEntryId) =>
        !EffectiveEntryPool(stage).Contains(drawnEntryId);

    private static bool OccupiesNoSlot(Stage stage, EntryId entryId) =>
        stage.Slots.All(slot => slot.EntryId is not { } occupant || !occupant.Equals(entryId));

    private static bool HasDirectOccupant(Stage stage, SlotKey slotKey) =>
        HasDirectOccupant(stage, slotKey.Value);

    private static bool HasDirectOccupant(Stage stage, string slotKey)
    {
        var slot = stage.FindSlot(slotKey);
        if (slot?.EntryId is not { } occupant)
        {
            return false;
        }

        return stage.DirectAssignments.Any(assignment =>
            string.Equals(assignment.SlotKey, slot.SlotKey, StringComparison.Ordinal)
            && assignment.EntryId.Equals(occupant));
    }
}
