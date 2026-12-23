// -----------------------------------------------------------------------
// <copyright file="CompleteStageNoArrivalTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;
using Match = MyClub.PlayUp.Domain.Matches.Match;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class CompleteStageNoArrivalTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 20, 0, 0, TimeSpan.Zero));

    [Fact]
    public void A_path_left_without_eligible_team_by_withdrawals_cancels_the_waiting_match()
    {
        var scenario = CreateLeagueFedCup(position: 2, minimumPoints: null, StageStatus.Completed);
        WithdrawEntry.Execute(
            scenario.Situation.Competition,
            scenario.Loser,
            [scenario.League, scenario.Cup],
            [scenario.LeagueMatch],
            _clock);

        Complete(scenario);

        AssertCancelled(scenario);
    }

    [Fact]
    public void An_unmet_points_condition_of_a_completed_phase_cancels_the_waiting_match()
    {
        var scenario = CreateLeagueFedCup(position: 1, minimumPoints: 6, StageStatus.Completed);

        Complete(scenario);

        AssertCancelled(scenario);
    }

    [Fact]
    public void A_qualification_left_to_apply_still_blocks_completion()
    {
        var scenario = CreateLeagueFedCup(position: 1, minimumPoints: 3, StageStatus.Completed);

        AssertBlocked(scenario);
    }

    [Fact]
    public void A_source_phase_still_running_blocks_completion()
    {
        var scenario = CreateLeagueFedCup(position: 1, minimumPoints: 6, StageStatus.Running);

        AssertBlocked(scenario);
    }

    [Theory]
    [InlineData(StageStatus.Completed, true)]
    [InlineData(StageStatus.Running, false)]
    public void A_level_tie_of_another_phase_is_lost_only_once_that_phase_is_completed(
        StageStatus sourceStatus,
        bool cancelled)
    {
        var scenario = CreateTieFedCup(sourceStatus);

        var act = () => CompleteStage.Execute(
            scenario.Cup,
            scenario.CupMatches,
            _clock,
            [scenario.Source, scenario.Cup],
            [scenario.Tie]);

        if (!cancelled)
        {
            act.Should().Throw<ApplicationFailureException>();
            return;
        }

        act.Should().NotThrow();
        scenario.CupMatches.Should().OnlyContain(match => match.Status == MatchStatus.Finished
                                                          || match.Status == MatchStatus.Cancelled);
        scenario.CupMatches.Count(match => match.Status == MatchStatus.Cancelled).Should().Be(2);
    }

    private static void AssertCancelled(LeagueFedCup scenario)
    {
        scenario.Waiting.Status.Should().Be(MatchStatus.Cancelled);
        scenario.Cup.Status.Should().Be(StageStatus.Completed);
    }

    private void Complete(LeagueFedCup scenario) =>
        CompleteStage.Execute(
            scenario.Cup,
            [scenario.Opening, scenario.Waiting],
            _clock,
            [scenario.League, scenario.Cup],
            [scenario.LeagueMatch],
            scenario.Situation.Competition);

    private void AssertBlocked(LeagueFedCup scenario)
    {
        var act = () => Complete(scenario);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StageCompletionBlocked);
        scenario.Waiting.Status.Should().Be(MatchStatus.Scheduled);
    }

    // League "Winner" beats "Loser"; the place F-A of the cup is fed by the league ranking.
    private LeagueFedCup CreateLeagueFedCup(int position, int? minimumPoints, StageStatus sourceStatus)
    {
        var situation = TestCompetition.Create("League fed", _clock)
            .WithTeams("Winner", "Loser", "Waiting", "D", "E");
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        var league = situation.AddBareStage("League");
        var matchday = league.AddMatchday(1, _clock);
        var leagueFixture = league.AddFixture(matchday.Id, _clock);
        var leagueMatch = Match.Create(situation.Competition.Id, league.Id, entries[0], entries[1], _clock);
        league.AttachMatch(leagueFixture.Id, leagueMatch.Id, 1, _clock);
        leagueMatch.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);

        var cup = situation.AddKnockoutStage("Final", "R1", ["E-A", "E-B"], seedBracketPairs: false);
        var opening = AddOpeningMatch(situation, cup, entries[3], entries[4]);
        var lastRound = cup.AddRound("R2", _clock);
        cup.AddSlot("F-A");
        cup.AddSlot("F-B");
        situation.WithQualificationIntents(
            league,
            new QualificationIntentSpec(
                Guid.NewGuid(),
                1,
                QualificationIntentSourceKind.Overall,
                position,
                position,
                cup.Id.Value,
                MinimumPoints: minimumPoints,
                DestinationSlotKeys: ["F-A"]));
        cup.ApplyResolvedEntry("F-B", entries[2], _clock, ResolutionProvenance.Unverified());
        var fixture = cup.AddFixture(lastRound.Id, _clock, "F-A", "F-B");
        var waiting = Match.Create(situation.Competition.Id, cup.Id, null, entries[2], _clock);
        cup.AttachMatch(fixture.Id, waiting.Id, 1, _clock);

        league.Prepare(_clock);
        league.Start(_clock, MaterializedParticipantSnapshots.FromMatches([leagueMatch]));
        if (sourceStatus == StageStatus.Completed)
        {
            league.Complete(_clock);
        }

        cup.Prepare(_clock);
        cup.Start(_clock, MaterializedParticipantSnapshots.FromMatches([opening]));
        situation.Competition.Prepare(_clock);
        situation.Competition.Start(_clock);
        return new LeagueFedCup(situation, league, cup, leagueMatch, opening, waiting, entries[1]);
    }

    // The level tie feeds one side of the first confrontation, whose winner is awaited by the next one.
    private TieFedCup CreateTieFedCup(StageStatus sourceStatus)
    {
        var situation = TestCompetition.Create("Tie fed", _clock)
            .WithTeams("Home", "Away", "Waiting", "Other", "D", "E");
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        var source = situation.AddKnockoutStage("SF", "R1", ["SF-A", "SF-B"], seedBracketPairs: false);
        source.ReplaceBracketPairs([new BracketPair("P1", "SF-A", "SF-B")]);
        source.ApplyResolvedEntry("SF-A", entries[0], _clock, ResolutionProvenance.Unverified());
        source.ApplyResolvedEntry("SF-B", entries[1], _clock, ResolutionProvenance.Unverified());
        var tieFixture = source.AddFixture(source.Rounds[0].Id, _clock, "SF-A", "SF-B", "P1");
        var tie = Match.Create(situation.Competition.Id, source.Id, entries[0], entries[1], _clock);
        source.AttachMatch(tieFixture.Id, tie.Id, 1, _clock);
        tie.Finish(new MatchResult(ResultType.Played, new Score(1, 1)), _clock);

        var cup = situation.AddKnockoutStage("Final", "R1", ["E-A", "E-B"], seedBracketPairs: false);
        var semiRound = cup.AddRound("R2", _clock);
        var finalRound = cup.AddRound("R3", _clock);
        foreach (var key in new[] { "S-A", "S-B", "F-A", "F-B" })
        {
            cup.AddSlot(key);
        }

        cup.ReplaceBracketPairs(
        [
            new BracketPair("O1", "E-A", "E-B"),
            new BracketPair("S1", "S-A", "S-B", 2),
            new BracketPair("F1", "F-A", "F-B", 3, slotAFeed: new BracketPairSlotFeed("S1", ProgressionOutcome.Winner))
        ]);
        var opening = AddOpeningMatch(situation, cup, entries[4], entries[5], "O1");
        situation.WithProgressionPaths(
            source,
            new ProgressionPathSpec("P1", ProgressionOutcome.Winner, cup.Id, "S-A"));
        cup.ApplyResolvedEntry("S-B", entries[2], _clock, ResolutionProvenance.Unverified());
        cup.ApplyResolvedEntry("F-B", entries[3], _clock, ResolutionProvenance.Unverified());
        var semiFixture = cup.AddFixture(semiRound.Id, _clock, "S-A", "S-B", "S1");
        var semi = Match.Create(situation.Competition.Id, cup.Id, null, entries[2], _clock);
        cup.AttachMatch(semiFixture.Id, semi.Id, 1, _clock);
        var finalFixture = cup.AddFixture(finalRound.Id, _clock, "F-A", "F-B", "F1");
        var final = Match.Create(situation.Competition.Id, cup.Id, null, entries[3], _clock);
        cup.AttachMatch(finalFixture.Id, final.Id, 1, _clock);

        source.Prepare(_clock);
        source.Start(_clock, MaterializedParticipantSnapshots.FromMatches([tie]));
        if (sourceStatus == StageStatus.Completed)
        {
            source.Complete(_clock);
        }

        cup.Prepare(_clock);
        cup.Start(_clock, MaterializedParticipantSnapshots.FromMatches([opening]));
        return new TieFedCup(source, cup, tie, [opening, semi, final]);
    }

    private Match AddOpeningMatch(
        TestCompetition situation,
        Stage stage,
        EntryId home,
        EntryId away,
        string? pairKey = null)
    {
        stage.ApplyResolvedEntry("E-A", home, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("E-B", away, _clock, ResolutionProvenance.Unverified());
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock, "E-A", "E-B", pairKey);
        var match = Match.Create(situation.Competition.Id, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        return match;
    }

    private sealed record LeagueFedCup(
        TestCompetition Situation,
        Stage League,
        Stage Cup,
        Match LeagueMatch,
        Match Opening,
        Match Waiting,
        EntryId Loser);

    private sealed record TieFedCup(Stage Source, Stage Cup, Match Tie, IReadOnlyList<Match> CupMatches);
}
