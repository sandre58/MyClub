// -----------------------------------------------------------------------
// <copyright file="MatchConfrontationReadAssemblerTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Matches;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class MatchConfrontationReadAssemblerTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 14, 22, 20, 0, TimeSpan.Zero));

    [Fact]
    public void AssembleDetail_when_sibling_leg_not_provided_returns_null_confrontation()
    {
        var (stage, _, leg1, _, competition) = CreateTwoLegMatches(false);
        Finish(leg1, 2, 0);

        var detail = MatchReadAssembler.AssembleDetail(leg1, competition, stage, null, [leg1]);

        detail.Confrontation.Should().BeNull();
    }

    [Fact]
    public void Championship_matchday_detail_has_no_confrontation_block()
    {
        var competition = Competition.Create(new CompetitionName("League"), SampleRegulations.Standard(), _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        var stage = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        var matchday = stage.AddMatchday(1, _clock);
        var fixture = stage.AddFixture(matchday.Id, _clock);
        var match = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);

        var detail = MatchReadAssembler.AssembleDetail(match, competition, stage, null, [match]);
        detail.Confrontation.Should().BeNull();
    }

    [Fact]
    public void After_first_leg_finished_aggregate_is_first_leg_score_only()
    {
        var (stage, _, leg1, leg2, competition) = CreateTwoLegMatches(false);
        leg1.Start(_clock);
        leg1.Finish(new MatchResult(ResultType.Played, new Score(2, 1)), _clock);

        var detailLeg1 = MatchReadAssembler.AssembleDetail(leg1, competition, stage, null, [leg1, leg2]);
        var detailLeg2 = MatchReadAssembler.AssembleDetail(leg2, competition, stage, null, [leg1, leg2]);

        detailLeg1.Confrontation.Should().NotBeNull();
        detailLeg2.Confrontation.Should().NotBeNull();
        detailLeg1.Confrontation!.Aggregate!.CompletedLegCount.Should().Be(1);
        detailLeg2.Confrontation!.Aggregate!.CompletedLegCount.Should().Be(1);
        detailLeg1.Confrontation.Aggregate.FirstEntryGoals.Should().Be(2);
        detailLeg1.Confrontation.Aggregate.SecondEntryGoals.Should().Be(1);
        detailLeg1.Confrontation.Aggregate!.Tie.Should().BeNull();
    }

    [Fact]
    public void Two_finished_legs_unequal_aggregate_has_no_tie_block()
    {
        var (stage, _, leg1, leg2, competition) = CreateTwoLegMatches(false);
        Finish(leg1, 2, 0);
        Finish(leg2, 1, 2);

        var detail = MatchReadAssembler.AssembleDetail(leg1, competition, stage, null, [leg1, leg2]);
        detail.Confrontation!.Aggregate!.FirstEntryGoals.Should().Be(4);
        detail.Confrontation.Aggregate.SecondEntryGoals.Should().Be(1);
        detail.Confrontation.Aggregate.Tie.Should().BeNull();
    }

    [Fact]
    public void Level_aggregate_with_away_goals_rule_exposes_favored_entry()
    {
        var (stage, _, leg1, leg2, competition) = CreateTwoLegMatches(true);
        var entryA = leg1.HomeEntryId!.Value;
        Finish(leg1, 1, 0);
        Finish(leg2, 2, 1);

        var detail = MatchReadAssembler.AssembleDetail(leg2, competition, stage, null, [leg1, leg2]);
        detail.Confrontation!.Aggregate!.FirstEntryGoals.Should().Be(detail.Confrontation.Aggregate.SecondEntryGoals);
        detail.Confrontation.Aggregate.Tie!.AwayGoalsRuleActive.Should().BeTrue();
        detail.Confrontation.Aggregate.Tie.AwayGoalsFavorsEntryId.Should().Be(entryA.Value);
    }

    [Fact]
    public void Level_aggregate_without_away_goals_rule_keeps_tie_block_with_extra_time_and_shootout()
    {
        var (stage, _, leg1, leg2, competition) = CreateTwoLegMatches(false, true);
        Finish(leg1, 0, 0);
        leg2.Start(_clock);
        leg2.Finish(
            new MatchResult(
                ResultType.Played,
                new Score(0, 0),
                true,
                new PenaltyShootoutScore(5, 4)),
            _clock);

        var detail = MatchReadAssembler.AssembleDetail(leg2, competition, stage, null, [leg1, leg2]);
        var tie = detail.Confrontation!.Aggregate!.Tie;
        tie.Should().NotBeNull();
        tie.LevelAtAggregate.Should().BeTrue();
        tie.AwayGoalsRuleActive.Should().BeFalse();
        tie.AwayGoalsFavorsEntryId.Should().BeNull();
        tie.DecisiveLegExtraTimePlayed.Should().BeTrue();
        tie.DecisiveLegShootout.Should().Be(new MatchScoreDto(5, 4));
    }

    [Fact]
    public void Level_aggregate_after_forfeit_is_not_level_at_aggregate()
    {
        var (stage, _, leg1, leg2, competition) = CreateTwoLegMatches(false);
        Finish(leg1, 3, 0);
        leg2.Start(_clock);
        leg2.Finish(new MatchResult(ResultType.Forfeit, new Score(3, 0)), _clock);

        var detail = MatchReadAssembler.AssembleDetail(leg2, competition, stage, null, [leg1, leg2]);
        detail.Confrontation!.Legs[1].ResultType.Should().Be(ResultType.Forfeit);
        detail.Confrontation.Legs[1].Score.Should().Be(new MatchScoreDto(3, 0));
        detail.Confrontation.Aggregate!.FirstEntryGoals.Should().Be(3);
        detail.Confrontation.Aggregate.SecondEntryGoals.Should().Be(3);
        detail.Confrontation.Aggregate.Tie.Should().NotBeNull();
        detail.Confrontation.Aggregate.Tie!.LevelAtAggregate.Should().BeFalse();
    }

    [Fact]
    public void Forfeit_on_leg_carries_result_type_and_conventional_score()
    {
        var (stage, _, leg1, leg2, competition) = CreateTwoLegMatches(false);
        leg1.Start(_clock);
        leg1.Finish(new MatchResult(ResultType.Forfeit, new Score(3, 0)), _clock);

        var detail = MatchReadAssembler.AssembleDetail(leg1, competition, stage, null, [leg1, leg2]);
        detail.Confrontation!.Legs[0].ResultType.Should().Be(ResultType.Forfeit);
        detail.Confrontation.Legs[0].Score.Should().Be(new MatchScoreDto(3, 0));
    }

    [Fact]
    public void Unknown_entries_on_leg_yield_confrontation_without_aggregate()
    {
        var (stage, fixture, leg1, leg2, competition) = CreateTwoLegMatches(false);
        var unknownLeg = Match.Create(competition.Id, stage.Id, null, leg2.AwayEntryId, _clock);
        stage.DetachMatch(fixture.Id, leg2.Id, _clock);
        stage.AttachMatch(fixture.Id, unknownLeg.Id, 2, _clock);

        var detail = MatchReadAssembler.AssembleDetail(leg1, competition, stage, null, [leg1, unknownLeg]);
        detail.Confrontation.Should().NotBeNull();
        detail.Confrontation!.Aggregate.Should().BeNull();
    }

    [Fact]
    public void Live_second_leg_does_not_add_provisional_aggregate_from_running_score()
    {
        var (stage, _, leg1, leg2, competition) = CreateTwoLegMatches(false);
        Finish(leg1, 1, 0);
        leg2.Start(_clock);
        SetRunningScore.Execute(leg2, 9, 9, _clock);

        var detail = MatchReadAssembler.AssembleDetail(leg2, competition, stage, null, [leg1, leg2]);
        detail.Confrontation!.Aggregate!.FirstEntryGoals.Should().Be(1);
        detail.Confrontation.Aggregate.SecondEntryGoals.Should().Be(0);
        detail.Confrontation.Legs[1].Score.Should().BeNull();
    }

    private void Finish(Match match, int home, int away)
    {
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(home, away)), _clock);
    }

    private (Stage Stage, Fixture Fixture, Match Leg1, Match Leg2, Competition Competition) CreateTwoLegMatches(
        bool awayGoals,
        bool extraTimeAndTab = false)
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        var stage = Stage.Create(competition.Id, new StageName("SF"), SampleRegulations.Standard(), _clock);
        var format = extraTimeAndTab
            ? new TieFormat(
                TieFormat.TwoLegs,
                true,
                null,
                new ExtraTimeRule(),
                new PenaltyShootoutRule())
            : new TieFormat(
                TieFormat.TwoLegs,
                true,
                awayGoals ? new AwayGoalsRule() : null);
        stage.AddRound("Semi", format, _clock);
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock);
        var leg1 = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        var leg2 = Match.Create(competition.Id, stage.Id, away.Id, home.Id, _clock);
        stage.AttachMatch(fixture.Id, leg1.Id, 1, _clock);
        stage.AttachMatch(fixture.Id, leg2.Id, 2, _clock);
        return (stage, fixture, leg1, leg2, competition);
    }
}
