// -----------------------------------------------------------------------
// <copyright file="FixtureOutcomeResolverTests.cs" company="Stéphane ANDRE">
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

public sealed class FixtureOutcomeResolverTests
{
    private readonly EntryId _away = EntryId.New();
    private readonly FixtureId _fixtureId = FixtureId.New();
    private readonly EntryId _home = EntryId.New();

    private static TieFormat SingleLeg(
        bool withShootout = false,
        bool withExtraTime = false) =>
        new(
            TieFormat.SingleLeg,
            false,
            extraTimeRule: withExtraTime ? new ExtraTimeRule() : null,
            penaltyShootoutRule: withShootout ? new PenaltyShootoutRule() : null);

    private static TieFormat TwoLeg(
        bool awayGoals = false,
        bool withShootout = false,
        bool withExtraTime = false) =>
        new(
            TieFormat.TwoLegs,
            true,
            awayGoals ? new AwayGoalsRule() : null,
            withExtraTime ? new ExtraTimeRule() : null,
            withShootout ? new PenaltyShootoutRule() : null);

    [Fact]
    public void Resolve_single_leg_home_wins()
    {
        var outcome = FixtureOutcomeResolver.Resolve(SingleLeg(), OneLeg(new Score(2, 1)));

        outcome.WinnerEntryId.Should().Be(_home);
        outcome.LoserEntryId.Should().Be(_away);
    }

    [Fact]
    public void Resolve_single_leg_away_wins()
    {
        var outcome = FixtureOutcomeResolver.Resolve(SingleLeg(), OneLeg(new Score(1, 2)));

        outcome.WinnerEntryId.Should().Be(_away);
        outcome.LoserEntryId.Should().Be(_home);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    public void Resolve_single_leg_draw_without_shootout_is_undecided(int homeGoals, int awayGoals)
    {
        var act = () => FixtureOutcomeResolver.Resolve(SingleLeg(), OneLeg(new Score(homeGoals, awayGoals)));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeUndecided);
    }

    [Fact]
    public void Resolve_single_leg_draw_with_shootout_when_rule_allows()
    {
        var outcome = FixtureOutcomeResolver.Resolve(
            SingleLeg(true),
            OneLeg(new Score(1, 1), shootout: new PenaltyShootoutScore(5, 4)));

        outcome.WinnerEntryId.Should().Be(_home);
    }

