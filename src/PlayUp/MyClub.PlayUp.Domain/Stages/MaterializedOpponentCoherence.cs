// -----------------------------------------------------------------------
// <copyright file="MaterializedOpponentCoherence.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Domain rule: mutation of a determination source after materialization must stay coherent
/// with attached match opponents. Not a Confrontation aggregate.
/// </summary>
/// <remarks>
/// Cup: BracketPair slot occupants vs attached fixture matches (final simulated pair state).
/// Manual cup clear may unresolve match sides before freeing the slot; pairs must stay coherent.
/// Groups: draw removal refuses an entry that still appears on an attached match.
/// </remarks>
public static class MaterializedOpponentCoherence
{
    /// <summary>
    /// Copies current slot occupants (normalized keys).
    /// </summary>
    public static Dictionary<string, EntryId?> CopySlotOccupants(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        var map = new Dictionary<string, EntryId?>(stage.Slots.Count, StringComparer.Ordinal);
        foreach (var slot in stage.Slots)
        {
            map[slot.SlotKey] = slot.EntryId;
        }

        return map;
    }

    /// <summary>
    /// Ensures every BracketPair that already has attached matches stays coherent with
    /// <paramref name="slotOccupantsAfter"/> (final simulated state).
    /// </summary>
    public static void EnsureCupPairsCoherent(
        Stage stage,
        IReadOnlyDictionary<string, EntryId?> slotOccupantsAfter,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(slotOccupantsAfter);
        ArgumentNullException.ThrowIfNull(materializedParticipants);

        var pairs = stage.IsSwiss
            ? EntryRoundShape.For(stage).Pairs
            : stage.BracketPairs;
        if (pairs.Count == 0)
        {
            return;
        }

        var byMatchId = IndexSnapshots(materializedParticipants);
        var current = CopySlotOccupants(stage);

        foreach (var pair in pairs)
        {
            current.TryGetValue(pair.SlotAKey, out var beforeA);
            current.TryGetValue(pair.SlotBKey, out var beforeB);
            slotOccupantsAfter.TryGetValue(pair.SlotAKey, out var occA);
            slotOccupantsAfter.TryGetValue(pair.SlotBKey, out var occB);

            var pairImpacted = !Nullable.Equals(beforeA, occA) || !Nullable.Equals(beforeB, occB);
            if (!pairImpacted)
            {
                continue;
            }

            var fixture = stage.FindFixtureByBracketPairKey(pair.PairKey);
            if (fixture is null || fixture.Attachments.Count == 0)
            {
                continue;
            }

            foreach (var attachment in fixture.Attachments)
            {
                if (!byMatchId.TryGetValue(attachment.MatchId, out var snapshot))
                {
                    throw Materialized(
                        stage,
                        $"Materialized match '{attachment.MatchId}' on fixture '{fixture.Id}' was not provided in participant snapshots.");
                }

                // Leg 1: SlotA is home and SlotB is away. Leg 2 mirrors that orientation.
                var slotAIsHome = attachment.LegIndex != 2;
                var expectedHome = slotAIsHome ? occA : occB;
                var expectedAway = slotAIsHome ? occB : occA;
                if (snapshot.HomeEntryId is { } home && !Nullable.Equals(home, expectedHome))
                {
                    throw Materialized(
                        stage,
                        $"Bracket pair '{pair.PairKey}' is materialized; a known home participant cannot diverge from the slot occupant.");
                }

                if (snapshot.AwayEntryId is { } away && !Nullable.Equals(away, expectedAway))
                {
                    throw Materialized(
                        stage,
                        $"Bracket pair '{pair.PairKey}' is materialized; a known away participant cannot diverge from the slot occupant.");
                }
            }
        }

        EnsureSwissExemptCoherent(stage, current, slotOccupantsAfter);
    }

    private static void EnsureSwissExemptCoherent(
        Stage stage,
        Dictionary<string, EntryId?> current,
        IReadOnlyDictionary<string, EntryId?> slotOccupantsAfter)
    {
        if (!stage.IsSwiss || !stage.SwissByeHistory.Any(bye => bye.RoundIndex == 1))
        {
            return;
        }

        var orphan = EntryRoundShape.For(stage).OrphanSlotKey;
        if (orphan is null)
        {
            return;
        }

        current.TryGetValue(orphan, out var before);
        slotOccupantsAfter.TryGetValue(orphan, out var after);
        if (Nullable.Equals(before, after))
        {
            return;
        }

        throw Materialized(
            stage,
            $"Swiss exempt case '{orphan}' is materialized; its occupant cannot change while round 1 exists.");
    }

    private static DomainException Materialized(Stage stage, string message)
    {
        if (stage.IsSwiss && stage.Status is StageStatus.Running or StageStatus.Suspended)
        {
            return new DomainException(
                "Upstream correction is impossible: round 1 has been played (correction impossible : tour 1 joué).",
                StageErrorCodes.SwissRoundOnePlayed);
        }

        return Conflict(message);
    }

    /// <summary>
    /// Ensures an entry that appears on an attached match cannot leave its determination group.
    /// </summary>
    public static void EnsureEntryNotBoundToAttachedMatch(
        Stage stage,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(materializedParticipants);

        if (stage.Groups.Count == 0)
        {
            return;
        }

        var attached = CollectAttachedMatchIds(stage);
        if (attached.Count == 0)
        {
            return;
        }

        foreach (var snapshot in materializedParticipants)
        {
            if (!attached.Contains(snapshot.MatchId))
            {
                continue;
            }

            if ((snapshot.HomeEntryId is { } home && home.Equals(entryId))
                || (snapshot.AwayEntryId is { } away && away.Equals(entryId)))
            {
                throw Conflict(
                    $"Entry '{entryId}' appears on materialized match '{snapshot.MatchId}' and cannot leave its group.");
            }
        }
    }

    private static Dictionary<MatchId, MatchParticipantSnapshot> IndexSnapshots(
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        var byMatchId = new Dictionary<MatchId, MatchParticipantSnapshot>(materializedParticipants.Count);
        foreach (var snapshot in materializedParticipants)
        {
            byMatchId[snapshot.MatchId] = snapshot;
        }

        return byMatchId;
    }

    private static HashSet<MatchId> CollectAttachedMatchIds(Stage stage)
    {
        var attached = new HashSet<MatchId>();
        foreach (var matchday in stage.Matchdays)
        {
            foreach (var fixture in matchday.Fixtures)
            {
                foreach (var attachment in fixture.Attachments)
                {
                    attached.Add(attachment.MatchId);
                }
            }
        }

        foreach (var round in stage.Rounds)
        {
            foreach (var fixture in round.Fixtures)
            {
                foreach (var attachment in fixture.Attachments)
                {
                    attached.Add(attachment.MatchId);
                }
            }
        }

        return attached;
    }

    private static DomainException Conflict(string message) =>
        new(message, StageErrorCodes.MaterializedOpponentConflict);
}
