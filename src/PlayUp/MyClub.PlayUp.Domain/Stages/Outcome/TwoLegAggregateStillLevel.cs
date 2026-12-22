// -----------------------------------------------------------------------
// <copyright file="TwoLegAggregateStillLevel.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Result of evaluating two-legged play scores (aggregate and optional away goals).
/// </summary>
public enum TwoLegAggregatePlayDecision
{
    /// <summary>Entry A leads on aggregate or away goals.</summary>
    EntryAWins,

    /// <summary>Entry B leads on aggregate or away goals.</summary>
    EntryBWins,

    /// <summary>Aggregate and away goals (when active) leave the confrontation level.</summary>
    StillLevel
}

/// <summary>
/// Pure helper: aggregate and away-goals evaluation shared by outcome resolution and match entry eligibility.
/// </summary>
public static class TwoLegAggregateStillLevel
{
    /// <summary>
    /// Returns whether aggregate totals are tied and away goals (when active) do not break the tie.
    /// </summary>
    public static bool AfterPlayScores(
        TieFormat tieFormat,
        EntryId entryA,
        EntryId entryB,
        IReadOnlyList<FixtureLegSnapshot> legs) =>
        Evaluate(tieFormat, entryA, entryB, legs) == TwoLegAggregatePlayDecision.StillLevel;

    /// <summary>
    /// Returns whether play scores on both legs leave the confrontation level on aggregate and away goals.
    /// </summary>
    internal static bool AfterTwoLegPlayScores(
        TieFormat tieFormat,
        EntryId entryA,
        EntryId entryB,
        EntryId firstLegHomeEntryId,
        EntryId firstLegAwayEntryId,
        Score firstLegScore,
        EntryId returnLegHomeEntryId,
        EntryId returnLegAwayEntryId,
        Score returnLegScore) =>
        EvaluateTwoLegPlayScores(
            tieFormat,
            entryA,
            entryB,
            firstLegHomeEntryId,
            firstLegAwayEntryId,
            firstLegScore,
            returnLegHomeEntryId,
            returnLegAwayEntryId,
            returnLegScore) == TwoLegAggregatePlayDecision.StillLevel;

    /// <summary>
    /// Evaluates play scores across both legs.
    /// </summary>
    public static TwoLegAggregatePlayDecision Evaluate(
        TieFormat tieFormat,
        EntryId entryA,
        EntryId entryB,
        IReadOnlyList<FixtureLegSnapshot> legs)
    {
        ArgumentNullException.ThrowIfNull(tieFormat);
        ArgumentNullException.ThrowIfNull(legs);

        var totalA = 0;
        var totalB = 0;
        var awayA = 0;
        var awayB = 0;

        foreach (var leg in legs)
        {
            var score = leg.Score!.Value;
            AddGoals(
                leg.HomeEntryId!.Value,
                score.HomeGoals,
                false,
                entryA,
                entryB,
                ref totalA,
                ref totalB,
                ref awayA,
                ref awayB);
            AddGoals(
                leg.AwayEntryId!.Value,
                score.AwayGoals,
                true,
                entryA,
                entryB,
                ref totalA,
                ref totalB,
                ref awayA,
                ref awayB);
        }

        return DecideFromTotals(tieFormat, totalA, totalB, awayA, awayB);
    }

    private static TwoLegAggregatePlayDecision EvaluateTwoLegPlayScores(
        TieFormat tieFormat,
        EntryId entryA,
        EntryId entryB,
        EntryId firstLegHomeEntryId,
        EntryId firstLegAwayEntryId,
        Score firstLegScore,
        EntryId returnLegHomeEntryId,
        EntryId returnLegAwayEntryId,
        Score returnLegScore)
    {
        ArgumentNullException.ThrowIfNull(tieFormat);

        var totalA = 0;
        var totalB = 0;
        var awayA = 0;
        var awayB = 0;

        AddGoals(
            firstLegHomeEntryId,
            firstLegScore.HomeGoals,
            false,
            entryA,
            entryB,
            ref totalA,
            ref totalB,
            ref awayA,
            ref awayB);
        AddGoals(
            firstLegAwayEntryId,
            firstLegScore.AwayGoals,
            true,
            entryA,
            entryB,
            ref totalA,
            ref totalB,
            ref awayA,
            ref awayB);
        AddGoals(
            returnLegHomeEntryId,
            returnLegScore.HomeGoals,
            false,
            entryA,
            entryB,
            ref totalA,
            ref totalB,
            ref awayA,
            ref awayB);
        AddGoals(
            returnLegAwayEntryId,
            returnLegScore.AwayGoals,
            true,
            entryA,
            entryB,
            ref totalA,
            ref totalB,
            ref awayA,
            ref awayB);

        return DecideFromTotals(tieFormat, totalA, totalB, awayA, awayB);
    }

    private static TwoLegAggregatePlayDecision DecideFromTotals(
        TieFormat tieFormat,
        int totalA,
        int totalB,
        int awayA,
        int awayB)
    {
        if (totalA > totalB)
        {
            return TwoLegAggregatePlayDecision.EntryAWins;
        }

        return totalB > totalA
            ? TwoLegAggregatePlayDecision.EntryBWins
            : tieFormat.AwayGoalsRule is not null && awayA != awayB
                ? awayA > awayB
                    ? TwoLegAggregatePlayDecision.EntryAWins
                    : TwoLegAggregatePlayDecision.EntryBWins
                : TwoLegAggregatePlayDecision.StillLevel;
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
