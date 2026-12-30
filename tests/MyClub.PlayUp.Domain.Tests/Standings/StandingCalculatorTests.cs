// -----------------------------------------------------------------------
// <copyright file="StandingCalculatorTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Standings;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Standings;

public sealed class StandingCalculatorTests
{
    // Fixed ascending identities: ties left by the criteria are ordered by entry identifier.
    private readonly EntryId _a = new(new Guid("00000000-0000-0000-0000-000000000001"));
    private readonly EntryId _b = new(new Guid("00000000-0000-0000-0000-000000000002"));
    private readonly EntryId _c = new(new Guid("00000000-0000-0000-0000-000000000003"));
    private readonly EntryId _d = new(new Guid("00000000-0000-0000-0000-000000000004"));

    [Fact]
    public void Calculate_orders_by_points_then_goal_difference()
    {
        var rules = Rules(RankingCriterion.Points, RankingCriterion.GoalDifference, RankingCriterion.GoalsFor);
        var matches = new[]
        {
            new StandingMatch(_a, _b, 2, 0), new StandingMatch(_a, _c, 1, 0), new StandingMatch(_b, _c, 3, 1)
        };

        var standing = StandingCalculator.Calculate([_a, _b, _c], matches, rules);

        standing.Rows.Select(r => r.EntryId).Should().Equal(_a, _b, _c);
        standing.Rows[0].Points.Should().Be(6);
        standing.Rows[1].Points.Should().Be(3);
        standing.Rows[2].Points.Should().Be(0);
    }

    [Fact]
    public void Calculate_uses_head_to_head_when_points_tied()
    {
        // A and B both on 4 points; B has better global GD (+2 vs -3) but A wins the H2H mini-table.
        var rules = Rules(RankingCriterion.Points, RankingCriterion.HeadToHead);
        var matches = new[]
        {
            new StandingMatch(_a, _c, 1, 5), new StandingMatch(_b, _c, 3, 0), new StandingMatch(_a, _b, 1, 0),
            new StandingMatch(_b, _a, 0, 0)
        };

        var standing = StandingCalculator.Calculate([_a, _b, _c], matches, rules);

        standing.Find(_a)!.Points.Should().Be(4);
        standing.Find(_b)!.Points.Should().Be(4);
        standing.Find(_a)!.GoalDifference.Should().BeLessThan(standing.Find(_b)!.GoalDifference);
        standing.Rows.Select(r => r.EntryId).Should().Equal(_a, _b, _c);
    }

    [Fact]
    public void Calculate_all_filter_counts_both_sides_of_each_match()
    {
        var rules = Rules(RankingCriterion.Points, RankingCriterion.GoalDifference);
        var matches = new[] { new StandingMatch(_a, _b, 2, 1), new StandingMatch(_b, _a, 0, 0) };

        var standing = StandingCalculator.Calculate([_a, _b], matches, rules);

        standing.Find(_a)!.Played.Should().Be(2);
        standing.Find(_a)!.Points.Should().Be(4);
        standing.Find(_a)!.GoalsFor.Should().Be(2);
        standing.Find(_a)!.GoalsAgainst.Should().Be(1);
        standing.Find(_b)!.Played.Should().Be(2);
        standing.Find(_b)!.Points.Should().Be(1);
        standing.Find(_b)!.GoalsFor.Should().Be(1);
        standing.Find(_b)!.GoalsAgainst.Should().Be(2);
        standing.Rows.Select(r => r.EntryId).Should().Equal(_a, _b);
    }

    [Fact]
    public void Calculate_home_filter_only_counts_home_matches()
    {
        var rules = Rules(RankingCriterion.Points, RankingCriterion.GoalDifference);
        var matches = new[] { new StandingMatch(_a, _b, 2, 0), new StandingMatch(_b, _a, 3, 0) };

        var standing = StandingCalculator.Calculate([_a, _b], matches, rules, StandingVenueFilter.Home);

        standing.Find(_a)!.Played.Should().Be(1);
        standing.Find(_a)!.Points.Should().Be(3);
        standing.Find(_b)!.Played.Should().Be(1);
        standing.Find(_b)!.Points.Should().Be(3);
        standing.Find(_a)!.GoalsFor.Should().Be(2);
        standing.Find(_b)!.GoalsFor.Should().Be(3);
    }

