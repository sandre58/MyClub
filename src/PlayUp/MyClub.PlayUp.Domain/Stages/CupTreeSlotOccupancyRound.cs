// -----------------------------------------------------------------------
// <copyright file="CupTreeSlotOccupancyRound.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Maps cup-tree slot keys to the competitive round used for per-round entry occupancy uniqueness.
/// </summary>
public static class CupTreeSlotOccupancyRound
{
    /// <summary>
    /// Sentinel group for stages without a cup tree (stage-wide entry uniqueness).
    /// </summary>
    public const int NonCupTreeGroup = -1;

    /// <summary>
    /// Resolves the occupancy group for <paramref name="slotKey"/> on a cup tree, or <see cref="NonCupTreeGroup"/> when unknown.
    /// </summary>
    public static int ResolveGroup(string slotKey)
    {
        ArgumentNullException.ThrowIfNull(slotKey);

        if (slotKey.StartsWith("PF-", StringComparison.Ordinal))
        {
            return CupShape.ThirdPlaceRoundNumber;
        }

        if (slotKey.StartsWith('S', StringComparison.Ordinal)
            && !slotKey.Contains('-', StringComparison.Ordinal)
            && int.TryParse(slotKey.AsSpan(1), out _))
        {
            return 1;
        }

        if (!slotKey.StartsWith('T', StringComparison.Ordinal))
        {
            return NonCupTreeGroup;
        }

        var dash = slotKey.IndexOf('-', StringComparison.Ordinal);
        if (dash <= 1)
        {
            return NonCupTreeGroup;
        }

        return int.TryParse(slotKey.AsSpan(1, dash - 1), out var roundNumber)
            ? roundNumber
            : NonCupTreeGroup;
    }
}
