// -----------------------------------------------------------------------
// <copyright file="StandingCompleteTiesTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Standings;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Standings;

public sealed class StandingCompleteTiesTests
{
    private readonly EntryId _a = new(new Guid("00000000-0000-0000-0000-000000000001"));
    private readonly EntryId _b = new(new Guid("00000000-0000-0000-0000-000000000002"));
    private readonly EntryId _c = new(new Guid("00000000-0000-0000-0000-000000000003"));

    [Fact]
    public void Calculate_records_complete_ties_without_sharing_positions()
    {
        var rules = new StandingRules(new PointsPolicy(3, 1, 0), [RankingCriterion.Points]);
        var standing = StandingCalculator.Calculate(
            [_a, _b, _c],
            [new StandingMatch(_a, _b, 0, 0), new StandingMatch(_a, _c, 0, 0), new StandingMatch(_b, _c, 0, 0)],
            rules);

        standing.Rows.Select(row => row.Position).Should().Equal(1, 2, 3);
        standing.CompleteTies.Should().ContainSingle()
            .Which.Should().BeEquivalentTo([_a, _b, _c]);
    }

    [Fact]
    public void Calculate_leaves_no_complete_tie_when_head_to_head_separates_teams()
    {
        var rules = new StandingRules(
            new PointsPolicy(3, 1, 0),
            [
                RankingCriterion.Points,
                RankingCriterion.GoalDifference,
                RankingCriterion.GoalsFor,
                RankingCriterion.HeadToHead
            ],
            HeadToHeadMode.Recursive);
        var standing = StandingCalculator.Calculate(
            [_a, _b, _c],
            [new StandingMatch(_a, _b, 1, 0), new StandingMatch(_a, _c, 1, 2), new StandingMatch(_b, _c, 2, 1)],
            rules);

        standing.CompleteTies.Should().BeEmpty();
        standing.Rows.Select(row => row.EntryId).Should().Equal(_c, _a, _b);
        standing.Rows.Select(row => row.Position).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void Without_keeps_remaining_complete_ties_and_does_not_recalculate_them()
    {
        var rules = new StandingRules(new PointsPolicy(3, 1, 0), [RankingCriterion.Points]);
        var standing = StandingCalculator.Calculate(
            [_a, _b, _c],
            [new StandingMatch(_a, _b, 0, 0), new StandingMatch(_a, _c, 0, 0), new StandingMatch(_b, _c, 0, 0)],
            rules);

        var remaining = standing.Without(new HashSet<EntryId> { _a });

        remaining.Rows.Select(row => row.EntryId).Should().Equal(_b, _c);
        remaining.Rows.Select(row => row.Position).Should().Equal(1, 2);
        remaining.CompleteTies.Should().ContainSingle()
            .Which.Should().BeEquivalentTo([_b, _c]);
    }

    [Fact]
    public void Constructor_without_ties_stays_empty()
    {
        var standing = new Standing([]);

        standing.CompleteTies.Should().BeEmpty();
    }
}
