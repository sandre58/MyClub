// -----------------------------------------------------------------------
// <copyright file="SwissFormPathReapply.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Reapplying Swiss form paths must not leave the previous teams beside the new ones.
/// Departures are decided over the whole batch: a previous team leaves only when no applied path supplies it.
/// A departing team that still occupies a case is refused here; replacing that case is a separate action.
/// When the case already has a match, the materialized-opponent rule answers instead.
/// </summary>
internal static class SwissFormPathReapply
{
    /// <summary>
    /// Lists the teams that leave each Swiss destination, before anything is written.
    /// </summary>
    /// <param name="writes">
    /// Every team the apply writes, with the path fingerprint when that path records one.
    /// </param>
    /// <param name="matches">Matches used to protect produced pairings.</param>
    public static IReadOnlyList<(Stage Destination, EntryId EntryId)> PlanDepartures(
        IReadOnlyList<(Stage Destination, string? Fingerprint, EntryId EntryId)> writes,
        IReadOnlyList<Match> matches)
    {
        ArgumentNullException.ThrowIfNull(writes);
        ArgumentNullException.ThrowIfNull(matches);

        var planned = PlanDepartureCandidates(writes);
        var departures = new List<(Stage Destination, EntryId EntryId)>();
        foreach (var departure in planned)
        {
            var snapshots = MaterializedParticipantSnapshots.FromMatches(
                matches.Where(match => match.StageId.Equals(departure.Destination.Id)));
            EnsureUnplaced(departure.Destination, departure.EntryId, departure.NextEntryId, snapshots);
            departures.Add((departure.Destination, departure.EntryId));
        }

        return [.. departures.Distinct()];
    }

    /// <summary>
    /// Teams that would leave each Swiss destination, without checking whether they still occupy a case.
    /// A previous team stays when another write of the same batch still supplies it.
    /// </summary>
    public static IReadOnlyList<(Stage Destination, EntryId EntryId, EntryId NextEntryId)> PlanDepartureCandidates(
        IReadOnlyList<(Stage Destination, string? Fingerprint, EntryId EntryId)> writes)
    {
        ArgumentNullException.ThrowIfNull(writes);

        var departures = new List<(Stage Destination, EntryId EntryId, EntryId NextEntryId)>();
        foreach (var batch in writes.Where(write => write.Destination.IsSwiss).GroupBy(write => write.Destination))
        {
            var destination = batch.Key;
            var incoming = batch.Select(write => write.EntryId).ToHashSet();
            foreach (var (_, fingerprint, next) in batch)
            {
                var witness = destination.FormPathResolutions.FirstOrDefault(row => row.PathFingerprint == fingerprint);
                if (witness is null || incoming.Contains(witness.EntryId))
                {
                    continue;
                }

                departures.Add((destination, witness.EntryId, next));
            }
        }

        return [.. departures.Distinct()];
    }

    /// <summary>
    /// Whether <paramref name="previous"/> still occupies a case of <paramref name="destination"/>.
    /// </summary>
    public static bool OccupiesSlot(Stage destination, EntryId previous)
    {
        ArgumentNullException.ThrowIfNull(destination);
        return destination.Slots.Any(candidate =>
            candidate.EntryId is { } occupant && occupant.Equals(previous));
    }

    private static void EnsureUnplaced(
        Stage destination,
        EntryId previous,
        EntryId next,
        IReadOnlyList<MatchParticipantSnapshot> snapshots)
    {
        var slot = destination.Slots.FirstOrDefault(candidate =>
            candidate.EntryId is { } occupant && occupant.Equals(previous));
        if (slot is null)
        {
            return;
        }

        var proposed = MaterializedOpponentCoherenceValidator.CopySlotOccupants(destination);
        proposed[slot.SlotKey] = next;
        MaterializedOpponentCoherenceValidator.EnsureCupPairsCoherent(destination, proposed, snapshots);
        throw new ApplicationFailureException(
            $"Form path reapplication refused: '{previous}' still occupies case '{slot.SlotKey}'.",
            ApplicationErrorCodes.SwissFormPathOccupiesSlot);
    }
}