    [Fact]
    public void Calculate_away_filter_only_counts_away_matches()
    {
        var rules = Rules(RankingCriterion.Points);
        var matches = new[] { new StandingMatch(_a, _b, 2, 1), new StandingMatch(_b, _a, 0, 0) };

        var standing = StandingCalculator.Calculate([_a, _b], matches, rules, StandingVenueFilter.Away);

        standing.Find(_a)!.Played.Should().Be(1);
        standing.Find(_a)!.Points.Should().Be(1);
        standing.Find(_b)!.Played.Should().Be(1);
        standing.Find(_b)!.Points.Should().Be(0);
    }

    [Fact]
    public void Calculate_home_filter_head_to_head_uses_only_home_legs()
    {
        // A and B both 4 home points. Mutual home legs: A beats B 3-1, B beats A 1-0.
        // Home-filtered H2H: both 3 pts, A better H2H GD (+2 vs +1) → A first.
        // Unfiltered H2H would credit away sides and rank B first (4 H2H pts vs 3).
        var rules = Rules(RankingCriterion.Points, RankingCriterion.HeadToHead);
        var matches = new[]
        {
            new StandingMatch(_a, _b, 3, 1), new StandingMatch(_b, _a, 1, 0), new StandingMatch(_a, _c, 0, 0),
            new StandingMatch(_b, _c, 0, 0)
        };

        var standing = StandingCalculator.Calculate([_a, _b, _c], matches, rules, StandingVenueFilter.Home);

        standing.Find(_a)!.Points.Should().Be(4);
        standing.Find(_b)!.Points.Should().Be(4);
        standing.Rows[0].EntryId.Should().Be(_a);
        standing.Rows[1].EntryId.Should().Be(_b);
    }

    [Fact]
    public void Calculate_away_filter_head_to_head_uses_only_away_legs()
    {
        // Symmetric to home: away-only H2H must ignore home legs among tied teams.
        var rules = Rules(RankingCriterion.Points, RankingCriterion.HeadToHead);
        var matches = new[]
        {
            new StandingMatch(_b, _a, 1, 3), new StandingMatch(_a, _b, 0, 1), new StandingMatch(_c, _a, 0, 0),
            new StandingMatch(_c, _b, 0, 0)
        };

        var standing = StandingCalculator.Calculate([_a, _b, _c], matches, rules, StandingVenueFilter.Away);

        standing.Find(_a)!.Points.Should().Be(4);
        standing.Find(_b)!.Points.Should().Be(4);
        standing.Rows[0].EntryId.Should().Be(_a);
        standing.Rows[1].EntryId.Should().Be(_b);
    }

