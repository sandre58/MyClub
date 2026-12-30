// -----------------------------------------------------------------------
// <copyright file="SwissNextRoundPlanningTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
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
        var (competition, stage) = CreateReadySwiss(4, 3);
        var blocked = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, [], [stage], new Dictionary<StageId, StageStandingPenalties>());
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
            [runningStage],
            new Dictionary<StageId, StageStandingPenalties>());

        preview.Ready.Should().BeTrue();
        preview.Pairs.Should().HaveCount(2);

        var created = GenerateNextRound.Execute(runningCompetition, runningStage, round1, _clock, [runningStage], new Dictionary<StageId, StageStandingPenalties>());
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
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, round1, [stage], new Dictionary<StageId, StageStandingPenalties>());

        preview.Ready.Should().BeTrue();
        preview.Pairs.Should().HaveCount(1);
        preview.Bye.Should().NotBeNull();

        var created = GenerateNextRound.Execute(competition, stage, round1, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>());
        created.ByeEntryId!.Value.Value.Should().Be(preview.Bye!.EntryId);
        created.CreatedMatches.Should().ContainSingle();
        AssertPairingsMatch(preview, created);
    }

    [Fact]
    public void Preview_does_not_mutate_stage()
    {
        var (competition, stage) = CreateReadySwiss(4, 2);
        var matchdays = stage.Matchdays.Count;
        _ = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, [], [stage], new Dictionary<StageId, StageStandingPenalties>());

        stage.Matchdays.Should().HaveCount(matchdays);
        stage.SwissByeHistory.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_ready_after_round_one_omits_awaiting_results_blocker()
    {
        var (competition, stage) = CreateReadySwiss(4, 3);
        SwissCaseRoundOne.PlaceComposition(stage, [stage], _clock);
        var round1 = SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]);
        stage.Status.Should().Be(StageStatus.Ready);

        var evaluation = SwissNextRoundPlanning.Evaluate(
            competition,
            stage,
            round1,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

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
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        evaluation.Ready.Should().BeFalse();
        evaluation.BlockerCodes.Should().Contain(SwissGenerateNextRoundBlockers.AwaitingRoundResults);
        evaluation.BlockerCodes.Should().NotContain(SwissGenerateNextRoundBlockers.StartPhaseForNextRound);
    }

    [Fact]
    public void Evaluate_reports_phase_roster_incomplete()
    {
        var (competition, stage) = CreateSwissStage(4, 2, false);
        var evaluation = SwissNextRoundPlanning.Evaluate(
            competition,
            stage,
            Array.Empty<Match>(),
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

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
            SwissGenerateNextRoundBlockers.StageNotRunning =>
                CreateSwissStageNotRunning(),
            SwissGenerateNextRoundBlockers.AwaitingRoundResults =>
                CreateSwissAwaitingResults(),
            SwissGenerateNextRoundBlockers.RoundsComplete =>
                CreateSwissAllRoundsGenerated(),
            SwissGenerateNextRoundBlockers.InsufficientParticipants =>
                CreateSwissSingleParticipant(),
            _ => throw new InvalidOperationException()
        };

        var evaluation = SwissNextRoundPlanning.Evaluate(competition, stage, matches, [stage], new Dictionary<StageId, StageStandingPenalties>());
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
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        evaluation.Ready.Should().BeFalse();
        evaluation.BlockerCodes.Should().Contain(SwissGenerateNextRoundBlockers.NoLegalPairing);
    }

    [Fact]
    public void Confirm_with_fingerprint_when_no_legal_pairing_returns_generation_failure()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(2, 2);
        FinishAll(round1);

        var act = () => GenerateNextRound.Execute(
            competition,
            stage,
            round1,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            previewFingerprint: "deadbeef");

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SwissRoundGenerationFailure);
    }

    [Fact]
    public void Confirm_with_fingerprint_when_previous_round_unfinished_returns_generation_failure()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(4, 2);
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(
            competition,
            stage,
            round1,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        preview.Ready.Should().BeFalse();
        preview.PreviewFingerprint.Should().BeNull();

        var act = () => GenerateNextRound.Execute(
            competition,
            stage,
            round1,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            previewFingerprint: "cached-from-earlier-preview");

        var failure = act.Should().Throw<ApplicationFailureException>().Which;
        failure.Code.Should().Be(ApplicationErrorCodes.SwissRoundGenerationFailure);
        failure.Code.Should().NotBe(ApplicationErrorCodes.SwissRoundPreviewStale);
    }

    [Theory]
    [InlineData(3, false, ApplicationErrorCodes.SwissRoundGenerationFailure)]
    [InlineData(2, false, ApplicationErrorCodes.SwissRoundGenerationFailure)]
    [InlineData(3, true, ApplicationErrorCodes.SwissRoundPreviewStale)]
    public void Repeated_confirmation_is_refused_without_writing(
        int roundCount,
        bool finishCreatedRound,
        string expectedCode)
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(4, roundCount);
        FinishAll(round1);
        var penalties = new Dictionary<StageId, StageStandingPenalties>();
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, round1, [stage], penalties);
        var created = GenerateNextRound.Execute(
            competition,
            stage,
            round1,
            _clock,
            [stage],
            penalties,
            preview.PreviewFingerprint);
        if (finishCreatedRound)
        {
            FinishAll(created.CreatedMatches);
        }

        var act = () => GenerateNextRound.Execute(
            competition,
            stage,
            [.. round1, .. created.CreatedMatches],
            _clock,
            [stage],
            penalties,
            preview.PreviewFingerprint);

        act.Should().Throw<ApplicationFailureException>().Which.Code.Should().Be(expectedCode);
        stage.Matchdays.Should().HaveCount(2);
    }

    [Fact]
    public void Stale_fingerprint_refuses_generation_without_writing()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(4, 2);
        FinishAll(round1);
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, round1, [stage], new Dictionary<StageId, StageStandingPenalties>());
        var stale = preview.PreviewFingerprint + "deadbeef";

        var act = () => GenerateNextRound.Execute(
            competition,
            stage,
            round1,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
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
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, round1, [stage], new Dictionary<StageId, StageStandingPenalties>());

        var created = GenerateNextRound.Execute(
            competition,
            stage,
            round1,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            preview.PreviewFingerprint);

        created.CreatedMatches.Should().HaveCount(2);
        created.RoundIndex.Should().Be(2);
    }

    [Fact]
    public void Preview_first_round_has_no_standings()
    {
        var (competition, stage) = CreateReadySwiss(4, 3);
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, [], [stage], new Dictionary<StageId, StageStandingPenalties>());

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
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, matches, [stage], new Dictionary<StageId, StageStandingPenalties>());
        preview.Standings.Should().NotBeNull().And.HaveCount(4);

        var participants = ChampionshipSwissPhasePlaces.ResolveCompositionRoster(competition, stage);
        var plan = SwissNextRoundPlanning.BuildPlan(competition, stage, matches, participants, new Dictionary<StageId, StageStandingPenalties>());
        AssertPreviewStandingsMatchPlan(preview, plan);

        var rules = stage.Regulation.StandingRules!;
        var engineStanding = CalculateStanding.Execute(
            participants,
            matches,
            rules,
            penalties: CalculateStanding.ToStandingPenalties(new Dictionary<StageId, StageStandingPenalties>(), stage.Id));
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
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        preview.Bye.Should().NotBeNull();
        preview.Standings.Should().NotBeNull().And.HaveCount(3);
        preview.Standings!.Should().Contain(row => row.EntryId == preview.Bye!.EntryId);
    }

    [Fact]
    public void Preview_standings_use_distinct_ranks_when_points_tie()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(4, 2);
        var ordered = round1.OrderBy(m => m.HomeEntryId!.Value.Value).ToArray();
        FinishWithResult(ordered[0], 1, 0);
        FinishWithResult(ordered[1], 1, 0);

        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(
            competition,
            stage,
            round1,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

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
        var penalties = new StageStandingPenalties(stage.Id);
        penalties.AddPenalty(stage.Capabilities, penalized, 3, _clock);
        var penaltiesByStage = new Dictionary<StageId, StageStandingPenalties> { [stage.Id] = penalties };

        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(
            competition,
            stage,
            round1,
            [stage],
            penaltiesByStage);

        preview.Standings.Should().NotBeNull();
        var line = preview.Standings!.Single(row => row.EntryId == penalized.Value);
        line.Points.Should().BeLessThan(3);
    }

    [Fact]
    public void Preview_not_ready_omits_standings()
    {
        var (competition, stage, matches) = CreateSwissAwaitingResults();
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, matches, [stage], new Dictionary<StageId, StageStandingPenalties>());

        preview.Ready.Should().BeFalse();
        preview.Standings.Should().BeNull();
        preview.PreviewFingerprint.Should().BeNull();
    }

    [Fact]
    public void Round_one_bye_scores_before_any_result_in_consultation()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(3, 2);
        var byeEntry = stage.SwissByeHistory.Single().EntryId;

        var section = ConsultationAssembler.ProjectStandingsForStage(
            competition,
            stage,
            round1,
            new Dictionary<StageId, StageStandingPenalties>());

        var rows = section.Tables.Single().Rows;
        var byeRow = rows.Single(row => row.EntryId == byeEntry.Value);
        byeRow.Points.Should().Be(3);
        byeRow.Played.Should().Be(0);
        byeRow.Position.Should().Be(1);
    }

    [Fact]
    public void Next_round_pairing_and_preview_count_the_bye_until_the_round_is_removed()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(5, 3);
        FinishAll(round1);
        var firstBye = stage.SwissByeHistory.Single().EntryId;
        var penalties = new Dictionary<StageId, StageStandingPenalties>();

        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, round1, [stage], penalties);
        preview.Standings!.Single(row => row.EntryId == firstBye.Value).Points.Should().Be(3);

        var round2 = GenerateNextRound.Execute(competition, stage, round1, _clock, [stage], penalties);
        var secondBye = round2.ByeEntryId!.Value;
        Match[] allMatches = [.. round1, .. round2.CreatedMatches];
        var participants = ChampionshipSwissPhasePlaces.ResolveCompositionRoster(competition, stage);
        var withSecondBye = SwissNextRoundPlanning.BuildPlan(competition, stage, allMatches, participants, penalties);

        stage.RemoveSwissRoundMaterialization(2, _clock);
        var withoutSecondBye = SwissNextRoundPlanning.BuildPlan(competition, stage, round1, participants, penalties);

        withSecondBye.Standings.Single(row => row.EntryId == secondBye).Points
            .Should().Be(withoutSecondBye.Standings.Single(row => row.EntryId == secondBye).Points + 3);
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
        var previewPairs = preview.Pairs
            .Select(pair => format(pair.HomeEntryId, pair.AwayEntryId))
            .ToArray();
        var createdPairs = created.CreatedMatches
            .Select(match => format(match.HomeEntryId!.Value.Value, match.AwayEntryId!.Value.Value))
            .ToArray();
        previewPairs.Should().Equal(createdPairs);
        return;
        string format(Guid home, Guid away) => $"{home:D}:{away:D}";
    }

    private (Competition Competition, Stage Stage) CreateReadySwiss(int participantCount, int roundCount)
    {
        var (competition, stage) = CreateSwissStage(participantCount, roundCount, true);
        stage.Prepare(_clock);
        competition.Prepare(_clock);
        return (competition, stage);
    }

    private (Competition Competition, Stage Stage, IReadOnlyList<Match> RoundOne) CreateRunningWithRoundOne(
        int participantCount,
        int roundCount)
    {
        var (competition, stage) = CreateSwissStage(participantCount, roundCount, true);
        stage.Prepare(_clock);
        competition.Prepare(_clock);
        SwissCaseRoundOne.PlaceComposition(stage, [stage], _clock);
        var roundOne = SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]);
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
        var (competition, stage) = CreateSwissStage(4, 2, true);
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
        var competition = CreateCompetition.Execute("Swiss", new Regulation(new EntryRules(1, EntryRules.DefaultMaximumTeams), SampleRegulations.Standard().MatchRules, SampleRegulations.Standard().StandingRules), _clock);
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
