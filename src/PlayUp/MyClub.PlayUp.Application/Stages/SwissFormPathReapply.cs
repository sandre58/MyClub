// -----------------------------------------------------------------------
// <copyright file="SwissFormPathReapply.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Reapplying a Swiss form path must not leave the previous team beside the new one.
/// A team that still occupies a case is refused here; replacing that case is a separate action.
/// When the case already has a match, the materialized-opponent rule answers instead.
/// </summary>
internal static class SwissFormPathReapply
{
    public static void Ensure(
        Stage destination,
        string fingerprint,
        EntryId next,
        IReadOnlyList<MatchParticipantSnapshot> snapshots)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(snapshots);
        if (!destination.IsSwiss)
        {
            return;
        }

        var witness = destination.FormPathResolutions.FirstOrDefault(row => row.PathFingerprint == fingerprint);
        if (witness is null || witness.EntryId.Equals(next))
        {
            return;
        }

        var slot = destination.Slots.FirstOrDefault(candidate =>
            candidate.EntryId is { } occupant && occupant.Equals(witness.EntryId));
        if (slot is null)
        {
            return;
        }

        var proposed = MaterializedOpponentCoherence.CopySlotOccupants(destination);
        proposed[slot.SlotKey] = next;
        MaterializedOpponentCoherence.EnsureCupPairsCoherent(destination, proposed, snapshots);
        throw new ApplicationFailureException(
            $"Form path reapplication refused: '{witness.EntryId}' still occupies case '{slot.SlotKey}'.",
            ApplicationErrorCodes.SwissFormPathOccupiesSlot);
    }

    public static EntryId? PreviousUnplacedWitness(Stage destination, string fingerprint, EntryId next)
    {
        if (!destination.IsSwiss)
        {
            return null;
        }

        var witness = destination.FormPathResolutions.FirstOrDefault(row => row.PathFingerprint == fingerprint);
        if (witness is null || witness.EntryId.Equals(next))
        {
            return null;
        }

        var occupies = destination.Slots.Any(slot =>
            slot.EntryId is { } occupant && occupant.Equals(witness.EntryId));
        return occupies ? null : witness.EntryId;
    }
}