    [Fact]
    public void Calculate_rejects_empty_participants()
    {
        var act = () => StandingCalculator.Calculate(
            [],
            [],
            Rules(RankingCriterion.Points));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StandingErrorCodes.ParticipantsInvalid);
    }

    [Fact]
    public void Calculate_penalty_changes_order_by_net_points()
    {
        // Case 1: A 6 / B 3 / C 0 sportifs ; A −4 → B first on points alone.
        var rules = Rules(RankingCriterion.Points, RankingCriterion.GoalDifference, RankingCriterion.GoalsFor);
        var matches = new[]
        {
            new StandingMatch(_a, _b, 2, 0), new StandingMatch(_a, _c, 1, 0), new StandingMatch(_b, _c, 1, 0)
        };

        var standing = StandingCalculator.Calculate(
            [_a, _b, _c],
            matches,
            rules,
            penalties: [new StandingPenalty(_a, 4)]);

        standing.Rows.Select(r => r.EntryId).Should().Equal(_b, _a, _c);
        standing.Find(_a)!.Points.Should().Be(2);
        standing.Find(_b)!.Points.Should().Be(3);
        standing.Find(_a)!.Wins.Should().Be(2);
    }

    [Fact]
    public void Calculate_sums_multiple_penalties_for_same_entry()
    {
        // Case 2: A has 7 sport points (2W 1D) then −1 and −3 → 3.
        var rules = Rules(RankingCriterion.Points);
        var matches = new[]
        {
            new StandingMatch(_a, _b, 1, 0), new StandingMatch(_a, _c, 2, 0), new StandingMatch(_a, _b, 1, 1)
        };

        var standing = StandingCalculator.Calculate(
            [_a, _b, _c],
            matches,
            rules,
            penalties: [new StandingPenalty(_a, 1), new StandingPenalty(_a, 3)]);

        standing.Find(_a)!.Points.Should().Be(3);
    }

    [Fact]
    public void Calculate_allows_negative_net_points()
    {
        // Case 3: no matches, −3 → Points = −3.
        var rules = Rules(RankingCriterion.Points);

        var standing = StandingCalculator.Calculate(
            [_a, _b],
            [],
            rules,
            penalties: [new StandingPenalty(_a, 3)]);

        standing.Find(_a)!.Points.Should().Be(-3);
        standing.Find(_b)!.Points.Should().Be(0);
        standing.Rows[0].EntryId.Should().Be(_b);
    }

    [Fact]
    public void Calculate_penalties_do_not_affect_head_to_head_mini_table()
    {
        // Case 4: A and B both 4 sport points; H2H favors A. After A −1, global Points ranks B first.
        // A drops to 3 (tied with C who beat A); H2H among A/C then ranks C ahead — proving the
        // global Points step applied the penalty before any H2H mini-table.
        var rules = Rules(RankingCriterion.Points, RankingCriterion.HeadToHead);
        var matches = new[]
        {
            new StandingMatch(_a, _c, 1, 5), new StandingMatch(_b, _c, 3, 0), new StandingMatch(_a, _b, 1, 0),
            new StandingMatch(_b, _a, 0, 0)
        };

        var without = StandingCalculator.Calculate([_a, _b, _c], matches, rules);
        without.Find(_a)!.Points.Should().Be(4);
        without.Find(_b)!.Points.Should().Be(4);
        without.Rows.Select(r => r.EntryId).Should().Equal(_a, _b, _c);

        var withPenalty = StandingCalculator.Calculate(
            [_a, _b, _c],
            matches,
            rules,
            penalties: [new StandingPenalty(_a, 1)]);

        withPenalty.Find(_a)!.Points.Should().Be(3);
        withPenalty.Find(_b)!.Points.Should().Be(4);
        withPenalty.Find(_c)!.Points.Should().Be(3);
        withPenalty.Rows.Select(r => r.EntryId).Should().Equal(_b, _c, _a);
    }

    [Fact]
    public void Calculate_home_filter_still_applies_global_penalty()
    {
        // Case 5: home-only points for A = 3; global penalty −3 → 0.
        var rules = Rules(RankingCriterion.Points, RankingCriterion.GoalDifference);
        var matches = new[] { new StandingMatch(_a, _b, 2, 0), new StandingMatch(_b, _a, 3, 0) };

        var standing = StandingCalculator.Calculate(
            [_a, _b],
            matches,
            rules,
            StandingVenueFilter.Home,
            [new StandingPenalty(_a, 3)]);

        standing.Find(_a)!.Played.Should().Be(1);
        standing.Find(_a)!.Points.Should().Be(0);
        standing.Find(_b)!.Points.Should().Be(3);
    }

    [Fact]
    public void Calculate_null_or_empty_penalties_match_baseline_behavior()
    {
        var rules = Rules(RankingCriterion.Points, RankingCriterion.GoalDifference);
        var matches = new[]
        {
            new StandingMatch(_a, _b, 2, 0), new StandingMatch(_a, _c, 1, 0), new StandingMatch(_b, _c, 3, 1)
        };

        var baseline = StandingCalculator.Calculate([_a, _b, _c], matches, rules);
        var withNull = StandingCalculator.Calculate([_a, _b, _c], matches, rules, penalties: null);
        var withEmpty = StandingCalculator.Calculate([_a, _b, _c], matches, rules, penalties: []);

        withNull.Rows.Select(r => (r.EntryId, r.Points)).Should()
            .Equal(baseline.Rows.Select(r => (r.EntryId, r.Points)));
        withEmpty.Rows.Select(r => (r.EntryId, r.Points)).Should()
            .Equal(baseline.Rows.Select(r => (r.EntryId, r.Points)));
    }

    [Fact]
    public void Calculate_final_tie_break_uses_regulation_criteria_then_entry_id_over_20_runs()
    {
        var matches = new[]
        {
            new StandingMatch(_a, _b, 1, 1), new StandingMatch(_a, _c, 3, 0), new StandingMatch(_b, _c, 2, 0)
        };

        Standing? firstWithGoalDifference = null;
        var rulesWithGoalDifference = Rules(RankingCriterion.Points, RankingCriterion.GoalDifference);
        for (var run = 0; run < 20; run++)
        {
            var standing = StandingCalculator.Calculate([_a, _b, _c], matches, rulesWithGoalDifference);
            firstWithGoalDifference ??= standing;
            standing.Rows.Select(r => r.EntryId).Should().Equal(firstWithGoalDifference.Rows.Select(r => r.EntryId));
            standing.Rows[0].EntryId.Should().Be(_a);
            standing.Rows[1].EntryId.Should().Be(_b);
        }

        Standing? firstPointsOnly = null;
        var rulesPointsOnly = Rules(RankingCriterion.Points);
        for (var run = 0; run < 20; run++)
        {
            var standing = StandingCalculator.Calculate([_a, _b, _c], matches, rulesPointsOnly);
            firstPointsOnly ??= standing;
            standing.Rows.Select(r => r.EntryId).Should().Equal(firstPointsOnly.Rows.Select(r => r.EntryId));
            standing.Rows[0].EntryId.Value.CompareTo(standing.Rows[1].EntryId.Value)
                .Should()
                .BeLessThan(0, "EntryId is the last-resort tie-break when points stay tied");
        }
    }

    [Fact]
    public void Calculate_recursive_head_to_head_reapplies_on_remaining_tied_subgroup()
    {
        // Mini-table of four splits D alone then {A,B,C}. Among {A,B,C}, C is uniquely first
        // and A/B stay tied until their own match is re-applied.
        var rules = Recursive(
            RankingCriterion.HeadToHead,
            RankingCriterion.GoalDifference,
            RankingCriterion.GoalsFor);
        var matches = RecursiveCascadeMatches();

        var recursive = StandingCalculator.Calculate([_a, _b, _c, _d], matches, rules);
        recursive.Rows.Select(r => r.EntryId).Should().Equal(_d, _c, _b, _a);

        var singlePass = StandingCalculator.Calculate(
            [_a, _b, _c, _d],
            matches,
            Rules(RankingCriterion.HeadToHead, RankingCriterion.GoalDifference, RankingCriterion.GoalsFor));
        singlePass.Rows[0].EntryId.Should().Be(_d);
        singlePass.Rows.Skip(1).Select(r => r.EntryId).Should().NotEqual([_c, _b, _a]);
    }

    [Fact]
    public void Calculate_recursive_head_to_head_leaves_three_way_cycle_tied_until_entry_id()
    {
        var rules = Recursive(RankingCriterion.Points, RankingCriterion.HeadToHead);
        var matches = new[]
        {
            new StandingMatch(_a, _b, 1, 0),
            new StandingMatch(_b, _c, 1, 0),
            new StandingMatch(_c, _a, 1, 0)
        };

        var standing = StandingCalculator.Calculate([_a, _b, _c], matches, rules);
        var expected = new[] { _a, _b, _c }.OrderBy(id => id.Value).ToArray();

        standing.Rows.Select(r => r.Points).Should().OnlyContain(points => points == 3);
        standing.Rows.Select(r => r.EntryId).Should().Equal(expected);
    }

    [Fact]
    public void Calculate_recursive_head_to_head_is_noop_when_tied_teams_have_not_played()
    {
        var recursive = Recursive(RankingCriterion.Points, RankingCriterion.HeadToHead, RankingCriterion.GoalDifference);
        var singlePass = Rules(RankingCriterion.Points, RankingCriterion.HeadToHead, RankingCriterion.GoalDifference);

        var recursiveStanding = StandingCalculator.Calculate([_a, _b], [], recursive);
        var singlePassStanding = StandingCalculator.Calculate([_a, _b], [], singlePass);
        var expected = new[] { _a, _b }.OrderBy(id => id.Value).ToArray();

        recursiveStanding.Rows.Select(r => r.EntryId).Should().Equal(expected);
        singlePassStanding.Rows.Select(r => r.EntryId).Should().Equal(expected);
    }

    [Fact]
    public void Calculate_recursive_head_to_head_keeps_two_tied_pairs_after_two_by_two_split()
    {
        var rules = Recursive(RankingCriterion.HeadToHead);
        var matches = new[]
        {
            new StandingMatch(_a, _b, 0, 0),
            new StandingMatch(_c, _d, 0, 0),
            new StandingMatch(_a, _c, 1, 0),
            new StandingMatch(_a, _d, 1, 0),
            new StandingMatch(_b, _c, 1, 0),
            new StandingMatch(_b, _d, 1, 0)
        };

        var standing = StandingCalculator.Calculate([_a, _b, _c, _d], matches, rules);
        var top = new[] { _a, _b }.OrderBy(id => id.Value).ToArray();
        var bottom = new[] { _c, _d }.OrderBy(id => id.Value).ToArray();

        standing.Rows.Select(r => r.EntryId).Should().Equal([.. top, .. bottom]);
    }

    [Fact]
    public void Calculate_recursive_head_to_head_skips_incomplete_mini_league()
    {
        // A, B and C all have 3 points. Only A-B played among them, so Recursive skips H2H
        // and overall goal difference ranks C first. Single-pass H2H still uses the A-B result.
        var outsider = EntryId.New();
        var matches = new[]
        {
            new StandingMatch(_a, _b, 1, 0),
            new StandingMatch(_c, outsider, 5, 0),
            new StandingMatch(_b, outsider, 1, 0),
            new StandingMatch(outsider, _a, 1, 0)
        };
        var recursive = Recursive(
            RankingCriterion.Points,
            RankingCriterion.HeadToHead,
            RankingCriterion.GoalDifference);
        var singlePass = Rules(
            RankingCriterion.Points,
            RankingCriterion.HeadToHead,
            RankingCriterion.GoalDifference);

        var recursiveStanding = StandingCalculator.Calculate([_a, _b, _c], matches, recursive);
        recursiveStanding.Find(_a)!.Points.Should().Be(3);
        recursiveStanding.Find(_b)!.Points.Should().Be(3);
        recursiveStanding.Find(_c)!.Points.Should().Be(3);
        var tiedOnGoalDifference = new[] { _a, _b }.OrderBy(id => id.Value).ToArray();
        recursiveStanding.Rows.Select(r => r.EntryId).Should().Equal([_c, .. tiedOnGoalDifference]);

        var singlePassStanding = StandingCalculator.Calculate([_a, _b, _c], matches, singlePass);
        singlePassStanding.Rows[0].EntryId.Should().Be(_a);
    }

    [Fact]
    public void Calculate_head_to_head_counts_forfeit_score_as_a_normal_mini_table_result()
    {
        // A 3-0 B is the administrative forfeit score. A, B and C each finish on 3 points.
        // Mini-table goal difference is A +2, C 0, B −2, so H2H ranks A then C then B.
        // Dropping the forfeit would leave A-B unplayed and Recursive H2H would skip.
        var rules = Recursive(RankingCriterion.Points, RankingCriterion.HeadToHead);
        var matches = new[]
        {
            new StandingMatch(_a, _b, 3, 0),
            new StandingMatch(_b, _c, 1, 0),
            new StandingMatch(_c, _a, 1, 0)
        };

        var standing = StandingCalculator.Calculate([_a, _b, _c], matches, rules);

        standing.Find(_a)!.Points.Should().Be(3);
        standing.Find(_b)!.Points.Should().Be(3);
        standing.Find(_c)!.Points.Should().Be(3);
        standing.Rows.Select(r => r.EntryId).Should().Equal(_a, _c, _b);
    }

    [Fact]
    public void Calculate_cancelled_match_is_absent_from_head_to_head_completeness()
    {
        // A, B and C all have 3 points. A-B is finished; A-C and B-C are cancelled and
        // therefore absent from the finished snapshot list. Recursive H2H skips the
        // incomplete group and overall goal difference ranks C first. Single-pass H2H
        // still uses the A-B result.
        var outsider = EntryId.New();
        var finishedOnly = new[]
        {
            new StandingMatch(_a, _b, 1, 0),
            new StandingMatch(_c, outsider, 5, 0),
            new StandingMatch(_b, outsider, 1, 0),
            new StandingMatch(outsider, _a, 1, 0)
        };
        var recursive = Recursive(
            RankingCriterion.Points,
            RankingCriterion.HeadToHead,
            RankingCriterion.GoalDifference);
        var singlePass = Rules(
            RankingCriterion.Points,
            RankingCriterion.HeadToHead,
            RankingCriterion.GoalDifference);

        var recursiveStanding = StandingCalculator.Calculate([_a, _b, _c], finishedOnly, recursive);
        recursiveStanding.Find(_a)!.Points.Should().Be(3);
        recursiveStanding.Find(_b)!.Points.Should().Be(3);
        recursiveStanding.Find(_c)!.Points.Should().Be(3);
        var tiedOnGoalDifference = new[] { _a, _b }.OrderBy(id => id.Value).ToArray();
        recursiveStanding.Rows.Select(r => r.EntryId).Should().Equal([_c, .. tiedOnGoalDifference]);

        var singlePassStanding = StandingCalculator.Calculate([_a, _b, _c], finishedOnly, singlePass);
        singlePassStanding.Rows[0].EntryId.Should().Be(_a);
    }

    [Fact]
    public void Calculate_recursive_penalties_stay_out_of_head_to_head_mini_table()
    {
        // A beat C, then A draws an outsider and C beats an outsider: A 4, C 3.
        // After A −1 both sit on 3. H2H still uses A's 1-0 win, so A ranks first.
        // If the penalty leaked into the mini-table, A would have 2 mini-table points and C would lead.
        var outsider = EntryId.New();
        var rules = Recursive(RankingCriterion.Points, RankingCriterion.HeadToHead);
        var matches = new[]
        {
            new StandingMatch(_a, _c, 1, 0),
            new StandingMatch(_a, outsider, 0, 0),
            new StandingMatch(_c, outsider, 1, 0)
        };

        var withPenalty = StandingCalculator.Calculate(
            [_a, _c],
            matches,
            rules,
            penalties: [new StandingPenalty(_a, 1)]);

        withPenalty.Find(_a)!.Points.Should().Be(3);
        withPenalty.Find(_c)!.Points.Should().Be(3);
        withPenalty.Rows.Select(r => r.EntryId).Should().Equal(_a, _c);
    }

    [Fact]
    public void Calculate_head_to_head_as_first_criterion_ranks_mini_table_before_points()
    {
        var outsider = EntryId.New();
        var rules = Recursive(RankingCriterion.HeadToHead, RankingCriterion.Points, RankingCriterion.GoalDifference);
        var matches = new[]
        {
            new StandingMatch(_a, _b, 1, 0),
            new StandingMatch(_b, outsider, 5, 0)
        };

        var standing = StandingCalculator.Calculate([_a, _b], matches, rules);

        standing.Find(_a)!.Points.Should().Be(standing.Find(_b)!.Points);
        standing.Find(_b)!.GoalDifference.Should().BeGreaterThan(standing.Find(_a)!.GoalDifference);
        standing.Rows.Select(r => r.EntryId).Should().Equal(_a, _b);
    }

    [Fact]
    public void Calculate_unresolved_ties_order_by_entry_id()
    {
        var rules = Rules(RankingCriterion.Points);
        var standing = StandingCalculator.Calculate([_a, _b, _c], [], rules);
        var expected = new[] { _a, _b, _c }.OrderBy(id => id.Value).ToArray();

        standing.Rows.Select(r => r.EntryId).Should().Equal(expected);
        standing.Rows.Select(r => r.Position).Should().Equal(1, 2, 3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Double_forfeit_awards_zero_points_and_a_loss_to_each_side(int lossPoints)
    {
        var rules = new StandingRules(new PointsPolicy(3, 1, lossPoints), [RankingCriterion.Points]);
        var matches = new[] { new StandingMatch(_a, _b, 0, 0, isDoubleForfeit: true) };

        var standing = StandingCalculator.Calculate([_a, _b], matches, rules);

        standing.Rows.Should().OnlyContain(row =>
            row.Played == 1 && row.Wins == 0 && row.Draws == 0 && row.Losses == 1 && row.Points == 0);
    }

    [Fact]
    public void Played_nil_nil_remains_a_draw()
    {
        var rules = Rules(RankingCriterion.Points);
        var matches = new[] { new StandingMatch(_a, _b, 0, 0) };

        var standing = StandingCalculator.Calculate([_a, _b], matches, rules);

        standing.Rows.Should().OnlyContain(row =>
            row.Played == 1 && row.Draws == 1 && row.Losses == 0 && row.Points == 1);
    }

    [Fact]
    public void Calculate_bye_adds_win_points_and_nothing_else()
    {
        var rules = new StandingRules(new PointsPolicy(2, 1, 0), [RankingCriterion.Points]);

        var standing = StandingCalculator.Calculate([_a, _b], [], rules, byes: [_b, _b]);

        var row = standing.Find(_b)!;
        row.Points.Should().Be(4);
        row.Played.Should().Be(0);
        row.Wins.Should().Be(0);
        row.GoalsFor.Should().Be(0);
        row.GoalsAgainst.Should().Be(0);
        standing.Rows.Select(r => r.EntryId).Should().Equal(_b, _a);
    }

    [Fact]
    public void Calculate_bye_combines_with_penalty_and_ignores_non_participant()
    {
        var standing = StandingCalculator.Calculate(
            [_a, _b],
            [],
            Rules(RankingCriterion.Points),
            penalties: [new StandingPenalty(_a, 1)],
            byes: [_a, _c]);

        standing.Rows.Should().HaveCount(2);
        standing.Find(_a)!.Points.Should().Be(2);
        standing.Find(_b)!.Points.Should().Be(0);
    }

    [Theory]
    [InlineData(StandingVenueFilter.Home)]
    [InlineData(StandingVenueFilter.Away)]
    public void Calculate_bye_has_no_venue(StandingVenueFilter filter)
    {
        var standing = StandingCalculator.Calculate([_a], [], Rules(RankingCriterion.Points), filter, byes: [_a]);

        standing.Find(_a)!.Points.Should().Be(0);
    }

    [Fact]
    public void Calculate_goal_difference_ranks_above_a_higher_goal_total()
    {
        var rules = Rules(RankingCriterion.Points, RankingCriterion.GoalDifference);
        var matches = new[] { new StandingMatch(_a, _c, 5, 4), new StandingMatch(_b, _d, 2, 0) };

        var standing = StandingCalculator.Calculate([_a, _b, _c, _d], matches, rules);

        standing.Rows.Take(2).Select(r => r.EntryId).Should().Equal(_b, _a);
    }

    [Fact]
    public void Calculate_head_to_head_goal_difference_ranks_above_a_higher_goal_total()
    {
        // Each side wins once. Differences: B +2, A 0, C -2. Goal totals would give C, A, B.
        var rules = Rules(RankingCriterion.Points, RankingCriterion.HeadToHead);
        var matches = new[]
        {
            new StandingMatch(_a, _b, 1, 0), new StandingMatch(_b, _c, 3, 0), new StandingMatch(_c, _a, 5, 4)
        };

        var standing = StandingCalculator.Calculate([_a, _b, _c], matches, rules);

        standing.Rows.Select(r => r.EntryId).Should().Equal(_b, _a, _c);
    }

    [Fact]
    public void Calculate_adds_loss_points_for_each_defeat()
    {
        var rules = new StandingRules(new PointsPolicy(4, 2, 1), [RankingCriterion.Points]);
        var matches = new[] { new StandingMatch(_a, _b, 1, 0), new StandingMatch(_b, _a, 0, 2) };

        var standing = StandingCalculator.Calculate([_a, _b], matches, rules);

        standing.Find(_a)!.Points.Should().Be(8);
        standing.Find(_b)!.Points.Should().Be(2);
    }

    private static StandingRules Rules(params RankingCriterion[] criteria) =>
        new(new PointsPolicy(3, 1, 0), criteria);

    private static StandingRules Recursive(params RankingCriterion[] criteria) =>
        new(new PointsPolicy(3, 1, 0), criteria, HeadToHeadMode.Recursive);

    private StandingMatch[] RecursiveCascadeMatches() =>
    [
        // D uniquely first; A/B/C stay tied. Among A/B/C, C is first; A/B stay tied until B beats A.
        new(_a, _b, 0, 1),
        new(_a, _c, 2, 1),
        new(_a, _d, 1, 2),
        new(_b, _c, 1, 2),
        new(_b, _d, 1, 2),
        new(_c, _d, 0, 1)
    ];
}
