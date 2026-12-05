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
    [InlineData(1, 1, 1, false)]
    [InlineData(2, 2, 3, true)]
    [InlineData(3, 1, 3, false)]
    [InlineData(5, 1, 5, false)]
    [InlineData(6, 2, 9, false)]
    [InlineData(8, 4, 15, true)]
    [InlineData(12, 3, 21, false)]
    [InlineData(16, 5, 31, true)]
    [InlineData(32, 6, 63, true)]
    public void Plan_table_matches_generation_contract(
        int firstRoundConfrontations,
        int maxRounds,
        int expectedPairCountAtMaxRounds,
        bool thirdPlaceAvailable)
    {
        CupShape.ComputeMaxCompetitiveRoundCount(firstRoundConfrontations).Should().Be(maxRounds);
        CupShape.ThirdPlaceIsAvailable(firstRoundConfrontations, maxRounds).Should().Be(thirdPlaceAvailable);

        var plan = CupTreeMaterializer.Plan(
            CupShape.Create(firstRoundConfrontations, maxRounds, thirdPlaceEnabled: false));
        plan.BracketPairs.Should().HaveCount(expectedPairCountAtMaxRounds);
        plan.SlotKeys.Should().OnlyHaveUniqueItems();
        plan.BracketPairs.Select(p => p.PairKey).Should().OnlyHaveUniqueItems();
    }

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
    public void Plan_materializes_contract_pair_keys_and_third_place_round_number()
    {
        var shape = CupShape.Create(8, 4, thirdPlaceEnabled: true);
        var plan = CupTreeMaterializer.Plan(shape);

        plan.BracketPairs.Should().Contain(p => p.PairKey == "P1" && p.RoundNumber == 1);
        plan.BracketPairs.Should().Contain(p => p.PairKey == "T2-P1" && p.RoundNumber == 2);
        plan.BracketPairs.Should().Contain(p => p.PairKey == "T4-P1" && p.RoundNumber == 4);
        plan.BracketPairs.Should().Contain(
            p => p.PairKey == "PF-P1" && p.RoundNumber == CupShape.ThirdPlaceRoundNumber && p.IsThirdPlace);
        plan.Rounds.Should().Contain(r => r.RoundNumber == CupShape.ThirdPlaceRoundNumber);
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

    [Fact]
    public void Plan_three_competitive_rounds_writes_default_french_round_names_by_distance()
    {
        var plan = CupTreeMaterializer.Plan(CupShape.Create(4, 3, thirdPlaceEnabled: false));

        plan.Rounds
            .Where(round => round.RoundNumber != CupShape.ThirdPlaceRoundNumber)
            .OrderBy(round => round.RoundNumber)
            .Select(round => round.RoundName)
            .Should()
            .Equal("Quarts de finale", "Demi-finales", "Finale");
    }
}
