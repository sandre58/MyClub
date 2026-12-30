// -----------------------------------------------------------------------
// <copyright file="ConfrontationTiePenaltyShootoutFactoryTests.cs" company="Stéphane ANDRE">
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
/// <see cref="ConfrontationTiePenaltyShootoutFactory.Create"/> confrontation-tie eligibility rules.
/// </summary>
public sealed class ConfrontationTiePenaltyShootoutFactoryTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Create_rejects_when_only_one_side_of_the_return_leg_is_swapped(bool homeIsSwapped)
    {
        var outsider = EntryId.New();
        var act = () => ConfrontationTiePenaltyShootoutFactory.Create(
            TwoLegFormat(),
            FirstLeg(new Score(1, 0)),
            new ReturnLegShootoutCandidate(
                homeIsSwapped ? _entryB : outsider,
                homeIsSwapped ? outsider : _entryA,
                new Score(1, 0),
                false,
                new PenaltyShootoutScore(5, 4)));

        act.Should().Throw<DomainException>().WithMessage("*swap on the return leg*");
    }

    private readonly EntryId _entryA = EntryId.New();
    private readonly EntryId _entryB = EntryId.New();

    private static TieFormat TwoLegFormat(bool awayGoals = false, bool withShootout = true) =>
        new(
            TieFormat.TwoLegs,
            true,
            awayGoals ? new AwayGoalsRule() : null,
            penaltyShootoutRule: withShootout ? new PenaltyShootoutRule() : null);

    [Fact]
    public void Create_accepts_unequal_return_with_level_aggregate()
    {
        var tieFormat = TwoLegFormat();
        var result = CreateFlagged(tieFormat, new Score(1, 0), new Score(1, 0));

        result.Type.Should().Be(ResultType.Played);
        result.Score.Should().Be(new Score(1, 0));
        result.PenaltyShootoutScore.Should().Be(new PenaltyShootoutScore(5, 4));
        result.ConfrontationTiePenaltyShootout.Should().BeTrue();
    }

    [Fact]
    public void Create_rejects_equal_return_play_score()
    {
        var tieFormat = TwoLegFormat();
        var act = () => CreateFlagged(tieFormat, new Score(1, 0), new Score(0, 0));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }

    [Fact]
    public void Create_rejects_non_decisive_shootout()
    {
        var tieFormat = TwoLegFormat();
        var act = () => ConfrontationTiePenaltyShootoutFactory.Create(
            tieFormat,
            FirstLeg(new Score(1, 0)),
            ReturnLeg(new Score(1, 0), new PenaltyShootoutScore(3, 3)));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }

    [Fact]
    public void Create_rejects_level_first_leg_with_breaking_return_aggregate()
    {
        var tieFormat = TwoLegFormat();
        var act = () => CreateFlagged(tieFormat, new Score(1, 0), new Score(5, 0));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }

    [Fact]
    public void Create_rejects_another_breaking_return_score_for_same_first_leg()
    {
        var tieFormat = TwoLegFormat();
        CreateFlagged(tieFormat, new Score(1, 0), new Score(1, 0)).ConfrontationTiePenaltyShootout.Should().BeTrue();

        var act = () => CreateFlagged(tieFormat, new Score(1, 0), new Score(0, 3));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }

    [Fact]
    public void Create_rejects_equal_legs_without_shootout_rule_on_format()
    {
        var tieFormat = TwoLegFormat(withShootout: false);
        var act = () => CreateFlagged(tieFormat, new Score(0, 0), new Score(0, 0));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }

    [Fact]
    public void Create_rejects_when_return_leg_does_not_swap_entries()
    {
        var tieFormat = TwoLegFormat();
        var act = () => ConfrontationTiePenaltyShootoutFactory.Create(
            tieFormat,
            FirstLeg(new Score(1, 0)),
            new ReturnLegShootoutCandidate(
                _entryA,
                _entryB,
                new Score(0, 1),
                false,
                new PenaltyShootoutScore(5, 4)));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }

    [Fact]
    public void Create_rejects_single_leg_format_without_aggregate()
    {
        var tieFormat = new TieFormat(
            TieFormat.SingleLeg,
            false,
            penaltyShootoutRule: new PenaltyShootoutRule());
        var act = () => CreateFlagged(tieFormat, new Score(1, 0), new Score(0, 1));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }

    [Fact]
    public void Create_rejects_when_away_goals_break_level_aggregate()
    {
        var tieFormat = TwoLegFormat(true);
        var act = () => CreateFlagged(tieFormat, new Score(2, 1), new Score(1, 0));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }

    [Fact]
    public void Create_accepts_same_scores_without_away_goals_rule()
    {
        var tieFormat = TwoLegFormat();
        var result = CreateFlagged(tieFormat, new Score(2, 1), new Score(1, 0));

        result.ConfrontationTiePenaltyShootout.Should().BeTrue();
    }

    [Theory]
    [InlineData(ResultType.Forfeit)]
    [InlineData(ResultType.WalkOver)]
    public void Create_rejects_when_first_leg_is_forfeit_or_walkover(ResultType resultType)
    {
        var tieFormat = TwoLegFormat();
        var act = () => ConfrontationTiePenaltyShootoutFactory.Create(
            tieFormat,
            new FirstLegPlayResult(_entryA, _entryB, MatchStatus.Finished, new Score(1, 0), resultType),
            ReturnLeg(new Score(1, 0)));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }

    [Fact]
    public void Create_rejects_when_first_leg_not_finished()
    {
        var tieFormat = TwoLegFormat();
        var act = () => ConfrontationTiePenaltyShootoutFactory.Create(
            tieFormat,
            new FirstLegPlayResult(_entryA, _entryB, MatchStatus.Live, new Score(1, 0)),
            ReturnLeg(new Score(1, 0)));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }

    [Fact]
    public void Create_rejects_when_first_leg_home_and_away_are_the_same_entry()
    {
        var tieFormat = TwoLegFormat();
        var duplicate = EntryId.New();
        var act = () => ConfrontationTiePenaltyShootoutFactory.Create(
            tieFormat,
            new FirstLegPlayResult(duplicate, duplicate, MatchStatus.Finished, new Score(1, 0)),
            new ReturnLegShootoutCandidate(duplicate, duplicate, new Score(0, 1), false, new PenaltyShootoutScore(5, 4)));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }

    private MatchResult CreateFlagged(TieFormat tieFormat, Score firstScore, Score returnScore) =>
        ConfrontationTiePenaltyShootoutFactory.Create(
            tieFormat,
            FirstLeg(firstScore),
            ReturnLeg(returnScore));

    private FirstLegPlayResult FirstLeg(Score score) =>
        new(_entryA, _entryB, MatchStatus.Finished, score);

    private ReturnLegShootoutCandidate ReturnLeg(Score score, PenaltyShootoutScore? shootout = null) =>
        new(_entryB, _entryA, score, false, shootout ?? new PenaltyShootoutScore(5, 4));
}
