// -----------------------------------------------------------------------
// <copyright file="WithdrawalTieOutcomeTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Competitions;

public sealed class WithdrawalTieOutcomeTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Withdrawal_after_five_nil_first_leg_lets_opponent_win_and_progress()
    {
        var ctx = CreateTwoLegProgressionContext();
        FinishPlayed(ctx.First, 5, 0);

        WithdrawEntry.Execute(ctx.Competition, ctx.Home.Id, [ctx.Stage, ctx.Downstream], [ctx.First, ctx.Second], _clock);

        ctx.Second.Result!.Type.Should().Be(ResultType.Forfeit);
        AssertOpponentWinsAndProgresses(ctx);
    }

    [Fact]
    public void Withdrawal_after_three_nil_first_leg_lets_opponent_win_when_aggregate_is_level()
    {
        var ctx = CreateTwoLegProgressionContext();
        FinishPlayed(ctx.First, 3, 0);

        WithdrawEntry.Execute(ctx.Competition, ctx.Home.Id, [ctx.Stage, ctx.Downstream], [ctx.First, ctx.Second], _clock);

        ctx.Second.Result!.Type.Should().Be(ResultType.Forfeit);
        AssertOpponentWinsAndProgresses(ctx);
    }

    [Theory]
    [InlineData(ResultType.Forfeit)]
    [InlineData(ResultType.WalkOver)]
    public void Isolated_withdrawal_result_on_return_leg_lets_opponent_win(ResultType resultType)
    {
        var ctx = CreateTwoLegProgressionContext();
        FinishPlayed(ctx.First, 5, 0);
        ctx.Second.Finish(new MatchResult(resultType, new Score(3, 0)), _clock);

        AssertOpponentWinsAndProgresses(ctx);
    }

    [Theory]
    [InlineData(ResultType.Forfeit)]
    [InlineData(ResultType.WalkOver)]
    public void Isolated_withdrawal_result_on_first_leg_with_cancelled_return_lets_opponent_win(ResultType resultType)
    {
        var ctx = CreateTwoLegProgressionContext();
        ctx.First.Finish(new MatchResult(resultType, new Score(0, 3)), _clock);
        ctx.Second.Cancel(_clock);

        AssertOpponentWinsAndProgresses(ctx);
    }

    [Fact]
    public void Isolated_forfeit_on_first_leg_stays_unfinished_while_return_is_scheduled()
    {
        var ctx = CreateTwoLegProgressionContext();
        ctx.First.Finish(new MatchResult(ResultType.Forfeit, new Score(0, 3)), _clock);

        var snapshot = FixtureConfrontationSnapshotAssembler.Assemble(ctx.Fixture, Matches(ctx));
        var act = () => FixtureOutcomeResolver.Resolve(TwoLeg(), snapshot);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeNotFinished);
        FixtureConfrontationSnapshotAssembler.AreLegsReadyForResolution(
                ctx.Fixture,
                Slices(ctx))
            .Should().BeFalse();
    }

    [Fact]
    public void Administrative_return_leg_does_not_lose_the_tie()
    {
        var ctx = CreateTwoLegProgressionContext();
        FinishPlayed(ctx.First, 5, 0);
        ctx.Second.Finish(new MatchResult(ResultType.Administrative, new Score(3, 0)), _clock);

        var outcome = Resolve(ctx);
        outcome.WinnerEntryId.Should().Be(ctx.Home.Id);
        outcome.LoserEntryId.Should().Be(ctx.Away.Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Double_withdrawal_order_yields_undecided_nil_nil(bool homeFirst)
    {
        var ctx = CreateTwoLegProgressionContext();
        var order = homeFirst ? new[] { ctx.Home.Id, ctx.Away.Id } : [ctx.Away.Id, ctx.Home.Id];

        WithdrawEntries.Execute(ctx.Competition, order, [ctx.Stage, ctx.Downstream], Matches(ctx), _clock);

        AssertDoubleForfeitUndecided(ctx);
    }

    [Fact]
    public void Sequential_withdrawals_yield_undecided_nil_nil()
    {
        var ctx = CreateTwoLegProgressionContext();

        WithdrawEntry.Execute(ctx.Competition, ctx.Home.Id, [ctx.Stage, ctx.Downstream], Matches(ctx), _clock);
        WithdrawEntry.Execute(ctx.Competition, ctx.Away.Id, [ctx.Stage, ctx.Downstream], Matches(ctx), _clock);

        AssertDoubleForfeitUndecided(ctx);
    }

    [Fact]
    public void Withdrawal_after_played_tie_leaves_the_finished_result_untouched()
    {
        var ctx = CreateTwoLegProgressionContext();
        FinishPlayed(ctx.First, 2, 0);
        FinishPlayed(ctx.Second, 0, 1);

        WithdrawEntry.Execute(ctx.Competition, ctx.Home.Id, [ctx.Stage, ctx.Downstream], Matches(ctx), _clock);

        ctx.First.Result!.Type.Should().Be(ResultType.Played);
        ctx.First.Result.Score.Should().Be(new Score(2, 0));
        ctx.Second.Result!.Type.Should().Be(ResultType.Played);
        ctx.Second.Result.Score.Should().Be(new Score(0, 1));
        Resolve(ctx).WinnerEntryId.Should().Be(ctx.Home.Id);
    }

    [Fact]
    public void Read_and_write_paths_agree_that_forfeit_decides_a_level_aggregate()
    {
        var ctx = CreateTwoLegProgressionContext();
        FinishPlayed(ctx.First, 3, 0);
        ctx.Second.Finish(new MatchResult(ResultType.Forfeit, new Score(3, 0)), _clock);

        var outcome = Resolve(ctx);
        outcome.WinnerEntryId.Should().Be(ctx.Away.Id);

        ApplyProgressionOutcome.Execute(
            ctx.Stage,
            ctx.Fixture.Id,
            Matches(ctx),
            [ctx.Stage, ctx.Downstream],
            _clock);
        ctx.Downstream.FindSlot("SF1-A")!.EntryId.Should().Be(ctx.Away.Id);

        FixtureConfrontationSnapshotAssembler.AreLegsReadyForResolution(ctx.Fixture, Slices(ctx))
            .Should().BeTrue();

        var detail = MatchReadAssembler.AssembleDetail(
            ctx.Second,
            ctx.Competition,
            ctx.Stage,
            null,
            Matches(ctx));
        detail.Confrontation!.Legs[1].Score.Should().Be(new MatchScoreDto(3, 0));
        detail.Confrontation.Aggregate!.Tie!.LevelAtAggregate.Should().BeFalse();
    }

    private static FixtureOutcome Resolve(TwoLegContext ctx) =>
        FixtureOutcomeResolver.Resolve(
            TwoLeg(),
            FixtureConfrontationSnapshotAssembler.Assemble(ctx.Fixture, Matches(ctx)));

    private static TieFormat TwoLeg() => new(TieFormat.TwoLegs, true);

    private static Match[] Matches(TwoLegContext ctx) => [ctx.First, ctx.Second];

    private static MatchAttentionSlice[] Slices(TwoLegContext ctx) =>
        [MatchAttentionSlice.FromMatch(ctx.First), MatchAttentionSlice.FromMatch(ctx.Second)];

    private static void AssertDoubleForfeitUndecided(TwoLegContext ctx)
    {
        foreach (var match in Matches(ctx))
        {
            match.Result!.Type.Should().Be(ResultType.Forfeit);
            match.Result!.Score.Should().Be(new Score(0, 0));
        }

        var act = () => Resolve(ctx);
        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeUndecided);
    }

    private void AssertOpponentWinsAndProgresses(TwoLegContext ctx)
    {
        var outcome = Resolve(ctx);
        outcome.WinnerEntryId.Should().Be(ctx.Away.Id);
        outcome.LoserEntryId.Should().Be(ctx.Home.Id);

        ApplyProgressionOutcome.Execute(
            ctx.Stage,
            ctx.Fixture.Id,
            Matches(ctx),
            [ctx.Stage, ctx.Downstream],
            _clock);
        ctx.Downstream.FindSlot("SF1-A")!.EntryId.Should().Be(ctx.Away.Id);
        FixtureConfrontationSnapshotAssembler.AreLegsReadyForResolution(ctx.Fixture, Slices(ctx))
            .Should().BeTrue();
    }

    private void FinishPlayed(Match match, int homeGoals, int awayGoals) =>
        match.Finish(new MatchResult(ResultType.Played, new Score(homeGoals, awayGoals)), _clock);

    private TwoLegContext CreateTwoLegProgressionContext()
    {
        var competition = CreateCompetition.Execute("Withdrawal tie", _clock);
        var home = AddEntry.Execute(competition, "Home", _clock);
        var away = AddEntry.Execute(competition, "Away", _clock);
        var stage = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        var downstream = Stage.Create(competition.Id, new StageName("SF"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        competition.AddStage(downstream.Id, _clock);
        stage.AddRound("R1", TwoLeg(), _clock);
        downstream.AddRound("Next", _clock);
        downstream.AddSlot("SF1-A");
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock, "KO-A", "KO-B", "P1");
        var first = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        var second = Match.Create(competition.Id, stage.Id, away.Id, home.Id, _clock);
        stage.AttachMatch(fixture.Id, first.Id, 1, _clock);
        stage.AttachMatch(fixture.Id, second.Id, 2, _clock);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath(
                    fixture.BracketPairKey!,
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [stage, downstream]);
        competition.Prepare(_clock);
        competition.Start(_clock);
        return new TwoLegContext(competition, stage, downstream, fixture, home, away, first, second);
    }

    private sealed record TwoLegContext(
        Competition Competition,
        Stage Stage,
        Stage Downstream,
        Fixture Fixture,
        CompetitionEntry Home,
        CompetitionEntry Away,
        Match First,
        Match Second);
}
