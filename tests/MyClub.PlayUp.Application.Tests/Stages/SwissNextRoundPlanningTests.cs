// -----------------------------------------------------------------------
// <copyright file="SwissNextRoundPlanningTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class SwissNextRoundPlanningTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 26, 15, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Preview_matches_generation_for_even_participants()
    {
        var (competition, stage) = CreateReadySwiss(participantCount: 4, roundCount: 3);
        var blocked = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, [], [stage]);
        blocked.Ready.Should().BeFalse();
        blocked.Pairs.Should().BeEmpty();
        blocked.PreviewFingerprint.Should().BeNull();
        blocked.BlockerCodes.Should().Contain(SwissGenerateNextRoundBlockers.RoundOneRequiresCaseMaterialization);

        var (runningCompetition, runningStage, round1) = CreateRunningWithRoundOne(4, 3);
        FinishAll(round1);
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(
            runningCompetition,
            runningStage,
            round1,
            [runningStage]);

        preview.Ready.Should().BeTrue();
        preview.Pairs.Should().HaveCount(2);

        var created = GenerateNextRound.Execute(runningCompetition, runningStage, round1, _clock, [runningStage]);
        created.ByeEntryId.Should().BeNull();
        created.CreatedMatches.Should().HaveCount(2);
        AssertPairingsMatch(preview, created);
    }

    [Fact]
    public void Preview_matches_generation_for_odd_participants()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(3, 2);
        round1.Should().ContainSingle();
        stage.SwissByeHistory.Should().ContainSingle();
        FinishAll(round1);
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, round1, [stage]);

        preview.Ready.Should().BeTrue();
        preview.Pairs.Should().HaveCount(1);
        preview.Bye.Should().NotBeNull();

        var created = GenerateNextRound.Execute(competition, stage, round1, _clock, [stage]);
        created.ByeEntryId!.Value.Value.Should().Be(preview.Bye!.EntryId);
        created.CreatedMatches.Should().ContainSingle();
        AssertPairingsMatch(preview, created);
    }

    [Fact]
    public void Preview_does_not_mutate_stage()
    {
        var (competition, stage) = CreateReadySwiss(participantCount: 4, roundCount: 2);
        var matchdays = stage.Matchdays.Count;
        _ = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, [], [stage]);

        stage.Matchdays.Should().HaveCount(matchdays);
        stage.SwissByeHistory.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_ready_after_round_one_omits_awaiting_results_blocker()
    {
        var (competition, stage) = CreateReadySwiss(participantCount: 4, roundCount: 3);
        SwissCaseRoundOne.PlaceComposition(stage, [stage]);
        var round1 = SwissCaseRoundOne.Materialize(competition, stage, _clock, [stage]);
        stage.Status.Should().Be(StageStatus.Ready);

        var evaluation = SwissNextRoundPlanning.Evaluate(
            competition,
            stage,
            round1,
            [stage]);

        evaluation.Ready.Should().BeFalse();
        evaluation.BlockerCodes.Should().Equal(SwissGenerateNextRoundBlockers.StartPhaseForNextRound);
    }

    [Fact]
    public void Evaluate_running_with_unfinished_previous_round_includes_awaiting_results()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(4, 3);

        var evaluation = SwissNextRoundPlanning.Evaluate(
            competition,
            stage,
            round1,
            [stage]);

        evaluation.Ready.Should().BeFalse();
        evaluation.BlockerCodes.Should().Contain(SwissGenerateNextRoundBlockers.AwaitingRoundResults);
        evaluation.BlockerCodes.Should().NotContain(SwissGenerateNextRoundBlockers.StartPhaseForNextRound);
    }

    [Fact]
    public void Evaluate_reports_phase_roster_incomplete()
    {
        var (competition, stage) = CreateSwissStage(participantCount: 4, roundCount: 2, fillComposition: false);
        var evaluation = SwissNextRoundPlanning.Evaluate(
            competition,
            stage,
            Array.Empty<Match>(),
            [stage]);

        evaluation.Ready.Should().BeFalse();
        evaluation.BlockerCodes.Should().Contain(SwissGenerateNextRoundBlockers.PhaseRosterIncomplete);
    }

    [Theory]
    [InlineData(SwissGenerateNextRoundBlockers.StageNotRunning)]
    [InlineData(SwissGenerateNextRoundBlockers.AwaitingRoundResults)]
    [InlineData(SwissGenerateNextRoundBlockers.RoundsComplete)]
    [InlineData(SwissGenerateNextRoundBlockers.InsufficientParticipants)]
    public void Evaluate_reports_expected_blocker(string expectedCode)
    {
        var (competition, stage, matches) = expectedCode switch
        {
            var code when code == SwissGenerateNextRoundBlockers.StageNotRunning =>
                CreateSwissStageNotRunning(),
            var code when code == SwissGenerateNextRoundBlockers.AwaitingRoundResults =>
                CreateSwissAwaitingResults(),
            var code when code == SwissGenerateNextRoundBlockers.RoundsComplete =>
                CreateSwissAllRoundsGenerated(),
            var code when code == SwissGenerateNextRoundBlockers.InsufficientParticipants =>
                CreateSwissSingleParticipant(),
            _ => throw new InvalidOperationException()
        };

        var evaluation = SwissNextRoundPlanning.Evaluate(competition, stage, matches, [stage]);
        evaluation.Ready.Should().BeFalse();
        evaluation.BlockerCodes.Should().Contain(expectedCode);
    }

    [Fact]
    public void Evaluate_reports_no_legal_pairing()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(2, 2);
        FinishAll(round1);

        var evaluation = SwissNextRoundPlanning.Evaluate(
            competition,
            stage,
            round1,
            [stage]);

        evaluation.Ready.Should().BeFalse();
        evaluation.BlockerCodes.Should().Contain(SwissGenerateNextRoundBlockers.NoLegalPairing);
    }

    [Fact]
    public void Stale_fingerprint_refuses_generation_without_writing()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(4, 2);
        FinishAll(round1);
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, round1, [stage]);
        var stale = preview.PreviewFingerprint + "deadbeef";

        var act = () => GenerateNextRound.Execute(
            competition,
            stage,
            round1,
            _clock,
            [stage],
            stale);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SwissRoundPreviewStale);
        stage.Matchdays.Should().ContainSingle();
    }

    [Fact]
    public void Valid_fingerprint_allows_generation()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(4, 2);
        FinishAll(round1);
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, round1, [stage]);

        var created = GenerateNextRound.Execute(
            competition,
            stage,
            round1,
            _clock,
            [stage],
            preview.PreviewFingerprint);

        created.CreatedMatches.Should().HaveCount(2);
        created.RoundIndex.Should().Be(2);
    }

    [Fact]
    public void Preview_first_round_has_no_standings()
    {
        var (competition, stage) = CreateReadySwiss(participantCount: 4, roundCount: 3);
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, [], [stage]);

        preview.Ready.Should().BeFalse();
        preview.Pairs.Should().BeEmpty();
        preview.PreviewFingerprint.Should().BeNull();
        preview.Standings.Should().BeNull();
        preview.BlockerCodes.Should().Contain(SwissGenerateNextRoundBlockers.RoundOneRequiresCaseMaterialization);
    }

    [Fact]
    public void Preview_standings_match_calculate_standing_and_generation_plan()
    {
        var (competition, stage, matches) = CreateRunningWithRoundOne(4, 3);
        FinishAll(matches);
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, matches, [stage]);
        preview.Standings.Should().NotBeNull().And.HaveCount(4);

        var participants = ChampionshipSwissPhasePlaces.ResolveCompositionRoster(competition, stage);
        var plan = SwissNextRoundPlanning.BuildPlan(competition, stage, matches, participants);
        AssertPreviewStandingsMatchPlan(preview, plan);

        var rules = stage.Regulation.StandingRules!;
        var engineStanding = CalculateStanding.Execute(
            participants,
            matches,
            rules,
            penalties: CalculateStanding.ToStandingPenalties(stage.Penalties));
        var engineRows = engineStanding.Rows.OrderBy(row => row.Position).ToArray();
        preview.Standings!.Select(row => row.Rank).Should().Equal(engineRows.Select(row => row.Position));
        preview.Standings!.Select(row => row.Points).Should().Equal(engineRows.Select(row => row.Points));
    }

    [Fact]
    public void Preview_standings_include_bye_team_when_odd_participants()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(3, 2);
        FinishAll(round1);

        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(
            competition,
            stage,
            round1,
            [stage]);

        preview.Bye.Should().NotBeNull();
        preview.Standings.Should().NotBeNull().And.HaveCount(3);
        preview.Standings!.Should().Contain(row => row.EntryId == preview.Bye!.EntryId);
    }

    [Fact]
    public void Preview_standings_use_distinct_ranks_when_points_tie()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(4, 2);
        var ordered = round1.OrderBy(m => m.HomeEntryId!.Value.Value).ToArray();
        FinishWithResult(ordered[0], homeGoals: 1, awayGoals: 0);
        FinishWithResult(ordered[1], homeGoals: 1, awayGoals: 0);

        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(
            competition,
            stage,
            round1,
            [stage]);

        preview.Standings.Should().NotBeNull();
        var winners = preview.Standings!.Where(row => row.Points == 3).Select(row => row.Rank).ToArray();
        winners.Should().HaveCount(2);
        winners.Should().OnlyHaveUniqueItems();
        winners.Should().BeEquivalentTo([1, 2]);
    }

    [Fact]
    public void Preview_standings_reflect_phase_penalties()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(4, 2);
        FinishAll(round1);

        var penalized = ChampionshipSwissPhasePlaces.ResolveCompositionRoster(competition, stage)[0];
        stage.AddPenalty(penalized, 3, _clock);

        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(
            competition,
            stage,
            round1,
            [stage]);

        preview.Standings.Should().NotBeNull();
        var line = preview.Standings!.Single(row => row.EntryId == penalized.Value);
        line.Points.Should().BeLessThan(3);
    }

    [Fact]
    public void Preview_not_ready_omits_standings()
    {
        var (competition, stage, matches) = CreateSwissAwaitingResults();
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, matches, [stage]);

        preview.Ready.Should().BeFalse();
        preview.Standings.Should().BeNull();
        preview.PreviewFingerprint.Should().BeNull();
    }

    private static void AssertPreviewStandingsMatchPlan(
        SwissNextRoundPreviewDto preview,
        SwissNextRoundPlan plan)
    {
        preview.Standings.Should().NotBeNull();
        var expected = plan.Standings
            .OrderBy(row => row.Position)
            .Select(row => (row.EntryId.Value, row.Position, row.Points))
            .ToArray();
        var actual = preview.Standings!
            .Select(row => (row.EntryId, row.Rank, row.Points))
            .ToArray();
        actual.Should().Equal(expected);
    }

    private static void AssertPairingsMatch(SwissNextRoundPreviewDto preview, GenerateNextRoundResult created)
    {
        string Format(Guid home, Guid away) => $"{home:D}:{away:D}";
        var previewPairs = preview.Pairs
            .Select(pair => Format(pair.HomeEntryId, pair.AwayEntryId))
            .ToArray();
        var createdPairs = created.CreatedMatches
            .Select(match => Format(match.HomeEntryId!.Value.Value, match.AwayEntryId!.Value.Value))
            .ToArray();
        previewPairs.Should().Equal(createdPairs);
    }

    private (Competition Competition, Stage Stage) CreateReadySwiss(int participantCount, int roundCount)
    {
        var (competition, stage) = CreateSwissStage(participantCount, roundCount, fillComposition: true);
        stage.Prepare(_clock);
        competition.Prepare(_clock);
        return (competition, stage);
    }

    private (Competition Competition, Stage Stage, IReadOnlyList<Match> RoundOne) CreateRunningWithRoundOne(
        int participantCount,
        int roundCount)
    {
        var (competition, stage) = CreateSwissStage(participantCount, roundCount, fillComposition: true);
        stage.Prepare(_clock);
        competition.Prepare(_clock);
        SwissCaseRoundOne.PlaceComposition(stage, [stage]);
        var roundOne = SwissCaseRoundOne.Materialize(competition, stage, _clock, [stage]);
        competition.Start(_clock);
        stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(roundOne));
        return (competition, stage, roundOne);
    }

    private (Competition Competition, Stage Stage) CreateSwissStage(
        int participantCount,
        int roundCount,
        bool fillComposition)
    {
        var competition = CreateCompetition.Execute("Swiss", _clock);
        for (var i = 0; i < participantCount; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(roundCount, participantCount), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        if (fillComposition)
        {
            ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        }

        return (competition, stage);
    }

    private (Competition Competition, Stage Stage, IReadOnlyList<Match> Matches) CreateSwissStageNotRunning()
    {
        var (competition, stage) = CreateSwissStage(4, 2, fillComposition: true);
        return (competition, stage, []);
    }

    private (Competition Competition, Stage Stage, IReadOnlyList<Match> Matches) CreateSwissAwaitingResults()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(4, 2);
        return (competition, stage, round1);
    }

    private (Competition Competition, Stage Stage, IReadOnlyList<Match> Matches) CreateSwissAllRoundsGenerated()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(2, 1);
        FinishAll(round1);
        return (competition, stage, round1);
    }

    private (Competition Competition, Stage Stage, IReadOnlyList<Match> Matches) CreateSwissSingleParticipant()
    {
        var competition = CreateCompetition.Execute("Swiss", _clock);
        AddEntry.Execute(competition, "Only", _clock);
        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(2));
        competition.AddStage(stage.Id, _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);
        competition.Prepare(_clock);
        competition.Start(_clock);
        return (competition, stage, []);
    }

    private void FinishAll(IReadOnlyList<Match> matches)
    {
        foreach (var match in matches)
        {
            match.Start(_clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        }
    }

    private void FinishWithResult(Match match, int homeGoals, int awayGoals)
    {
        match.Start(_clock);
        match.Finish(
            new MatchResult(ResultType.Played, new Score(homeGoals, awayGoals)),
            _clock);
    }
}
