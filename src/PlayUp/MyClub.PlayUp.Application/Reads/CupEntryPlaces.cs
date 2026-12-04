// -----------------------------------------------------------------------
// <copyright file="CupEntryPlaces.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Cup Places N (entry-round team cardinality). Uses persisted <see cref="CupShape"/> when present;
/// otherwise the legacy 2^k heuristic for cups without shape.
/// </summary>
public static class CupEntryPlaces
{
    /// <summary>
    /// Resolves entry places for a cup stage (teams to constitute round 1), or null when indeterminable.
    /// </summary>
    public static int? Resolve(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        if (stage.CupShape is { } shape)
        {
            return shape.EntrySlotCount;
        }

        return ResolveLegacyHeuristic(stage);
    }

    private static int? ResolveLegacyHeuristic(Stage stage)
    {
        var slotCount = stage.Slots.Count;
        if (slotCount == 0)
        {
            return null;
        }

        var roundCount = stage.Rounds.Count;
        if (roundCount <= 1)
        {
            return slotCount;
        }

        var fullTreeSlots = (1 << (roundCount + 1)) - 2;
        if (slotCount == fullTreeSlots)
        {
            return 1 << roundCount;
        }

        var firstRoundSlots = 1 << roundCount;
        if (slotCount == firstRoundSlots)
        {
            return firstRoundSlots;
        }

        if (slotCount < 2 || (slotCount + 2) % 2 != 0)
        {
            return null;
        }

        var entryPlaces = (slotCount + 2) / 2;
        return IsPowerOfTwo(entryPlaces) && entryPlaces >= 2 ? entryPlaces : null;
    }

    private static bool IsPowerOfTwo(int value) => value > 0 && (value & (value - 1)) == 0;
}
