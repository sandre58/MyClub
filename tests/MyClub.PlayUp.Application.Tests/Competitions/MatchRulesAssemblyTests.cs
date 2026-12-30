// -----------------------------------------------------------------------
// <copyright file="MatchRulesAssemblyTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Competitions;

public sealed class MatchRulesAssemblyTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 3)]
    [InlineData(2, 2)]
    public void Build_rejects_a_forfeit_scale_whose_winner_does_not_outscore_the_loser(
        int winnerGoals,
        int loserGoals)
    {
        var withoutShootout = () => Build(winnerGoals, loserGoals, hasPenaltyShootout: false);
        var withShootout = () => Build(winnerGoals, loserGoals, hasPenaltyShootout: true);

        withoutShootout.Should().Throw<DomainException>()
            .Which.Code.Should().Be(RulesErrorCodes.AdministrativeResultPolicyInvalid);
        withShootout.Should().Throw<DomainException>()
            .Which.Code.Should().Be(RulesErrorCodes.AdministrativeResultPolicyInvalid);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(3, 0)]
    public void Build_accepts_a_strict_forfeit_scale(int winnerGoals, int loserGoals)
    {
        var withoutShootout = Build(winnerGoals, loserGoals, hasPenaltyShootout: false);
        var withShootout = Build(winnerGoals, loserGoals, hasPenaltyShootout: true);

        withoutShootout.AdministrativeResultPolicy.ForfeitWinnerGoals.Should().Be(winnerGoals);
        withoutShootout.AdministrativeResultPolicy.ForfeitLoserGoals.Should().Be(loserGoals);
        withShootout.AdministrativeResultPolicy.ForfeitWinnerGoals.Should().Be(winnerGoals);
        withShootout.PenaltyShootoutPolicy.Should().NotBeNull();
    }

    [Fact]
    public void Stored_non_strict_scale_remains_constructible()
    {
        var stored = new AdministrativeResultPolicy(0, 3);

        stored.ForfeitWinnerGoals.Should().Be(0);
        stored.ForfeitLoserGoals.Should().Be(3);
    }

    private static MatchRules Build(int winnerGoals, int loserGoals, bool hasPenaltyShootout) =>
        MatchRulesAssembly.Build(
            durationPerPeriod: 45,
            numberOfPeriods: 2,
            halfTimeDuration: 15,
            forfeitWinnerGoals: winnerGoals,
            forfeitLoserGoals: loserGoals,
            hasExtraTime: false,
            extraTimeDurationPerPeriod: null,
            extraTimeNumberOfPeriods: null,
            hasPenaltyShootout: hasPenaltyShootout,
            penaltyInitialKicksPerTeam: hasPenaltyShootout ? 5 : null);
}