    [Fact]
    public void Resolve_single_leg_tab_present_without_rule_is_invalid()
    {
        var act = () => FixtureOutcomeResolver.Resolve(
            SingleLeg(),
            OneLeg(new Score(1, 1), shootout: new PenaltyShootoutScore(5, 4)));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeInvalid);
    }

    [Fact]
    public void Resolve_single_leg_tab_without_extra_time_is_allowed()
    {
        var outcome = FixtureOutcomeResolver.Resolve(
            SingleLeg(true),
            OneLeg(new Score(0, 0), false, new PenaltyShootoutScore(4, 3)));

        outcome.WinnerEntryId.Should().Be(_home);
    }

    [Fact]
    public void Resolve_single_leg_draw_with_extra_time_required_but_not_played_is_undecided()
    {
        var act = () => FixtureOutcomeResolver.Resolve(
            SingleLeg(true, true),
            OneLeg(new Score(1, 1)));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeUndecided);
    }

    [Fact]
    public void Resolve_single_leg_draw_after_extra_time_uses_shootout()
    {
        var outcome = FixtureOutcomeResolver.Resolve(
            SingleLeg(true, true),
            OneLeg(new Score(2, 2), true, new PenaltyShootoutScore(5, 4)));

        outcome.WinnerEntryId.Should().Be(_home);
    }

    [Fact]
    public void Resolve_single_leg_extra_time_played_without_rule_is_invalid()
    {
        var act = () => FixtureOutcomeResolver.Resolve(
            SingleLeg(true),
            OneLeg(new Score(1, 0), true));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeInvalid);
    }

    [Fact]
    public void Resolve_single_leg_draw_with_extra_time_only_still_undecided_after_et()
    {
        var act = () => FixtureOutcomeResolver.Resolve(
            SingleLeg(withExtraTime: true),
            OneLeg(new Score(1, 1), true));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeUndecided);
    }

    [Fact]
    public void CanAlwaysDecideDraw_requires_penalty_shootout_rule()
    {
        SingleLeg().CanAlwaysDecideDraw().Should().BeFalse();
        SingleLeg(withExtraTime: true).CanAlwaysDecideDraw().Should().BeFalse();
        SingleLeg(true).CanAlwaysDecideDraw().Should().BeTrue();
        SingleLeg(true, true).CanAlwaysDecideDraw().Should().BeTrue();
    }

    [Theory]
    [InlineData(MatchStatus.Scheduled)]
    [InlineData(MatchStatus.Live)]
    [InlineData(MatchStatus.Postponed)]
    [InlineData(MatchStatus.Cancelled)]
    public void Resolve_rejects_when_not_finished(MatchStatus status)
    {
        var snapshot = new FixtureConfrontationSnapshot(
            _fixtureId,
            [
                new FixtureLegSnapshot(1, MatchId.New(), _home, _away, status, null, false)
            ]);

        var act = () => FixtureOutcomeResolver.Resolve(SingleLeg(), snapshot);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeNotFinished);
    }

    [Fact]
    public void Resolve_rejects_finished_without_score()
    {
        var snapshot = new FixtureConfrontationSnapshot(
            _fixtureId,
            [
                new FixtureLegSnapshot(1, MatchId.New(), _home, _away, MatchStatus.Finished, null, false)
            ]);

        var act = () => FixtureOutcomeResolver.Resolve(SingleLeg(), snapshot);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeInvalid);
    }

    [Fact]
    public void Resolve_rejects_same_home_and_away()
    {
        var same = EntryId.New();
        var snapshot = new FixtureConfrontationSnapshot(
            _fixtureId,
            [
                new FixtureLegSnapshot(1, MatchId.New(), same, same, MatchStatus.Finished, new Score(1, 0), false)
            ]);

        var act = () => FixtureOutcomeResolver.Resolve(SingleLeg(), snapshot);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeInvalid);
    }

    [Fact]
    public void Resolve_two_leg_aggregate_home_wins()
    {
        var outcome = FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(2, 0)),
                Leg(2, _away, _home, new Score(1, 0))));

        outcome.WinnerEntryId.Should().Be(_home);
        outcome.LoserEntryId.Should().Be(_away);
    }

    [Fact]
    public void Resolve_two_leg_aggregate_with_inverted_homes()
    {
        var outcome = FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(2, _away, _home, new Score(1, 0)),
                Leg(1, _home, _away, new Score(2, 0))));

        outcome.WinnerEntryId.Should().Be(_home);
    }

    [Fact]
    public void Resolve_two_leg_away_goals_decides_when_aggregate_tied()
    {
        // Leg1 A 2-1 B; Leg2 B 1-0 A → aggregate 2-2; B has 1 away goal, A has 0 → B wins
        var outcome = FixtureOutcomeResolver.Resolve(
            TwoLeg(true),
            Confrontation(
                Leg(1, _home, _away, new Score(2, 1)),
                Leg(2, _away, _home, new Score(1, 0))));

        outcome.WinnerEntryId.Should().Be(_away);
    }

    [Fact]
    public void Resolve_two_leg_away_goals_off_does_not_decide_tied_aggregate()
    {
        // Same scores as AG-on case (A 2, B 2; B would win on away goals) but AwayGoalsRule null → Undecided
        var act = () => FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(2, 1)),
                Leg(2, _away, _home, new Score(1, 0))));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeUndecided);
    }

    [Fact]
    public void Resolve_two_leg_extra_time_goals_in_score_decide_aggregate()
    {
        // Leg1 A 1-0 B; Leg2 after 90' B 1-0 A would be aggregate 1-1; ET makes Score 2-0 → aggregate A 1, B 2
        var outcome = FixtureOutcomeResolver.Resolve(
            TwoLeg(withExtraTime: true),
            Confrontation(
                Leg(1, _home, _away, new Score(1, 0)),
                Leg(2, _away, _home, new Score(2, 0), true)));

        outcome.WinnerEntryId.Should().Be(_away);
        outcome.LoserEntryId.Should().Be(_home);
    }

    [Fact]
    public void Resolve_two_leg_extra_time_played_without_rule_is_invalid()
    {
        var act = () => FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(1, 0)),
                Leg(2, _away, _home, new Score(2, 0), true)));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeInvalid);
    }

    [Fact]
    public void Resolve_rejects_duplicate_leg_index_in_snapshot()
    {
        var act = () => FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(1, 0)),
                Leg(1, _away, _home, new Score(0, 0))));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeInvalid);
    }

    [Fact]
    public void Resolve_two_leg_aggregate_tied_without_ag_uses_shootout_on_last_leg()
    {
        var outcome = FixtureOutcomeResolver.Resolve(
            TwoLeg(withShootout: true, withExtraTime: true),
            Confrontation(
                Leg(1, _home, _away, new Score(1, 0)),
                Leg(2, _away, _home, new Score(1, 0), true, new PenaltyShootoutScore(5, 4))));

        outcome.WinnerEntryId.Should().Be(_away);
    }

    [Fact]
    public void Resolve_two_leg_aggregate_tied_with_extra_time_required_but_not_played_is_undecided()
    {
        var act = () => FixtureOutcomeResolver.Resolve(
            TwoLeg(withShootout: true, withExtraTime: true),
            Confrontation(
                Leg(1, _home, _away, new Score(1, 0)),
                Leg(2, _away, _home, new Score(1, 0))));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeUndecided);
    }

    [Fact]
    public void Resolve_two_leg_aggregate_tied_undecided_without_shootout()
    {
        var act = () => FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(1, 1)),
                Leg(2, _away, _home, new Score(0, 0))));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeUndecided);
    }

    [Fact]
    public void Resolve_rejects_et_on_non_final_leg()
    {
        var act = () => FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(1, 1), true),
                Leg(2, _away, _home, new Score(0, 0))));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeInvalid);
    }

    [Fact]
    public void Resolve_rejects_tab_on_non_final_leg()
    {
        var act = () => FixtureOutcomeResolver.Resolve(
            TwoLeg(withShootout: true),
            Confrontation(
                Leg(1, _home, _away, new Score(1, 1), shootout: new PenaltyShootoutScore(4, 3)),
                Leg(2, _away, _home, new Score(0, 0))));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeInvalid);
    }

    [Fact]
    public void Resolve_rejects_wrong_leg_cardinality()
    {
        var act = () => FixtureOutcomeResolver.Resolve(TwoLeg(), OneLeg(new Score(1, 0)));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeInvalid);
    }

    [Fact]
    public void Resolve_rejects_missing_leg_index()
    {
        var act = () => FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(1, 0)),
                Leg(3, _away, _home, new Score(0, 0))));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeInvalid);
    }

    [Fact]
    public void Resolve_rejects_more_than_two_entries()
    {
        var third = EntryId.New();
        var act = () => FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(1, 0)),
                Leg(2, _away, third, new Score(0, 0))));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeInvalid);
    }

    [Fact]
    public void Resolve_rejects_null_arguments()
    {
        ((Action)(() => FixtureOutcomeResolver.Resolve(null!, OneLeg(new Score(1, 0)))))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => FixtureOutcomeResolver.Resolve(SingleLeg(), null!)))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Leg_snapshot_carries_extra_time_played()
    {
        typeof(FixtureLegSnapshot).GetProperty("ExtraTimePlayed").Should().NotBeNull();
        typeof(FixtureConfrontationSnapshot).GetProperty("Legs").Should().NotBeNull();
        typeof(FixtureLegSnapshot).GetProperty("ResultType").Should().NotBeNull();
    }

    [Theory]
    [InlineData(ResultType.Forfeit)]
    [InlineData(ResultType.WalkOver)]
    public void Resolve_two_leg_forfeit_on_return_leg_loses_the_tie_despite_aggregate_lead(ResultType resultType)
    {
        // Home wins leg 1 5-0, then forfeits leg 2 0-3. Aggregate 5-3 must not keep the forfeiting side in.
        var outcome = FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(5, 0)),
                Leg(2, _away, _home, new Score(3, 0), resultType: resultType)));

        outcome.WinnerEntryId.Should().Be(_away);
        outcome.LoserEntryId.Should().Be(_home);
    }

    [Theory]
    [InlineData(ResultType.Forfeit)]
    [InlineData(ResultType.WalkOver)]
    public void Resolve_two_leg_forfeit_on_return_leg_decides_when_aggregate_is_level(ResultType resultType)
    {
        var outcome = FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(3, 0)),
                Leg(2, _away, _home, new Score(3, 0), resultType: resultType)));

        outcome.WinnerEntryId.Should().Be(_away);
        outcome.LoserEntryId.Should().Be(_home);
    }

    [Theory]
    [InlineData(ResultType.Forfeit)]
    [InlineData(ResultType.WalkOver)]
    public void Resolve_two_leg_forfeit_on_first_leg_with_cancelled_return_awards_opponent(ResultType resultType)
    {
        var outcome = FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(0, 3), resultType: resultType),
                CancelledLeg(2, _away, _home)));

        outcome.WinnerEntryId.Should().Be(_away);
        outcome.LoserEntryId.Should().Be(_home);
    }

    [Theory]
    [InlineData(MatchStatus.Scheduled)]
    [InlineData(MatchStatus.Postponed)]
    public void Resolve_two_leg_forfeit_on_first_leg_stays_unfinished_while_return_is_open(MatchStatus returnStatus)
    {
        var act = () => FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(0, 3), resultType: ResultType.Forfeit),
                OpenLeg(2, _away, _home, returnStatus)));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeNotFinished);
    }

    [Fact]
    public void Resolve_two_leg_administrative_return_does_not_lose_the_tie()
    {
        var outcome = FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(5, 0)),
                Leg(2, _away, _home, new Score(3, 0), resultType: ResultType.Administrative)));

        outcome.WinnerEntryId.Should().Be(_home);
        outcome.LoserEntryId.Should().Be(_away);
    }

    [Fact]
    public void Resolve_two_leg_double_forfeit_is_undecided()
    {
        var act = () => FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(0, 3), resultType: ResultType.Forfeit),
                Leg(2, _away, _home, new Score(0, 3), resultType: ResultType.Forfeit)));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeUndecided);
    }

    [Fact]
    public void Resolve_two_leg_equal_score_forfeit_is_undecided()
    {
        var act = () => FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(2, 0)),
                Leg(2, _away, _home, new Score(0, 0), resultType: ResultType.Forfeit)));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeUndecided);
    }

    [Fact]
    public void Resolve_single_leg_forfeit_uses_the_unequal_score()
    {
        var outcome = FixtureOutcomeResolver.Resolve(
            SingleLeg(),
            Confrontation(Leg(1, _home, _away, new Score(0, 3), resultType: ResultType.Forfeit)));

        outcome.WinnerEntryId.Should().Be(_away);
        outcome.LoserEntryId.Should().Be(_home);
    }

    [Fact]
    public void Resolve_single_leg_forfeit_by_the_away_side_awards_the_home_side()
    {
        var outcome = FixtureOutcomeResolver.Resolve(
            SingleLeg(),
            Confrontation(Leg(1, _home, _away, new Score(3, 0), resultType: ResultType.Forfeit)));

        outcome.WinnerEntryId.Should().Be(_home);
        outcome.LoserEntryId.Should().Be(_away);
    }

    [Fact]
    public void Resolve_cancelled_return_without_withdrawal_stays_unfinished()
    {
        var act = () => FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            Confrontation(
                Leg(1, _home, _away, new Score(1, 0)),
                CancelledLeg(2, _away, _home)));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeNotFinished);
    }

    private static FixtureLegSnapshot Leg(
        int index,
        EntryId home,
        EntryId away,
        Score score,
        bool extraTimePlayed = false,
        PenaltyShootoutScore? shootout = null,
        ResultType? resultType = null) =>
        new(index, MatchId.New(), home, away, MatchStatus.Finished, score, extraTimePlayed, shootout, resultType);

    private static FixtureLegSnapshot CancelledLeg(int index, EntryId home, EntryId away) =>
        OpenLeg(index, home, away, MatchStatus.Cancelled);

    private static FixtureLegSnapshot OpenLeg(int index, EntryId home, EntryId away, MatchStatus status) =>
        new(index, MatchId.New(), home, away, status, null, false);

    private FixtureConfrontationSnapshot OneLeg(
        Score score,
        bool extraTimePlayed = false,
        PenaltyShootoutScore? shootout = null) =>
        Confrontation(Leg(1, _home, _away, score, extraTimePlayed, shootout));

    private FixtureConfrontationSnapshot Confrontation(params FixtureLegSnapshot[] legs) =>
        new(_fixtureId, legs);
}
