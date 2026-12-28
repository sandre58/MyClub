// -----------------------------------------------------------------------
// <copyright file="ShootoutConditionTests.cs" company="Stéphane ANDRE">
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

public sealed class ShootoutConditionTests
{
    private static readonly EntryId First = EntryId.New();
    private static readonly EntryId Second = EntryId.New();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ForReturnLeg_matches_exactly_the_scores_the_aggregate_leaves_level(bool awayGoals)
    {
        var format = TwoLegs(awayGoals);
        var firstScore = new Score(2, 1);
        var condition = ShootoutCondition.ForReturnLeg(format, FirstLeg(firstScore), Second, First);

        condition.Should().NotBeNull();
        for (var home = 0; home <= 5; home++)
        {
            for (var away = 0; away <= 5; away++)
            {
                var level = TwoLegAggregateEvaluator.AfterTwoLegPlayScores(
                    format, First, Second, First, Second, firstScore, Second, First, new Score(home, away));
                var matches = condition!.Value.ExactScore is { } exact
                    ? exact == new Score(home, away)
                    : home - away == condition.Value.GoalDifference;

                matches.Should().Be(level, "the return leg finished {0}-{1}", home, away);
            }
        }
    }

    [Theory]
    [InlineData(ResultType.Forfeit)]
    [InlineData(ResultType.WalkOver)]
    public void ForReturnLeg_is_unknown_after_a_withdrawn_first_leg(ResultType type) =>
        ShootoutCondition
            .ForReturnLeg(TwoLegs(false), FirstLeg(new Score(3, 0), type), Second, First)
            .Should()
            .BeNull();

    [Fact]
    public void ForReturnLeg_is_unknown_when_sides_are_not_swapped() =>
        ShootoutCondition
            .ForReturnLeg(TwoLegs(false), FirstLeg(new Score(1, 0)), First, Second)
            .Should()
            .BeNull();

    private static FirstLegPlayResult FirstLeg(Score score, ResultType type = ResultType.Played) =>
        new(First, Second, MatchStatus.Finished, score, type);

    private static TieFormat TwoLegs(bool awayGoals) =>
        new(TieFormat.TwoLegs, aggregateScoring: true, awayGoals ? new AwayGoalsRule() : null);
}
