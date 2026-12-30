// -----------------------------------------------------------------------
// <copyright file="TwoLegAggregatePlayTotalsParityTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

/// <summary>
/// Parity between display totals and <see cref="TwoLegAggregateEvaluator"/> when every leg is finished.
/// </summary>
public sealed class TwoLegAggregatePlayTotalsParityTests
{
    private readonly EntryId _entryA = EntryId.New();
    private readonly EntryId _entryB = EntryId.New();

    private static TieFormat TwoLeg(bool awayGoals = false) =>
        new(
            TieFormat.TwoLegs,
            true,
            awayGoals ? new AwayGoalsRule() : null);

    [Fact]
    public void Compute_matches_still_level_aggregate_and_away_goals_when_all_legs_finished()
    {
        var legs = Legs(
            Leg(1, _entryA, _entryB, new Score(1, 0)),
            Leg(2, _entryB, _entryA, new Score(2, 1)));

        var totals = TwoLegAggregatePlayTotals.Compute(_entryA, _entryB, legs);
        const int expectedAwayA = 1;
        const int expectedAwayB = 0;
        totals.TotalA.Should().Be(2);
        totals.TotalB.Should().Be(2);
        totals.AwayA.Should().Be(expectedAwayA);
        totals.AwayB.Should().Be(expectedAwayB);
        totals.FinishedLegsCounted.Should().Be(2);

        TwoLegAggregateEvaluator.Evaluate(TwoLeg(true), _entryA, _entryB, legs)
            .Should().Be(TwoLegAggregatePlayDecision.EntryAWins);
        totals.AwayA.Should().BeGreaterThan(totals.AwayB);
    }

    [Fact]
    public void Compute_counts_only_finished_legs_with_scores()
    {
        var legs = Legs(
            Leg(1, _entryA, _entryB, new Score(2, 0)),
            Leg(2, _entryB, _entryA, new Score(0, 0), MatchStatus.Live));

        var totals = TwoLegAggregatePlayTotals.Compute(_entryA, _entryB, legs);
        totals.TotalA.Should().Be(2);
        totals.TotalB.Should().Be(0);
        totals.AwayA.Should().Be(0);
        totals.AwayB.Should().Be(0);
        totals.FinishedLegsCounted.Should().Be(1);
    }

    [Fact]
    public void Compute_on_all_finished_legs_equals_manual_still_level_inputs()
    {
        var legs = Legs(
            Leg(1, _entryA, _entryB, new Score(3, 1)),
            Leg(2, _entryB, _entryA, new Score(2, 4)));

        var totals = TwoLegAggregatePlayTotals.Compute(_entryA, _entryB, legs);
        totals.TotalA.Should().Be(7);
        totals.TotalB.Should().Be(3);
        TwoLegAggregateEvaluator.AfterPlayScores(TwoLeg(), _entryA, _entryB, legs).Should().BeFalse();
    }

    [Fact]
    public void Compute_credits_away_goals_to_each_side_from_its_away_leg_only()
    {
        var legs = Legs(
            Leg(1, _entryA, _entryB, new Score(1, 2)),
            Leg(2, _entryB, _entryA, new Score(4, 3)));

        var totals = TwoLegAggregatePlayTotals.Compute(_entryA, _entryB, legs);

        totals.Should().Be(new TwoLegAggregatePlayTotalsResult(4, 6, 3, 2, 2));
    }

    private static FixtureLegSnapshot Leg(
        int index,
        EntryId home,
        EntryId away,
        Score score,
        MatchStatus status = MatchStatus.Finished) =>
        new(index, MatchId.New(), home, away, status, score, false);

    private static FixtureLegSnapshot[] Legs(params FixtureLegSnapshot[] legs) => legs;
}
