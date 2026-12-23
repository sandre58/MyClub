// -----------------------------------------------------------------------
// <copyright file="CupTreeSlotOccupancyRoundResolver.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Maps cup-tree slot keys to the competitive round used for per-round entry occupancy uniqueness.
/// </summary>
public static class CupTreeSlotOccupancyRoundResolver
{
    /// <summary>
    /// Sentinel group for stages without a cup tree (stage-wide entry uniqueness).
    /// </summary>
    public const int NonCupTreeGroup = -1;

    /// <summary>
    /// Resolves the occupancy group for <paramref name="slotKey" /> on a cup tree, or <see cref="NonCupTreeGroup"/> when
    /// unknown.
    /// </summary>
    public static int ResolveGroup(SlotKey slotKey)
    {
        if (slotKey.Value.StartsWith("PF-", StringComparison.Ordinal))
        {
            return CupShape.ThirdPlaceRoundNumber;
        }

        if (slotKey.Value.StartsWith('S', StringComparison.Ordinal)
            && !slotKey.Value.Contains('-', StringComparison.Ordinal)
            && int.TryParse(slotKey.Value.AsSpan(1), out _))
        {
            return 1;
        }

        if (!slotKey.Value.StartsWith('T', StringComparison.Ordinal))
        {
            return NonCupTreeGroup;
        }

        var dash = slotKey.Value.IndexOf('-', StringComparison.Ordinal);
        return dash <= 1
            ? NonCupTreeGroup
            : int.TryParse(slotKey.Value.AsSpan(1, dash - 1), out var roundNumber)
                ? roundNumber
                : NonCupTreeGroup;
    }
}
