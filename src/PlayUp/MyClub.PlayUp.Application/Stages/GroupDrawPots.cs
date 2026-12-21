// -----------------------------------------------------------------------
// <copyright file="GroupDrawPots.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Shared pot calculation (A2). The Group launch gate and the Group rerun (lot C) must call this function as-is.
/// </summary>
public static class GroupDrawPots
{
    /// <summary>
    /// Sequential degressive pots for an ordered entry list.
    /// Pot count is <c>max(groupCapacities)</c>; pot <c>p</c> receives one entry per group whose capacity is at least <c>p</c>.
    /// Pot numbers start at 1.
    /// </summary>
    /// <param name="entries">Composition order. The same order <see cref="DrawInputsFactory"/> passes for a Group draw.</param>
    /// <param name="groupCapacities">Declared capacity of each group, in group order.</param>
    /// <returns>Entry to pot number.</returns>
    /// <exception cref="ApplicationFailureException">
    /// The entry count does not equal the sum of the degressive pot sizes
    /// (<see cref="ApplicationErrorCodes.DrawGenerationFailure"/>).
    /// </exception>
    public static IReadOnlyDictionary<EntryId, int> Compute(
        IReadOnlyList<EntryId> entries,
        IReadOnlyList<int> groupCapacities)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(groupCapacities);

        if (groupCapacities.Count == 0)
        {
            throw new ApplicationFailureException(
                "Group draw pots require at least one group capacity.",
                ApplicationErrorCodes.DrawGenerationFailure);
        }

        var potSizes = PotSizes(groupCapacities);
        var expected = potSizes.Sum();
        if (entries.Count != expected)
        {
            throw new ApplicationFailureException(
                $"Entry pool count ({entries.Count}) must equal the degressive pot total ({expected}).",
                ApplicationErrorCodes.DrawGenerationFailure);
        }

        var map = new Dictionary<EntryId, int>(entries.Count);
        var index = 0;
        for (var pot = 1; pot <= potSizes.Length; pot++)
        {
            for (var slot = 0; slot < potSizes[pot - 1]; slot++)
            {
                map[entries[index++]] = pot;
            }
        }

        return map;
    }

    /// <summary>
    /// Pots of the current composition. Returns null when draw pot rules are absent, the composition
    /// is empty, the stage has no groups, <c>NumberOfPots</c> is not <c>max(Capacity)</c>,
    /// or the composition count does not match the degressive pot total. Never throws.
    /// The result is the current composition, not a pot recorded on a past draw.
    /// </summary>
    /// <param name="stage">Phase whose composition, groups, and draw rules are read.</param>
    /// <returns>Entry to pot number, or null when pots cannot be computed.</returns>
    public static IReadOnlyDictionary<EntryId, int>? TryRead(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        var numberOfPots = stage.Regulation.DrawRules?.PotRules?.NumberOfPots;
        if (numberOfPots is null || stage.CompositionEntries.Count == 0 || stage.Groups.Count == 0)
        {
            return null;
        }

        var capacities = CapacitiesOf(stage);
        if (numberOfPots.Value != capacities.Max()
            || stage.CompositionEntries.Count != capacities.Sum())
        {
            return null;
        }

        return Compute(
            [.. stage.CompositionEntries.Select(entry => entry.EntryId)],
            capacities);
    }

    /// <summary>
    /// Expected size of each pot for the given group capacities. Index 0 is pot 1.
    /// </summary>
    /// <param name="groupCapacities">Declared capacity of each group.</param>
    /// <returns>Pot sizes in pot order.</returns>
    public static int[] PotSizes(IReadOnlyList<int> groupCapacities)
    {
        ArgumentNullException.ThrowIfNull(groupCapacities);
        if (groupCapacities.Count == 0)
        {
            return [];
        }

        var numberOfPots = groupCapacities.Max();
        var sizes = new int[numberOfPots];
        for (var pot = 1; pot <= numberOfPots; pot++)
        {
            sizes[pot - 1] = groupCapacities.Count(capacity => capacity >= pot);
        }

        return sizes;
    }

    /// <summary>
    /// Declared capacities of the stage groups, in group order.
    /// </summary>
    /// <param name="stage">Phase whose groups are read.</param>
    /// <returns>Per-group capacities.</returns>
    public static int[] CapacitiesOf(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        return [.. stage.Groups.Select(group => group.Capacity)];
    }
}
