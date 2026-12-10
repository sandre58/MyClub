// -----------------------------------------------------------------------
// <copyright file="TwoLegAggregatePlayTotals.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Aggregate and away-goal totals from finished confrontation legs (read/display path).
/// </summary>
public static class TwoLegAggregatePlayTotals
{
    /// <summary>
    /// Sums play scores for the referential entry pair, counting only finished legs with a score.
    /// </summary>
    public static TwoLegAggregatePlayTotalsResult Compute(
        EntryId entryA,
        EntryId entryB,
        IReadOnlyList<FixtureLegSnapshot> legs)
    {
        ArgumentNullException.ThrowIfNull(legs);

        var totalA = 0;
        var totalB = 0;
        var awayA = 0;
        var awayB = 0;
        var countedLegs = 0;

        foreach (var leg in legs)
        {
            if (leg.Status != MatchStatus.Finished || leg.Score is not { } score)
            {
                continue;
            }

            if (leg.HomeEntryId is not { } home || leg.AwayEntryId is not { } away)
            {
                continue;
            }

            AddGoals(home, score.HomeGoals, isAway: false, entryA, entryB, ref totalA, ref totalB, ref awayA, ref awayB);
            AddGoals(away, score.AwayGoals, isAway: true, entryA, entryB, ref totalA, ref totalB, ref awayA, ref awayB);
            countedLegs++;
        }

        return new TwoLegAggregatePlayTotalsResult(totalA, totalB, awayA, awayB, countedLegs);
    }

    private static void AddGoals(
        EntryId scorer,
        int goals,
        bool isAway,
        EntryId entryA,
        EntryId entryB,
        ref int totalA,
        ref int totalB,
        ref int awayA,
        ref int awayB)
    {
        if (scorer.Equals(entryA))
        {
            totalA += goals;
            if (isAway)
            {
                awayA += goals;
            }
        }
        else if (scorer.Equals(entryB))
        {
            totalB += goals;
            if (isAway)
            {
                awayB += goals;
            }
        }
    }
}

/// <summary>
/// Aggregate and away-goal totals for a partial or complete two-leg confrontation.
/// </summary>
/// <param name="TotalA">Goals credited to entry A.</param>
/// <param name="TotalB">Goals credited to entry B.</param>
/// <param name="AwayA">Away goals credited to entry A.</param>
/// <param name="AwayB">Away goals credited to entry B.</param>
/// <param name="FinishedLegsCounted">How many legs contributed to the totals.</param>
public readonly record struct TwoLegAggregatePlayTotalsResult(
    int TotalA,
    int TotalB,
    int AwayA,
    int AwayB,
    int FinishedLegsCounted);
