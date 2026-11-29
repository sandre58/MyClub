// -----------------------------------------------------------------------
// <copyright file="CupTreeMaterializerTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class CupTreeMaterializerTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 1)]
    [InlineData(5, 1)]
    [InlineData(6, 2)]
    [InlineData(8, 4)]
    [InlineData(12, 3)]
    [InlineData(16, 5)]
    [InlineData(32, 6)]
    public void ComputeMaxCompetitiveRoundCount_matches_halving_prefix(int firstRound, int expectedMax)
    {
        CupShape.ComputeMaxCompetitiveRoundCount(firstRound).Should().Be(expectedMax);
    }

    [Theory]
    [InlineData(8, 4, true)]
    [InlineData(12, 3, false)]
    [InlineData(6, 2, false)]
    [InlineData(4, 2, false)]
    public void ThirdPlaceIsAvailable_requires_finale_from_two_semis(int firstRound, int roundCount, bool expected)
    {
        CupShape.ThirdPlaceIsAvailable(firstRound, roundCount).Should().Be(expected);
    }

    [Fact]
    public void Plan_four_first_round_confrontations_three_competitive_rounds_yields_seven_distinct_pair_keys()
    {
        var shape = CupShape.Create(4, 3, thirdPlaceEnabled: false);
        var plan = CupTreeMaterializer.Plan(shape);

        plan.BracketPairs.Should().HaveCount(7);
        plan.BracketPairs.Select(p => p.PairKey).Should().OnlyHaveUniqueItems();
        plan.BracketPairs.Where(p => !p.IsThirdPlace).Should().OnlyContain(
            p => p.RoundNumber >= 1 && p.RoundNumber <= 3);
    }
}