// -----------------------------------------------------------------------
// <copyright file="CompetitionOutcomePublicationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;
using MyClub.PlayUp.TestKit;
using Xunit;
using Match = MyClub.PlayUp.Domain.Matches.Match;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class CompetitionOutcomePublicationTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Championship_all_draws_publish_no_outcome()
    {
        var league = PlayedChampionship(4, Draw);

        CompleteNormally(league);

        Assemble(league).CompetitionOutcome.Should().BeNull();
        AssertUniqueStandingPositions(league);
    }

    [Fact]
    public void Championship_only_double_forfeits_publish_no_outcome()
    {
        var league = PlayedChampionship(4, DoubleForfeit);

        CompleteNormally(league);
        Assemble(league).CompetitionOutcome.Should().BeNull();

        var administrative = PlayedChampionship(4, DoubleForfeit);
        Complete(administrative, CompletionMode.Administrative);
        Assemble(administrative).CompetitionOutcome.Should().BeNull();
    }

    [Theory]
    [InlineData("Championship")]
    [InlineData("Swiss")]
    [InlineData("Cup")]
    [InlineData("CupBronze")]
    public void Administrative_completion_and_archive_publish_no_outcome(string format)
    {
        var situation = format switch
        {
            "Swiss" => PlayedSwiss(4, 2, HomeWin),
            "Cup" => PlayedCup(thirdPlace: false),
            "CupBronze" => PlayedCup(thirdPlace: true),
            _ => RankedChampionship()
        };

        Complete(situation, CompletionMode.Administrative);
        Assemble(situation).CompetitionOutcome.Should().BeNull();

        ArchiveCompetition.Execute(situation.Competition, _clock);
        Assemble(situation).CompetitionOutcome.Should().BeNull();
    }

    [Fact]
    public void Abandoned_championship_publishes_no_outcome()
    {
        var league = RankedChampionship();

        Complete(league, CompletionMode.Abandoned);

        Assemble(league).CompetitionOutcome.Should().BeNull();
    }

    [Theory]
    [InlineData(ResultType.Forfeit)]
    [InlineData(ResultType.WalkOver)]
    [InlineData(ResultType.Administrative)]
    public void Championship_without_a_played_match_publishes_no_outcome(ResultType resultType)
    {
        var league = PlayedChampionship(4, match => Finish(match, resultType, new Score(3, 0)));

        CompleteNormally(league);

        Assemble(league).CompetitionOutcome.Should().BeNull();
    }

    [Fact]
    public void Championship_with_one_played_match_and_the_rest_forfeits_publishes_a_podium()
    {
        var league = OpenChampionship(4);
        var first = true;
        foreach (var match in league.Matches)
        {
            if (first)
            {
                Finish(match, ResultType.Played, LowerIndexWins(match, Names(league)));
                first = false;
                continue;
            }

            Finish(match, ResultType.Forfeit, new Score(3, 0));
        }

        CompleteNormally(league);

        var outcome = Assemble(league).CompetitionOutcome;
        outcome.Should().NotBeNull();
        outcome!.Presentation.Should().Be(OverviewAssembler.OutcomePresentationPodium);
        outcome.Places.Should().Contain(place => place.Rank == 1);
    }

    [Fact]
    public void Championship_withdrawn_leader_moves_the_next_team_up()
    {
        var league = RankedChampionship();
        var leader = StandingLeader(league);

        WithdrawEntry.Execute(league.Competition, leader, league.Stages, league.Matches, _clock);
        CompleteNormally(league);

        var view = Assemble(league);
        view.CompetitionOutcome.Should().NotBeNull();
        view.CompetitionOutcome!.Places.Should().NotContain(place => place.EntryId == leader.Value);
        view.CompetitionOutcome.Places[0].Rank.Should().Be(1);
        view.CompetitionOutcome.Places.Select(place => place.Rank)
            .Should().Equal(Enumerable.Range(1, view.CompetitionOutcome.Places.Count));
        view.OperationalFocus.StandingCompact!.Tables[0].Rows.Should().Contain(row => row.EntryId == leader.Value);
        AssertUniqueStandingPositions(league);
    }

    [Fact]
    public void Championship_withdrawn_second_promotes_the_following_teams()
    {
        var league = RankedChampionship();
        var standing = ConsultationOrder(league);
        var second = standing[1];
        var third = standing[2];
        var fourth = standing[3];

        WithdrawEntry.Execute(league.Competition, second, league.Stages, league.Matches, _clock);
        CompleteNormally(league);

        var places = Assemble(league).CompetitionOutcome!.Places;
        places.Select(place => place.EntryId).Should().Equal(
            standing[0].Value,
            third.Value,
            fourth.Value);
        places.Select(place => place.Rank).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void Championship_withdrawn_third_promotes_the_fourth()
    {
        var league = RankedChampionship();
        var standing = ConsultationOrder(league);

        WithdrawEntry.Execute(league.Competition, standing[2], league.Stages, league.Matches, _clock);
        CompleteNormally(league);

        var view = Assemble(league);
        view.CompetitionOutcome!.Places.Select(place => place.EntryId)
            .Should().Equal(standing[0].Value, standing[1].Value, standing[3].Value);
        view.CompetitionOutcome.Places.Select(place => place.Rank).Should().Equal(1, 2, 3);
        view.OperationalFocus.StandingCompact!.Tables[0].Rows.Should().Contain(row => row.EntryId == standing[2].Value);
    }

    [Fact]
    public void Championship_all_teams_withdrawn_publish_no_outcome()
    {
        var league = RankedChampionship();
        foreach (var entry in league.Competition.Entries.ToArray())
        {
            WithdrawEntry.Execute(league.Competition, entry.Id, league.Stages, league.Matches, _clock);
        }

        Complete(league, CompletionMode.Administrative);
        Assemble(league).CompetitionOutcome.Should().BeNull();

        var remaining = RankedChampionship();
        foreach (var entry in remaining.Competition.Entries.ToArray())
        {
            WithdrawEntry.Execute(remaining.Competition, entry.Id, remaining.Stages, remaining.Matches, _clock);
        }

        CompleteNormally(remaining);
        Assemble(remaining).CompetitionOutcome.Should().BeNull();
    }

    [Fact]
    public void Championship_one_eligible_team_publishes_a_winner()
    {
        var league = RankedChampionship();
        var remaining = league.Competition.Entries[0].Id;
        foreach (var entry in league.Competition.Entries.Where(item => item.Id != remaining).ToArray())
        {
            WithdrawEntry.Execute(league.Competition, entry.Id, league.Stages, league.Matches, _clock);
        }

        CompleteNormally(league);

        var outcome = Assemble(league).CompetitionOutcome;
        outcome.Should().NotBeNull();
        outcome!.Presentation.Should().Be(OverviewAssembler.OutcomePresentationWinner);
        outcome.Places.Should().ContainSingle()
            .Which.Should().Be(new FinalRankingDto(1, remaining.Value, league.Competition.GetEntry(remaining).DisplayName));
    }

    [Fact]
    public void Championship_complete_tie_for_first_publishes_no_outcome()
    {
        var league = PlayedChampionship(4, Draw);

        CompleteNormally(league);

        Assemble(league).CompetitionOutcome.Should().BeNull();
        AssertUniqueStandingPositions(league);
    }

    [Fact]
    public void Championship_unique_leader_and_tie_for_second_publishes_the_winner_only()
    {
        var league = ChampionshipWithScores(TieForSecond);

        CompleteNormally(league);

        var outcome = Assemble(league).CompetitionOutcome;
        outcome.Should().NotBeNull();
        outcome!.Presentation.Should().Be(OverviewAssembler.OutcomePresentationWinner);
        outcome.Places.Should().ContainSingle();
        outcome.Places[0].Rank.Should().Be(1);
        outcome.Places[0].DisplayName.Should().Be("T0");
    }

    [Fact]
    public void Championship_tie_between_third_and_fourth_publishes_the_first_two_places()
    {
        var league = ChampionshipWithScores(TieForThirdAndFourth);

        CompleteNormally(league);

        var outcome = Assemble(league).CompetitionOutcome;
        outcome.Should().NotBeNull();
        outcome!.Presentation.Should().Be(OverviewAssembler.OutcomePresentationPodium);
        outcome.Places.Select(place => place.Rank).Should().Equal(1, 2);
        outcome.Places.Select(place => place.DisplayName).Should().Equal("T0", "T1");
    }

    [Fact]
    public void Swiss_all_draws_administrative_withdrawal_and_tie_follow_the_championship_rules()
    {
        var draws = PlayedSwiss(4, 2, Draw);
        CompleteNormally(draws);
        Assemble(draws).CompetitionOutcome.Should().BeNull();

        var administrative = PlayedSwiss(4, 2, HomeWin);
        Complete(administrative, CompletionMode.Administrative);
        Assemble(administrative).CompetitionOutcome.Should().BeNull();

        var withdrawn = PlayedSwiss(4, 3, LowerIndexSwissWin);
        var leader = StandingLeader(withdrawn);
        WithdrawEntry.Execute(withdrawn.Competition, leader, withdrawn.Stages, withdrawn.Matches, _clock);
        CompleteNormally(withdrawn);
        var withdrawnOutcome = Assemble(withdrawn).CompetitionOutcome;
        withdrawnOutcome.Should().NotBeNull();
        withdrawnOutcome!.Places.Should().NotContain(place => place.EntryId == leader.Value);
        withdrawnOutcome.Places[0].Rank.Should().Be(1);

        var tied = PlayedSwiss(4, 2, Draw);
        CompleteNormally(tied);
        Assemble(tied).CompetitionOutcome.Should().BeNull();
    }

    [Fact]
    public void Swiss_bye_does_not_count_as_a_played_match()
    {
        var swiss = PlayedSwiss(3, 2, match => Finish(match, ResultType.Forfeit, new Score(3, 0)));

        swiss.Stages[0].SwissByeHistory.Should().NotBeEmpty();
        CompleteNormally(swiss);

        Assemble(swiss).CompetitionOutcome.Should().BeNull();
    }

    [Fact]
    public void Cup_withdrawn_places_keep_awarded_ranks()
    {
        AssertCupWithdrawal(thirdPlace: true, rank: 2, [1, 3, 4], OverviewAssembler.OutcomePresentationPodium);
        AssertCupWithdrawal(thirdPlace: true, rank: 3, [1, 2, 4], OverviewAssembler.OutcomePresentationPodium);
        AssertCupWithdrawal(thirdPlace: true, rank: 4, [1, 2, 3], OverviewAssembler.OutcomePresentationPodium);
        AssertCupWithdrawal(thirdPlace: false, rank: 2, [1], OverviewAssembler.OutcomePresentationWinner);

        var both = PlayedCup(thirdPlace: true);
        var places = AwardPlaces(both);
        WithdrawEntry.Execute(both.Competition, new EntryId(places[1].EntryId), both.Stages, both.Matches, _clock);
        WithdrawEntry.Execute(both.Competition, new EntryId(places[2].EntryId), both.Stages, both.Matches, _clock);
        CompleteNormally(both);
        var remaining = Assemble(both).CompetitionOutcome;
        remaining.Should().NotBeNull();
        remaining!.Presentation.Should().Be(OverviewAssembler.OutcomePresentationWinner);
        remaining.Places.Select(place => place.Rank).Should().Equal(1, 4);
    }

    [Fact]
    public void Cup_withdrawn_winner_or_administrative_completion_publish_no_outcome()
    {
        foreach (var thirdPlace in new[] { false, true })
        {
            var cup = PlayedCup(thirdPlace);
            var winner = AwardPlaces(cup)[0];
            WithdrawEntry.Execute(cup.Competition, new EntryId(winner.EntryId), cup.Stages, cup.Matches, _clock);
            CompleteNormally(cup);
            Assemble(cup).CompetitionOutcome.Should().BeNull();
        }

        var administrative = PlayedCup(thirdPlace: true);
        Complete(administrative, CompletionMode.Administrative);
        Assemble(administrative).CompetitionOutcome.Should().BeNull();
    }

    [Fact]
    public void Cup_without_a_played_match_publishes_no_outcome_and_a_forfeit_final_keeps_the_result()
    {
        var forfeits = PlayedCup(thirdPlace: true, resultType: ResultType.Forfeit);
        CompleteNormally(forfeits);
        Assemble(forfeits).CompetitionOutcome.Should().BeNull();

        var mixed = PlayedCup(thirdPlace: true, finalForfeit: true);
        var runnerUp = AwardPlaces(mixed)[1];
        WithdrawEntry.Execute(mixed.Competition, new EntryId(runnerUp.EntryId), mixed.Stages, mixed.Matches, _clock);
        CompleteNormally(mixed);

        var outcome = Assemble(mixed).CompetitionOutcome;
        outcome.Should().NotBeNull();
        outcome!.Presentation.Should().Be(OverviewAssembler.OutcomePresentationPodium);
        outcome.Places.Select(place => place.Rank).Should().Equal(1, 3, 4);
        outcome.Places.Should().NotContain(place => place.EntryId == runnerUp.EntryId);
    }

    [Fact]
    public void Groups_only_and_groups_then_championship_publish_no_outcome()
    {
        var groups = PlayedGroups();
        CompleteNormally(groups);
        Assemble(groups).CompetitionOutcome.Should().BeNull();

        var combined = PlayedGroupsThenChampionship();
        CompleteNormally(combined);
        Assemble(combined).CompetitionOutcome.Should().BeNull();
    }

    [Theory]
    [InlineData(HeadToHeadMode.SinglePass)]
    [InlineData(HeadToHeadMode.Recursive)]
    public void Head_to_head_keeps_the_winner_when_points_goal_difference_and_goals_are_level(HeadToHeadMode mode)
    {
        var league = ChampionshipWithScores(HeadToHeadSeparates, HeadToHeadRules(mode), teamCount: 3);

        CompleteNormally(league);

        var outcome = Assemble(league).CompetitionOutcome;
        outcome.Should().NotBeNull();
        outcome!.Places[0].DisplayName.Should().Be("T2");
        outcome.Places.Select(place => place.DisplayName).Should().Equal("T2", "T0", "T1");
        PhaseStandings.From(
                league.Competition,
                league.Stages[0],
                league.Matches,
                new Dictionary<StageId, StageStandingPenalties>())
            .Overall()
            .CompleteTies.Should().BeEmpty();
    }

    [Fact]
    public void Points_only_rules_hide_a_tie_that_default_criteria_separate()
    {
        var pointsOnly = ChampionshipWithScores(
            HeadToHeadSeparates,
            new StandingRules(new PointsPolicy(3, 1, 0), [RankingCriterion.Points]),
            teamCount: 3);
        CompleteNormally(pointsOnly);
        Assemble(pointsOnly).CompetitionOutcome.Should().BeNull();

        var defaults = ChampionshipWithScores(HeadToHeadSeparates, teamCount: 3);
        CompleteNormally(defaults);
        Assemble(defaults).CompetitionOutcome.Should().NotBeNull();
        Assemble(defaults).CompetitionOutcome!.Presentation.Should().Be(OverviewAssembler.OutcomePresentationPodium);
    }

    [Fact]
    public void Withdrawal_is_applied_before_complete_ties()
    {
        var tiedLeaders = ChampionshipWithScores(TiedLeadersThenThird);
        var leaderOrder = ConsultationOrder(tiedLeaders);
        WithdrawEntry.Execute(
            tiedLeaders.Competition,
            leaderOrder[0],
            tiedLeaders.Stages,
            tiedLeaders.Matches,
            _clock);
        CompleteNormally(tiedLeaders);
        var afterLeader = Assemble(tiedLeaders).CompetitionOutcome;
        afterLeader.Should().NotBeNull();
        afterLeader!.Places[0].EntryId.Should().Be(leaderOrder[1].Value);
        afterLeader.Places[0].Rank.Should().Be(1);

        var leaderThenTie = ChampionshipWithScores(LeaderThenTiedRest);
        var order = ConsultationOrder(leaderThenTie);
        WithdrawEntry.Execute(leaderThenTie.Competition, order[0], leaderThenTie.Stages, leaderThenTie.Matches, _clock);
        CompleteNormally(leaderThenTie);
        Assemble(leaderThenTie).CompetitionOutcome.Should().BeNull();

        var threeTied = PlayedChampionship(3, Draw);
        var tiedOrder = ConsultationOrder(threeTied);
        WithdrawEntry.Execute(threeTied.Competition, tiedOrder[0], threeTied.Stages, threeTied.Matches, _clock);
        CompleteNormally(threeTied);
        Assemble(threeTied).CompetitionOutcome.Should().BeNull();
    }

    [Fact]
    public void Withdrawal_does_not_recalculate_head_to_head()
    {
        var league = ChampionshipWithScores(
            HeadToHeadCycle,
            HeadToHeadRules(HeadToHeadMode.Recursive),
            teamCount: 3);
        var order = ConsultationOrder(league);
        WithdrawEntry.Execute(league.Competition, order[2], league.Stages, league.Matches, _clock);
        CompleteNormally(league);

        Assemble(league).CompetitionOutcome.Should().BeNull();
        PhaseStandings.From(
                league.Competition,
                league.Stages[0],
                league.Matches,
                new Dictionary<StageId, StageStandingPenalties>())
            .Overall()
            .CompleteTies.Should().ContainSingle()
            .Which.Should().HaveCount(3);
        AssertUniqueStandingPositions(league);
    }

    [Fact]
    public void Active_team_that_lost_a_recorded_forfeit_stays_on_the_podium()
    {
        var league = OpenChampionship(4);
        var names = Names(league);
        foreach (var match in league.Matches.SkipLast(1))
        {
            Finish(match, ResultType.Played, LowerIndexWins(match, names));
        }

        var last = league.Matches[^1];
        Finish(last, ResultType.Forfeit, new Score(3, 0));
        CompleteNormally(league);

        var view = Assemble(league);
        var loser = last.HomeEntryId!.Value;
        if (last.Result!.Score.HomeGoals > last.Result.Score.AwayGoals)
        {
            loser = last.AwayEntryId!.Value;
        }

        league.Competition.GetEntry(loser).Status.Should().Be(EntryStatus.Active);
        view.CompetitionOutcome.Should().NotBeNull();
        view.CompetitionOutcome!.Places.Should().Contain(place => place.EntryId == loser.Value);
    }

    [Fact]
    public void Outcome_uses_cached_ties_of_the_reference_phase()
    {
        var two = TwoChampionships();
        two.Stages[0].Complete(_clock);
        two.Stages[1].Complete(_clock);
        two.Competition.Complete(CompletionMode.Normal, _clock);
        var matchesByStage = MatchesByStage(two);
        var penalties = new Dictionary<StageId, StageStandingPenalties>();

        using (var scope = ReadScope.Open())
        {
            PhaseStandings.From(two.Competition, two.Stages[0], two.Matches.Where(match => match.StageId == two.Stages[0].Id).ToArray(), penalties)
                .Overall();
            var view = OverviewAssembler.Assemble(
                two.Competition,
                two.Stages,
                two.Stages.DrawsByStage(),
                matchesByStage,
                new Dictionary<StageId, StageSchedule>(),
                penalties);
            view.CompetitionOutcome.Should().NotBeNull();
            view.CompetitionOutcome!.Places.Should().OnlyContain(place => place.DisplayName.StartsWith("P1", StringComparison.Ordinal));
        }

        using (var scope = ReadScope.Open())
        {
            var view = OverviewAssembler.Assemble(
                two.Competition,
                two.Stages,
                two.Stages.DrawsByStage(),
                matchesByStage,
                new Dictionary<StageId, StageSchedule>(),
                penalties);
            PhaseStandings.From(two.Competition, two.Stages[0], two.Matches.Where(match => match.StageId == two.Stages[0].Id).ToArray(), penalties)
                .Overall();
            view.CompetitionOutcome.Should().NotBeNull();
            view.CompetitionOutcome!.Places.Should().OnlyContain(place => place.DisplayName.StartsWith("P1", StringComparison.Ordinal));
        }
    }

    private static void Draw(Match match) => Finish(match, ResultType.Played, new Score(0, 0));

    private static void HomeWin(Match match) => Finish(match, ResultType.Played, new Score(1, 0));

    private static void LowerIndexSwissWin(Match match)
    {
        var home = match.HomeEntryId!.Value;
        var away = match.AwayEntryId!.Value;
        Finish(match, ResultType.Played, home.Value.CompareTo(away.Value) < 0 ? new Score(1, 0) : new Score(0, 1));
    }

    private static void DoubleForfeit(Match match) => Finish(match, ResultType.Forfeit, new Score(0, 0));

    private static void Finish(Match match, ResultType type, Score score)
    {
        if (match.Status == MatchStatus.Finished)
        {
            return;
        }

        if (match.Status == MatchStatus.Scheduled)
        {
            match.Start(Clock);
        }

        match.Finish(new MatchResult(type, score), Clock);
    }

    private static readonly FakeClock Clock = new(new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero));

    private static OverviewViewDto Assemble(Situation situation) =>
        OverviewAssembler.Assemble(
            situation.Competition,
            situation.Stages,
            situation.Stages.DrawsByStage(),
            MatchesByStage(situation),
            new Dictionary<StageId, StageSchedule>(),
            new Dictionary<StageId, StageStandingPenalties>());

    private static Dictionary<EntryId, string> Names(Situation situation) =>
        situation.Competition.Entries.ToDictionary(entry => entry.Id, entry => entry.DisplayName);

    private static Dictionary<StageId, IReadOnlyList<Match>> MatchesByStage(Situation situation) =>
        situation.Matches.GroupBy(match => match.StageId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<Match>)[.. group]);

    private static EntryId StandingLeader(Situation situation) => ConsultationOrder(situation)[0];

    private static EntryId[] ConsultationOrder(Situation situation)
    {
        var stage = situation.Stages[0];
        return
        [
            .. PhaseStandings.From(
                    situation.Competition,
                    stage,
                    situation.Matches.Where(match => match.StageId == stage.Id).ToArray(),
                    new Dictionary<StageId, StageStandingPenalties>())
                .Overall()
                .Rows.Select(row => row.EntryId)
        ];
    }

    private static void AssertUniqueStandingPositions(Situation situation)
    {
        var positions = ConsultationOrder(situation)
            .Select((_, index) => index + 1)
            .ToArray();
        positions.Should().Equal(Enumerable.Range(1, positions.Length));
        PhaseStandings.From(
                situation.Competition,
                situation.Stages[0],
                situation.Matches,
                new Dictionary<StageId, StageStandingPenalties>())
            .Overall()
            .Rows.Select(row => row.Position)
            .Should().OnlyHaveUniqueItems();
    }

    private static FinalRankingDto[] AwardPlaces(Situation situation)
    {
        var names = EntryDisplayNames.ToMap(situation.Competition);
        return
        [
            .. ResolveFinalRankings.Execute(situation.Stages, MatchesByStage(situation))
                .Select(instruction => new FinalRankingDto(
                    instruction.Rank,
                    instruction.EntryId.Value,
                    EntryDisplayNames.Resolve(names, instruction.EntryId) ?? instruction.EntryId.Value.ToString()))
        ];
    }

    private static Match MatchOf(Stage stage, List<Match> matches, string pairKey)
    {
        var fixture = stage.FindFixtureByBracketPairKey(pairKey)!;
        return matches.Single(match => fixture.MatchIds.Contains(match.Id));
    }

    private static bool IsFinal(Stage stage, List<Match> matches, Match match)
    {
        var fixture = stage.FindFixtureByBracketPairKey(FinalPairKey(stage))!;
        return fixture.MatchIds.Contains(match.Id);
    }

    private static string FinalPairKey(Stage stage) =>
        stage.BracketPairs.Where(pair => !pair.IsThirdPlace).MaxBy(pair => pair.RoundNumber)!.PairKey;

    private static string[] SemiFinalPairKeys(Stage stage) =>
    [
        .. stage.BracketPairs
            .Where(pair => pair.RoundNumber == 1)
            .Select(pair => pair.PairKey)
    ];

    private static Score LowerIndexWins(Match match, IReadOnlyDictionary<EntryId, string> names)
    {
        var home = IndexOf(names[match.HomeEntryId!.Value]);
        var away = IndexOf(names[match.AwayEntryId!.Value]);
        return home < away ? new Score(1, 0) : new Score(0, 1);
    }

    private static Score TieForSecond(Match match, IReadOnlyDictionary<EntryId, string> names)
    {
        var home = names[match.HomeEntryId!.Value];
        var away = names[match.AwayEntryId!.Value];
        if (home == "T0" || away == "T0")
        {
            return home == "T0" ? new Score(1, 0) : new Score(0, 1);
        }

        return new Score(0, 0);
    }

    private static Score TieForThirdAndFourth(Match match, IReadOnlyDictionary<EntryId, string> names)
    {
        var home = names[match.HomeEntryId!.Value];
        var away = names[match.AwayEntryId!.Value];
        if (home == "T0" || away == "T0")
        {
            return home == "T0" ? new Score(1, 0) : new Score(0, 1);
        }

        if (home == "T1" || away == "T1")
        {
            return home == "T1" ? new Score(1, 0) : new Score(0, 1);
        }

        return new Score(0, 0);
    }

    private static Score HeadToHeadSeparates(Match match, IReadOnlyDictionary<EntryId, string> names)
    {
        var home = names[match.HomeEntryId!.Value];
        var away = names[match.AwayEntryId!.Value];
        return (home, away) switch
        {
            ("T0", "T1") => new Score(1, 0),
            ("T1", "T0") => new Score(0, 1),
            ("T0", "T2") => new Score(1, 2),
            ("T2", "T0") => new Score(2, 1),
            ("T1", "T2") => new Score(2, 1),
            ("T2", "T1") => new Score(1, 2),
            _ => LowerIndexWins(match, names)
        };
    }

    private static Score HeadToHeadCycle(Match match, IReadOnlyDictionary<EntryId, string> names)
    {
        var home = names[match.HomeEntryId!.Value];
        var away = names[match.AwayEntryId!.Value];
        return (home, away) switch
        {
            ("T0", "T1") => new Score(1, 0),
            ("T1", "T0") => new Score(0, 1),
            ("T1", "T2") => new Score(1, 0),
            ("T2", "T1") => new Score(0, 1),
            ("T2", "T0") => new Score(1, 0),
            ("T0", "T2") => new Score(0, 1),
            _ => LowerIndexWins(match, names)
        };
    }

    private static Score TiedLeadersThenThird(Match match, IReadOnlyDictionary<EntryId, string> names)
    {
        var home = names[match.HomeEntryId!.Value];
        var away = names[match.AwayEntryId!.Value];
        var pair = new HashSet<string> { home, away };
        if (pair.SetEquals(["T0", "T1"]))
        {
            return new Score(0, 0);
        }

        if (home is "T0" or "T1")
        {
            return new Score(1, 0);
        }

        if (away is "T0" or "T1")
        {
            return new Score(0, 1);
        }

        return LowerIndexWins(match, names);
    }

    private static Score LeaderThenTiedRest(Match match, IReadOnlyDictionary<EntryId, string> names)
    {
        var home = names[match.HomeEntryId!.Value];
        var away = names[match.AwayEntryId!.Value];
        if (home == "T0" || away == "T0")
        {
            return home == "T0" ? new Score(1, 0) : new Score(0, 1);
        }

        return new Score(0, 0);
    }

    private static StandingRules HeadToHeadRules(HeadToHeadMode mode) =>
        new(
            new PointsPolicy(3, 1, 0),
            [
                RankingCriterion.Points,
                RankingCriterion.GoalDifference,
                RankingCriterion.GoalsFor,
                RankingCriterion.HeadToHead
            ],
            mode);

    private static int IndexOf(string name) => int.Parse(name[1..], System.Globalization.CultureInfo.InvariantCulture);

    private Situation RankedChampionship() => ChampionshipWithScores(LowerIndexWins);

    private Situation ChampionshipWithScores(
        Func<Match, IReadOnlyDictionary<EntryId, string>, Score> scores,
        StandingRules? rules = null,
        int teamCount = 4)
    {
        var situation = OpenChampionship(teamCount);
        if (rules is not null)
        {
            ReplaceStageStandingRules.Execute(situation.Stages[0], situation.Competition, rules, _clock);
        }

        var names = situation.Competition.Entries.ToDictionary(entry => entry.Id, entry => entry.DisplayName);
        foreach (var match in situation.Matches)
        {
            Finish(match, ResultType.Played, scores(match, names));
        }

        return situation;
    }

    private Situation PlayedChampionship(int teamCount, Action<Match> finish)
    {
        var situation = OpenChampionship(teamCount);
        foreach (var match in situation.Matches)
        {
            finish(match);
        }

        return situation;
    }

    private Situation OpenChampionship(int teamCount)
    {
        var situation = TestCompetition.Create("League", _clock)
            .WithTeams([.. Enumerable.Range(0, teamCount).Select(index => $"T{index}")])
            .WithStructure(StructureIntent.Championship("League"));
        var stage = situation.RequirePrimaryStage();
        stage.ReplaceManualEntries([.. situation.Competition.Entries.Select(entry => entry.Id)], _clock);
        situation.PreparePrimaryStage();
        var created = MaterializeMatches.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            [],
            _clock,
            situation.Stages);
        foreach (var match in created.CreatedMatches)
        {
            situation.TrackMatch(match);
        }

        situation.PrepareCompetition().StartCompetition().StartPrimaryStage();
        return new Situation(situation.Competition, [.. situation.Stages], [.. situation.Matches]);
    }

    private Situation PlayedSwiss(int teamCount, int rounds, Action<Match> finish)
    {
        var competition = CreateCompetition.Execute("Swiss", _clock);
        for (var i = 0; i < teamCount; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(rounds, teamCount), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        stage.Prepare(_clock);
        competition.Prepare(_clock);
        SwissCaseRoundOne.PlaceComposition(stage, [stage], _clock);
        var matches = SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]).ToList();
        competition.Start(_clock);
        stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(matches));
        foreach (var match in matches)
        {
            finish(match);
        }

        while (stage.Matchdays.Count < rounds)
        {
            var next = GenerateNextRound.Execute(
                competition,
                stage,
                matches,
                _clock,
                [stage],
                new Dictionary<StageId, StageStandingPenalties>());
            matches.AddRange(next.CreatedMatches);
            foreach (var match in next.CreatedMatches)
            {
                finish(match);
            }
        }

        return new Situation(competition, [stage], matches);
    }

    private Situation PlayedCup(bool thirdPlace, ResultType resultType = ResultType.Played, bool finalForfeit = false)
    {
        var competition = CreateCompetition.Execute("Cup", _clock);
        var ids = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure
            .Execute(competition, null, StructureIntent.CupTree(2, 2, thirdPlace), _clock, [], TestStageDraws.Empty)
            .Stage;
        ReplaceStageDefaultTieFormat.Execute(
            stage,
            competition,
            new TieFormat(TieFormat.SingleLeg, false, penaltyShootoutRule: new PenaltyShootoutRule()),
            [],
            _clock);
        stage.ReplaceManualEntries(ids, _clock);
        for (var index = 0; index < ids.Length; index++)
        {
            stage.AssignEntryToSlot($"S{index + 1}", ids[index], CompetitionInboundFeeds.For(stage, stage), _clock);
        }

        ApplyCupRanking(stage, thirdPlace);
        stage.Prepare(_clock);
        var created = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        competition.Prepare(_clock);
        competition.Start(_clock);
        stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(created.CreatedMatches));
        var matches = created.CreatedMatches.ToList();
        foreach (var pair in SemiFinalPairKeys(stage))
        {
            Finish(MatchOf(stage, matches, pair), resultType, new Score(1, 0));
        }

        foreach (var pair in SemiFinalPairKeys(stage))
        {
            ApplyProgression(stage, matches, pair);
        }

        var laterKeys = stage.BracketPairs
            .Where(pair => pair.RoundNumber > 1 || pair.IsThirdPlace)
            .Select(pair => pair.PairKey)
            .ToArray();
        var later = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            laterKeys,
            matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        matches.AddRange(later.CreatedMatches);
        foreach (var match in later.CreatedMatches)
        {
            var type = finalForfeit && IsFinal(stage, matches, match) ? ResultType.Forfeit : resultType;
            Finish(match, type, new Score(1, 0));
        }

        return new Situation(competition, [stage], matches);
    }

    private Situation PlayedGroups()
    {
        var situation = TestCompetition.Create("Groups", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Groups(2, 2));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ReplaceManualEntries(entries, _clock);
        stage.AssignEntryToGroup(stage.Groups[0].Id, entries[0]);
        stage.AssignEntryToGroup(stage.Groups[0].Id, entries[1]);
        stage.AssignEntryToGroup(stage.Groups[1].Id, entries[2]);
        stage.AssignEntryToGroup(stage.Groups[1].Id, entries[3]);
        situation.PreparePrimaryStage();
        var created = MaterializeMatches.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            [],
            _clock,
            situation.Stages);
        foreach (var match in created.CreatedMatches)
        {
            situation.TrackMatch(match);
            HomeWin(match);
        }

        situation.PrepareCompetition().StartCompetition().StartPrimaryStage();
        return new Situation(situation.Competition, [.. situation.Stages], [.. situation.Matches]);
    }

    private Situation PlayedGroupsThenChampionship()
    {
        var situation = TestCompetition.Create("Groups then league", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Groups(2, 2, "Groups"));
        var groups = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        groups.ReplaceManualEntries(entries, _clock);
        groups.AssignEntryToGroup(groups.Groups[0].Id, entries[0]);
        groups.AssignEntryToGroup(groups.Groups[0].Id, entries[1]);
        groups.AssignEntryToGroup(groups.Groups[1].Id, entries[2]);
        groups.AssignEntryToGroup(groups.Groups[1].Id, entries[3]);
        var championship = AddCompetitionStage.Execute(
            situation.Competition,
            StructureIntent.Championship("Final"),
            _clock,
            situation.Stages);
        championship.ReplaceManualEntries(entries, _clock);
        situation.PreparePrimaryStage();
        var groupMatches = MaterializeMatches.Execute(
            situation.Competition,
            groups,
            groups.DrawsOf(),
            [],
            _clock,
            situation.Stages);
        foreach (var match in groupMatches.CreatedMatches)
        {
            situation.TrackMatch(match);
            HomeWin(match);
        }

        IReadOnlyList<Stage> stages = [.. situation.Stages, championship];
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(
            situation.Competition,
            championship,
            stages,
            _clock);
        StageLifecycleTestSupport.EnsureReadyForMaterialize(
            situation.Competition,
            championship,
            situation.DrawsByStage,
            stages,
            _clock);
        var finalMatches = MaterializeMatches.Execute(
            situation.Competition,
            championship,
            championship.DrawsOf(),
            [],
            _clock,
            stages);
        foreach (var match in finalMatches.CreatedMatches)
        {
            situation.TrackMatch(match);
            HomeWin(match);
        }

        situation.PrepareCompetition().StartCompetition().StartPrimaryStage();
        championship.Start(_clock, MaterializedParticipantSnapshots.FromMatches(finalMatches.CreatedMatches));
        return new Situation(situation.Competition, stages, [.. situation.Matches]);
    }

    private Situation TwoChampionships()
    {
        var competition = Competition.Create(new CompetitionName("Two leagues"), SampleRegulations.Standard(), _clock);
        var stages = new List<Stage>();
        var matches = new List<Match>();
        for (var phase = 0; phase < 2; phase++)
        {
            var entries = Enumerable.Range(0, 4)
                .Select(index => competition.AddEntry(TeamId.New(), $"P{phase}T{index}", _clock).Id)
                .ToArray();
            var stage = Stage.Create(competition.Id, new StageName($"L{phase}"), SampleRegulations.Standard(), _clock);
            var matchday = stage.AddMatchday(1, _clock);
            stage.ReplaceManualEntries(entries, _clock);
            foreach (var entry in entries)
            {
                stage.AddResolvedPopulationEntry(entry, _clock, ResolutionProvenance.Unverified());
            }

            competition.AddStage(stage.Id, _clock);
            var phaseMatches = new List<Match>();
            var pairIndex = 0;
            for (var i = 0; i < entries.Length; i++)
            {
                for (var j = i + 1; j < entries.Length; j++)
                {
                    var fixture = stage.AddFixture(matchday.Id, _clock);
                    var match = Match.Create(competition.Id, stage.Id, entries[i], entries[j], _clock);
                    match.Start(_clock);
                    var score = phase == 0 ? new Score(0, 0) : new Score(pairIndex + 1, 0);
                    match.Finish(new MatchResult(ResultType.Played, score), _clock);
                    stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
                    phaseMatches.Add(match);
                    matches.Add(match);
                    pairIndex++;
                }
            }

            stage.Prepare(_clock);
            stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(phaseMatches));
            stages.Add(stage);
        }

        competition.Prepare(_clock);
        competition.Start(_clock);
        return new Situation(competition, stages, matches);
    }

    private void CompleteNormally(Situation situation) => Complete(situation, CompletionMode.Normal);

    private void Complete(Situation situation, CompletionMode mode)
    {
        var analysis = CompletionAnalyzer.Analyze(
            situation.Competition,
            situation.Stages,
            situation.Stages.DrawsByStage(),
            MatchesByStage(situation),
            new Dictionary<StageId, StageStandingPenalties>());
        CompleteCompetition.Execute(
            situation.Competition,
            mode,
            analysis,
            _clock,
            situation.Stages,
            MatchesByStage(situation),
            new Dictionary<StageId, StageStandingPenalties>());
    }

    private void AssertCupWithdrawal(bool thirdPlace, int rank, int[] remainingRanks, string presentation)
    {
        var cup = PlayedCup(thirdPlace);
        var withdrawn = AwardPlaces(cup).Single(place => place.Rank == rank);
        WithdrawEntry.Execute(cup.Competition, new EntryId(withdrawn.EntryId), cup.Stages, cup.Matches, _clock);
        CompleteNormally(cup);

        var outcome = Assemble(cup).CompetitionOutcome;
        outcome.Should().NotBeNull();
        outcome!.Presentation.Should().Be(presentation);
        outcome.Places.Select(place => place.Rank).Should().Equal(remainingRanks);
        outcome.Places.Should().NotContain(place => place.EntryId == withdrawn.EntryId);
    }

    private void ApplyCupRanking(Stage stage, bool thirdPlace)
    {
        var final = FinalPairKey(stage);
        var paths = new List<FinalRankingPathSpec>
        {
            new(final, ProgressionOutcome.Winner, 1),
            new(final, ProgressionOutcome.Loser, 2)
        };
        if (thirdPlace)
        {
            var bronze = stage.BracketPairs.Single(pair => pair.IsThirdPlace).PairKey;
            paths.Add(new FinalRankingPathSpec(bronze, ProgressionOutcome.Winner, 3));
            paths.Add(new FinalRankingPathSpec(bronze, ProgressionOutcome.Loser, 4));
        }

        ReplaceStageFinalRankingRules.Execute(stage, paths, _clock);
    }

    private void ApplyProgression(Stage stage, List<Match> matches, string pairKey)
    {
        var fixture = stage.FindFixtureByBracketPairKey(pairKey)!;
        var legs = matches.Where(match => fixture.MatchIds.Contains(match.Id)).ToArray();
        ApplyProgressionOutcome.Execute(stage, fixture.Id, legs, [stage], _clock, matches);
    }

    private sealed record Situation(Competition Competition, IReadOnlyList<Stage> Stages, IReadOnlyList<Match> Matches);
}
