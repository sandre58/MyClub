// -----------------------------------------------------------------------
// <copyright file="ResolveFinalRankingsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class ResolveFinalRankingsTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 29, 12, 0, 0, TimeSpan.Zero));

    private static string PathKey(Fixture fixture) =>
        fixture.BracketPairKey ?? throw new InvalidOperationException("missing BracketPairKey");

    [Fact]
    public void Execute_final_fixture_awards_ranks_1_and_2()
    {
        var (stage, _, winner, loser, match) = CreateAwardStage(
            1,
            2,
            2,
            0);

        var results = ResolveFinalRankings.Execute(
            [stage],
            new Dictionary<StageId, IReadOnlyList<Match>> { [stage.Id] = [match] });

        results.Should().HaveCount(2);
        results[0].Should().Be(new FinalRankingInstruction(1, winner));
        results[1].Should().Be(new FinalRankingInstruction(2, loser));
    }

    [Fact]
    public void Execute_skips_undecided_fixture_leaving_partial_ranks()
    {
        var competitionId = CompetitionId.New();
        var stage = Stage.Create(competitionId, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        var round = stage.AddRound("Finals", _clock);
        stage.AddSlot("F-A");
        stage.AddSlot("F-B");
        stage.AddSlot("B-A");
        stage.AddSlot("B-B");
        stage.ReplaceBracketPairs(
        [
            new BracketPair("P1", "F-A", "F-B"),
            new BracketPair("P2", "B-A", "B-B")
        ]);
        var final = stage.AddFixture(round.Id, _clock, "F-A", "F-B", "P1");
        var bronze = stage.AddFixture(round.Id, _clock, "B-A", "B-B", "P2");

        var home = EntryId.New();
        var away = EntryId.New();
        var finalMatch = Match.Create(competitionId, stage.Id, home, away, _clock);
        finalMatch.Start(_clock);
        finalMatch.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        stage.AttachMatch(final.Id, finalMatch.Id, 1, _clock);

        // Bronze fixture has award rules but no finished match → ranks 3/4 absent.
        stage.ReplaceFinalRankingRules(
            new FinalRankingRules(
            [
                new FinalRankingPath(PathKey(final), ProgressionOutcome.Winner, 1),
                new FinalRankingPath(PathKey(final), ProgressionOutcome.Loser, 2),
                new FinalRankingPath(PathKey(bronze), ProgressionOutcome.Winner, 3),
                new FinalRankingPath(PathKey(bronze), ProgressionOutcome.Loser, 4)
            ]),
            _clock);

        var results = ResolveFinalRankings.Execute(
            [stage],
            new Dictionary<StageId, IReadOnlyList<Match>> { [stage.Id] = [finalMatch] });

        results.Should().HaveCount(2);
        results.Select(r => r.Rank).Should().Equal(1, 2);
        results.Should().NotContain(r => r.Rank == 3 || r.Rank == 4);
    }

    [Fact]
    public void Execute_returns_empty_when_no_placement_rules()
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        stage.AddRound("Final", _clock);

        ResolveFinalRankings.Execute(
            [stage],
            new Dictionary<StageId, IReadOnlyList<Match>>()).Should().BeEmpty();
    }

    [Fact]
    public void ExecuteForFixture_two_leg_forfeit_with_cancelled_return_awards_opponent()
    {
        var competitionId = CompetitionId.New();
        var stage = Stage.Create(competitionId, new StageName("Final"), SampleRegulations.Standard(), _clock);
        var round = stage.AddRound("Final", new TieFormat(TieFormat.TwoLegs, true), _clock);
        stage.AddSlot("F-A");
        stage.AddSlot("F-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "F-A", "F-B")]);
        var fixture = stage.AddFixture(round.Id, _clock, "F-A", "F-B", "P1");
        var home = EntryId.New();
        var away = EntryId.New();
        var first = Match.Create(competitionId, stage.Id, home, away, _clock);
        var second = Match.Create(competitionId, stage.Id, away, home, _clock);
        first.Finish(new MatchResult(ResultType.Forfeit, new Score(0, 3)), _clock);
        second.Cancel(_clock);
        stage.AttachMatch(fixture.Id, first.Id, 1, _clock);
        stage.AttachMatch(fixture.Id, second.Id, 2, _clock);
        stage.ReplaceFinalRankingRules(
            new FinalRankingRules(
            [
                new FinalRankingPath(PathKey(fixture), ProgressionOutcome.Winner, 1),
                new FinalRankingPath(PathKey(fixture), ProgressionOutcome.Loser, 2)
            ]),
            _clock);

        var results = ResolveFinalRankingsTestSupport.ExecuteForFixture(stage, fixture.Id, [first, second]);

        results.Should().ContainSingle(r => r.Rank == 1 && r.EntryId.Equals(away));
        results.Should().ContainSingle(r => r.Rank == 2 && r.EntryId.Equals(home));
    }

    [Fact]
    public void ExecuteForFixture_is_pure_no_slot_mutation()
    {
        var (stage, fixtureId, winner, _, match) = CreateAwardStage(1, 2, 3, 1);
        stage.AddSlot("Unused");

        var results = ResolveFinalRankingsTestSupport.ExecuteForFixture(stage, fixtureId, [match]);

        results.Should().ContainSingle(r => r.Rank == 1 && r.EntryId.Equals(winner));
        stage.FindSlot("Unused")!.EntryId.Should().BeNull();
    }

    private (Stage Stage, FixtureId FixtureId, EntryId Winner, EntryId Loser, Match Match) CreateAwardStage(
        int winnerRank,
        int loserRank,
        int homeGoals,
        int awayGoals)
    {
        var competitionId = CompetitionId.New();
        var stage = Stage.Create(competitionId, new StageName("Final"), SampleRegulations.Standard(), _clock);
        var round = stage.AddRound("Final", _clock);
        stage.AddSlot("F-A");
        stage.AddSlot("F-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "F-A", "F-B")]);
        var fixture = stage.AddFixture(round.Id, _clock, "F-A", "F-B", "P1");
        var home = EntryId.New();
        var away = EntryId.New();
        var match = Match.Create(competitionId, stage.Id, home, away, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(homeGoals, awayGoals)), _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        stage.ReplaceFinalRankingRules(
            new FinalRankingRules(
            [
                new FinalRankingPath(PathKey(fixture), ProgressionOutcome.Winner, winnerRank),
                new FinalRankingPath(PathKey(fixture), ProgressionOutcome.Loser, loserRank)
            ]),
            _clock);

        var winner = homeGoals > awayGoals ? home : away;
        var loser = homeGoals > awayGoals ? away : home;
        return (stage, fixture.Id, winner, loser, match);
    }
}
