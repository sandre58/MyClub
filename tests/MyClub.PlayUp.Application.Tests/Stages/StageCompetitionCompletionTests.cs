// -----------------------------------------------------------------------
// <copyright file="StageCompetitionCompletionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;
using Match = MyClub.PlayUp.Domain.Matches.Match;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class StageCompetitionCompletionTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Cup_semi_finals_played_without_final_match_blocks_stage_completion()
    {
        var cup = CreateFourTeamCup(thirdPlace: false);
        PlaySemiFinals(cup);

        var act = () => Complete(cup);

        var ex = act.Should().Throw<ApplicationFailureException>().Which;
        ex.Code.Should().Be(ApplicationErrorCodes.StageCompletionBlocked);
        ex.Reasons.Should().Contain(CompleteStage.ReasonMissingPlannedMatches);
        cup.Stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void Cup_with_third_place_blocks_until_final_and_third_place_are_played()
    {
        var cup = CreateFourTeamCup(thirdPlace: true);
        PlaySemiFinals(cup);

        var act = () => Complete(cup);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Reasons.Should().Contain(CompleteStage.ReasonMissingPlannedMatches);
    }

    [Fact]
    public void Cup_progression_left_to_apply_blocks_stage_completion()
    {
        var cup = CreateFourTeamCup(thirdPlace: false);
        PlaySemiFinals(cup);

        var act = () => Complete(cup);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StageCompletionBlocked);
    }

    [Fact]
    public void Cup_double_forfeit_semi_without_later_match_can_complete()
    {
        var cup = CreateFourTeamCup(thirdPlace: false);
        var semis = SemiFinalPairKeys(cup.Stage);
        WithdrawBoth(cup, semis[0]);
        Finish(cup.MatchOf(semis[1]));
        ApplyProgression(cup, semis[1]);

        Complete(cup);

        cup.Stage.Status.Should().Be(StageStatus.Completed);
    }

    [Fact]
    public void Swiss_round_one_played_without_later_rounds_blocks_completion()
    {
        var swiss = CreateRunningSwiss(4, 3);
        FinishAll(swiss.RoundOne);

        var act = () => CompleteStage.Execute(
            swiss.Stage,
            swiss.RoundOne,
            _clock,
            [swiss.Stage],
            [],
            swiss.Competition);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Reasons.Should().Contain(CompleteStage.ReasonMissingPlannedMatches);
    }

    [Fact]
    public void Swiss_all_planned_rounds_played_can_complete()
    {
        var swiss = CreateRunningSwiss(4, 2);
        FinishAll(swiss.RoundOne);
        var roundTwo = GenerateNextRound.Execute(
            swiss.Competition,
            swiss.Stage,
            swiss.RoundOne,
            _clock,
            [swiss.Stage],
            new Dictionary<StageId, StageStandingPenalties>());
        FinishAll(roundTwo.CreatedMatches);

        CompleteStage.Execute(
            swiss.Stage,
            [.. swiss.RoundOne, .. roundTwo.CreatedMatches],
            _clock,
            [swiss.Stage],
            [],
            swiss.Competition);

        swiss.Stage.Status.Should().Be(StageStatus.Completed);
    }

    [Fact]
    public void Championship_with_fewer_than_two_playable_teams_does_not_block()
    {
        var competition = Competition.Create(new CompetitionName("Solo"), SampleRegulations.Standard(), _clock);
        var only = competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);
        var stage = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        stage.AddMatchday(1, _clock);
        stage.AddResolvedPopulationEntry(only.Id, _clock, ResolutionProvenance.Unverified());
        competition.AddStage(stage.Id, _clock);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        StartStage.Execute(stage, _clock, []);
        competition.Prepare(_clock);
        competition.Start(_clock);

        CompleteStage.Execute(stage, [], _clock, [stage], [], competition);

        stage.Status.Should().Be(StageStatus.Completed);
        CompletionAnalyzer.Analyze(
                competition,
                [stage],
                new[] { stage }.DrawsByStage(),
                new Dictionary<StageId, IReadOnlyList<Match>>(),
                new Dictionary<StageId, StageStandingPenalties>())
            .Reasons.Should().NotContain(reason => reason.Code == CompletionAnalyzer.ReasonMissingPlannedMatches);
    }

    [Fact]
    public void Draft_championship_without_matches_blocks_normal_competition_completion()
    {
        var situation = TestCompetition.Create("Draft league", _clock)
            .WithTeams(2)
            .WithStructure(StructureIntent.Championship("League"));
        situation.RequirePrimaryStage().ReplaceManualEntries(
            [.. situation.Competition.Entries.Select(entry => entry.Id)],
            _clock);
        situation.PrepareCompetition().StartCompetition();

        var analysis = Analyze(situation);

        analysis.CanCompleteNormally.Should().BeFalse();
        analysis.Reasons.Should().Contain(reason => reason.Code == CompletionAnalyzer.ReasonMissingPlannedMatches);
    }

    [Fact]
    public void Ready_championship_without_matches_blocks_normal_competition_completion()
    {
        var situation = TestCompetition.Create("Ready league", _clock)
            .WithTeams(2)
            .WithStructure(StructureIntent.Championship("League"));
        situation.RequirePrimaryStage().ReplaceManualEntries(
            [.. situation.Competition.Entries.Select(entry => entry.Id)],
            _clock);
        situation.PreparePrimaryStage().PrepareCompetition().StartCompetition();

        var analysis = Analyze(situation);

        analysis.CanCompleteNormally.Should().BeFalse();
        analysis.Reasons.Should().Contain(reason => reason.Code == CompletionAnalyzer.ReasonMissingPlannedMatches);
    }

    [Fact]
    public void Default_cup_final_left_level_blocks_normal_completion_and_allows_administrative()
    {
        var cup = CreateFourTeamCup(thirdPlace: false);
        PlayAndProgressSemiFinals(cup);
        MaterializeFinal(cup);
        FinishLevel(cup.MatchOf(FinalPairKey(cup.Stage)));

        var analysis = Analyze(cup.Competition, [cup.Stage], cup.Matches);
        analysis.CanCompleteNormally.Should().BeFalse();
        analysis.Reasons.Should().Contain(reason => reason.Code == CompletionAnalyzer.ReasonTieUndecided);

        CompleteCompetition.Execute(
            cup.Competition,
            CompletionMode.Administrative,
            analysis,
            _clock,
            [cup.Stage],
            new Dictionary<StageId, IReadOnlyList<Match>> { [cup.Stage.Id] = cup.Matches },
            new Dictionary<StageId, StageStandingPenalties>());
        cup.Competition.Status.Should().Be(CompetitionStatus.Completed);
    }

    [Fact]
    public void Default_cup_final_left_level_still_blocks_after_the_stage_is_completed()
    {
        var cup = CreateFourTeamCup(thirdPlace: false);
        PlayAndProgressSemiFinals(cup);
        MaterializeFinal(cup);
        FinishLevel(cup.MatchOf(FinalPairKey(cup.Stage)));
        cup.Stage.Complete(_clock);

        var analysis = Analyze(cup.Competition, [cup.Stage], cup.Matches);

        analysis.CanCompleteNormally.Should().BeFalse();
        analysis.Reasons.Should().Contain(reason => reason.Code == CompletionAnalyzer.ReasonTieUndecided);
    }

    [Fact]
    public void Normal_completion_completes_running_and_suspended_stages()
    {
        var situation = FinishedTwoTeamChampionship();
        situation.RequirePrimaryStage().Status.Should().Be(StageStatus.Running);
        var analysis = Analyze(situation);

        CompleteCompetition.Execute(
            situation.Competition,
            CompletionMode.Normal,
            analysis,
            _clock,
            situation.Stages,
            MatchesByStage(situation),
            new Dictionary<StageId, StageStandingPenalties>());

        situation.Competition.Status.Should().Be(CompetitionStatus.Completed);
        situation.RequirePrimaryStage().Status.Should().Be(StageStatus.Completed);
    }

    [Fact]
    public void Administrative_completion_completes_an_incomplete_running_stage_without_cancelling_open_matches()
    {
        var situation = TestCompetition.Create("Admin open", _clock)
            .WithTeams(2)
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
        situation.PrepareCompetition().StartCompetition().StartPrimaryStage();
        var analysis = Analyze(situation);

        CompleteCompetition.Execute(
            situation.Competition,
            CompletionMode.Administrative,
            analysis,
            _clock,
            situation.Stages,
            new Dictionary<StageId, IReadOnlyList<Match>> { [stage.Id] = created.CreatedMatches },
            new Dictionary<StageId, StageStandingPenalties>());

        stage.Status.Should().Be(StageStatus.Completed);
        created.CreatedMatches.Should().OnlyContain(match => match.Status == MatchStatus.Scheduled);
        StructureViewAssembler.Assemble(
                situation.Competition,
                situation.Stages,
                situation.Stages.DrawsByStage(),
                new Dictionary<StageId, StageStandingPenalties>(),
                matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
                {
                    [stage.Id] = StageStartReadinessGuard.ToSummaryRows(created.CreatedMatches)
                })
            .Stages.Should().ContainSingle();
    }

    [Fact]
    public void Structure_complete_is_disabled_with_missing_planned_matches_for_each_format()
    {
        AssertMissing(CreateFourTeamCup(thirdPlace: false), playSemis: true);
        AssertMissing(CreateRunningSwiss(4, 3));
        AssertMissing(DraftChampionship());
        AssertMissing(DraftGroups());
    }

    [Fact]
    public void Apply_progression_is_hidden_when_the_destination_stage_is_completed()
    {
        var ctx = CreateProgressionCup();
        ctx.Downstream.Prepare(_clock);
        ctx.Downstream.Start(_clock, []);
        ctx.Downstream.Complete(_clock);

        var hidden = OverviewAssembler.Assemble(
            ctx.Competition,
            [ctx.Stage, ctx.Downstream],
            new[] { ctx.Stage, ctx.Downstream }.DrawsByStage(),
            new Dictionary<StageId, IReadOnlyList<Match>> { [ctx.Stage.Id] = [ctx.Match] },
            new Dictionary<StageId, StageSchedule>(),
            new Dictionary<StageId, StageStandingPenalties>());
        hidden.AvailableActions.Should().NotContain(action =>
            action.Code == OverviewAssembler.ActionApplyProgression);

        var open = CreateProgressionCup();
        open.Stage.Complete(_clock);
        var visible = OverviewAssembler.Assemble(
            open.Competition,
            [open.Stage, open.Downstream],
            new[] { open.Stage, open.Downstream }.DrawsByStage(),
            new Dictionary<StageId, IReadOnlyList<Match>> { [open.Stage.Id] = [open.Match] },
            new Dictionary<StageId, StageSchedule>(),
            new Dictionary<StageId, StageStandingPenalties>());
        visible.AvailableActions.Should().Contain(action =>
            action.Code == OverviewAssembler.ActionApplyProgression);
    }

    [Fact]
    public void One_round_cup_without_cup_shape_counts_its_bracket_pairs()
    {
        var competition = Competition.Create(new CompetitionName("Mono"), SampleRegulations.Standard(), _clock);
        var home = competition.AddEntry(TeamId.New(), "A", _clock);
        var away = competition.AddEntry(TeamId.New(), "B", _clock);
        var cup = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        cup.AddRound("Final", _clock);
        cup.AddSlot("A");
        cup.AddSlot("B");
        cup.ReplaceBracketPairs([new BracketPair("P1", "A", "B")]);
        var later = Stage.Create(competition.Id, new StageName("Later"), SampleRegulations.Standard(), _clock);
        later.AddMatchday(1, _clock);
        competition.AddStage(cup.Id, _clock);
        competition.AddStage(later.Id, _clock);
        cup.ApplyResolvedEntry("A", home.Id, _clock, ResolutionProvenance.Unverified());
        cup.ApplyResolvedEntry("B", away.Id, _clock, ResolutionProvenance.Unverified());
        cup.Prepare(_clock);
        cup.Start(_clock, []);
        later.Prepare(_clock);
        competition.Prepare(_clock);
        competition.Start(_clock);

        var analysis = CompletionAnalyzer.Analyze(
            competition,
            [cup, later],
            new[] { cup, later }.DrawsByStage(),
            new Dictionary<StageId, IReadOnlyList<Match>>(),
            new Dictionary<StageId, StageStandingPenalties>());

        analysis.Reasons.Should().Contain(reason => reason.Code == CompletionAnalyzer.ReasonMissingPlannedMatches);
    }

    [Fact]
    public void Podium_s20_changes_when_two_running_championships_are_completed_with_the_competition()
    {
        var scenario = TwoRunningChampionships();
        var before = Assemble(scenario);
        var beforeNames = before.OperationalFocus.StandingCompact!.Tables
            .SelectMany(table => table.Rows)
            .Select(row => row.DisplayName)
            .ToArray();

        CompleteCompetition.Execute(
            scenario.Competition,
            CompletionMode.Administrative,
            Analyze(scenario.Competition, scenario.Stages, scenario.Matches),
            _clock,
            scenario.Stages,
            scenario.MatchesByStage,
            new Dictionary<StageId, StageStandingPenalties>());

        var after = Assemble(scenario);
        after.CompetitionOutcome.Should().BeNull();
        after.OperationalFocus.StandingCompact!.Tables
            .SelectMany(table => table.Rows)
            .Select(row => row.DisplayName)
            .Should().NotEqual(beforeNames);
    }

    [Fact]
    public void Podium_s18_stays_when_only_the_second_championship_is_running()
    {
        var scenario = TwoRunningChampionships();
        scenario.Stages[0].Complete(_clock);
        var before = Assemble(scenario).OperationalFocus.StandingCompact!.Tables
            .SelectMany(table => table.Rows)
            .Select(row => row.DisplayName)
            .ToArray();

        CompleteCompetition.Execute(
            scenario.Competition,
            CompletionMode.Administrative,
            Analyze(scenario.Competition, scenario.Stages, scenario.Matches),
            _clock,
            scenario.Stages,
            scenario.MatchesByStage,
            new Dictionary<StageId, StageStandingPenalties>());

        var after = Assemble(scenario);
        after.CompetitionOutcome.Should().BeNull();
        after.OperationalFocus.StandingCompact!.Tables
            .SelectMany(table => table.Rows)
            .Select(row => row.DisplayName)
            .Should().Equal(before);
    }

    [Fact]
    public void Unfillable_later_cup_matches_do_not_block_normal_competition_completion()
    {
        var cup = CreateFourTeamCup(thirdPlace: true);
        MaterializeLaterRounds(cup);
        var semis = SemiFinalPairKeys(cup.Stage);
        WithdrawBoth(cup, semis[0]);
        Finish(cup.MatchOf(semis[1]));
        ApplyProgression(cup, semis[1]);

        var analysis = Analyze(cup.Competition, [cup.Stage], cup.Matches);
        analysis.CanCompleteNormally.Should().BeTrue();

        CompleteCompetition.Execute(
            cup.Competition,
            CompletionMode.Normal,
            analysis,
            _clock,
            [cup.Stage],
            new Dictionary<StageId, IReadOnlyList<Match>> { [cup.Stage.Id] = cup.Matches },
            new Dictionary<StageId, StageStandingPenalties>());

        cup.Competition.Status.Should().Be(CompetitionStatus.Completed);
        cup.Stage.Status.Should().Be(StageStatus.Completed);
        cup.Matches
            .Where(match => match.Status != MatchStatus.Finished)
            .Should()
            .OnlyContain(match => match.Status == MatchStatus.Cancelled);
    }

    [Fact]
    public void Abandoned_completion_completes_an_incomplete_running_stage_without_cancelling_open_matches()
    {
        var situation = TestCompetition.Create("Abandoned open", _clock)
            .WithTeams(2)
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
        situation.PrepareCompetition().StartCompetition().StartPrimaryStage();
        var analysis = Analyze(situation);

        CompleteCompetition.Execute(
            situation.Competition,
            CompletionMode.Abandoned,
            analysis,
            _clock,
            situation.Stages,
            new Dictionary<StageId, IReadOnlyList<Match>> { [stage.Id] = created.CreatedMatches },
            new Dictionary<StageId, StageStandingPenalties>());

        stage.Status.Should().Be(StageStatus.Completed);
        created.CreatedMatches.Should().OnlyContain(match => match.Status == MatchStatus.Scheduled);
        StructureViewAssembler.Assemble(
                situation.Competition,
                situation.Stages,
                situation.Stages.DrawsByStage(),
                new Dictionary<StageId, StageStandingPenalties>(),
                matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
                {
                    [stage.Id] = StageStartReadinessGuard.ToSummaryRows(created.CreatedMatches)
                })
            .Stages.Should().ContainSingle();
    }

    [Fact]
    public void Release_on_a_running_destination_is_locked_after_competition_completion()
    {
        var world = ReleasableWorld(startDestination: true);
        var before = OverviewAssembler.Assemble(
            world.Competition,
            world.Stages,
            world.Stages.DrawsByStage(),
            new Dictionary<StageId, IReadOnlyList<Match>> { [world.League.Id] = [world.Match] },
            new Dictionary<StageId, StageSchedule>(),
            new Dictionary<StageId, StageStandingPenalties>());
        before.ClosureHint.PlacesLockedByCompletion.Should().BeGreaterThan(0);

        var planned = ReleaseDefinitiveResolutions.Plan(
            world.Competition,
            world.League.Id,
            null,
            world.Stages,
            world.Stages.DrawsByStage(),
            [world.Match],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        planned.Releases.Should().Contain(row => !row.SideEffect);

        CompleteCompetition.Execute(
            world.Competition,
            CompletionMode.Administrative,
            Analyze(world.Competition, world.Stages, [world.Match]),
            _clock,
            world.Stages,
            new Dictionary<StageId, IReadOnlyList<Match>> { [world.League.Id] = [world.Match] },
            new Dictionary<StageId, StageStandingPenalties>());

        world.Destination.Status.Should().Be(StageStatus.Completed);
        var after = ReleaseDefinitiveResolutions.Plan(
            world.Competition,
            world.League.Id,
            null,
            world.Stages,
            world.Stages.DrawsByStage(),
            [world.Match],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        after.Releases.Should().NotContain(row => !row.SideEffect);
        after.Exclusions.Should().Contain(row => row.Code == ApplicationErrorCodes.ResolutionReleaseCompleted);
    }

    [Fact]
    public void Release_on_a_draft_destination_stays_available_until_the_competition_closes_the_write()
    {
        var world = ReleasableWorld(startDestination: false);
        world.Destination.Status.Should().Be(StageStatus.Draft);
        var before = OverviewAssembler.Assemble(
            world.Competition,
            world.Stages,
            world.Stages.DrawsByStage(),
            new Dictionary<StageId, IReadOnlyList<Match>> { [world.League.Id] = [world.Match] },
            new Dictionary<StageId, StageSchedule>(),
            new Dictionary<StageId, StageStandingPenalties>());
        before.ClosureHint.PlacesLockedByCompletion.Should().Be(0);

        var planned = ReleaseDefinitiveResolutions.Plan(
            world.Competition,
            world.League.Id,
            null,
            world.Stages,
            world.Stages.DrawsByStage(),
            [world.Match],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        planned.Releases.Should().Contain(row => !row.SideEffect);

        CompleteCompetition.Execute(
            world.Competition,
            CompletionMode.Administrative,
            Analyze(world.Competition, world.Stages, [world.Match]),
            _clock,
            world.Stages,
            new Dictionary<StageId, IReadOnlyList<Match>> { [world.League.Id] = [world.Match] },
            new Dictionary<StageId, StageStandingPenalties>());

        world.Destination.Status.Should().Be(StageStatus.Draft);
        var after = ReleaseDefinitiveResolutions.Plan(
            world.Competition,
            world.League.Id,
            null,
            world.Stages,
            world.Stages.DrawsByStage(),
            [world.Match],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        after.Releases.Should().Contain(row => !row.SideEffect);
    }

    private static void AssertMissing(TestCompetition situation)
    {
        var view = StructureViewAssembler.Assemble(
            situation.Competition,
            situation.Stages,
            situation.Stages.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>());
        view.Stages.Single().Lifecycle!.Transition.DisabledReasonCode.Should()
            .Be(CompleteStage.ReasonMissingPlannedMatches);
    }

    private static CompletionAnalysis Analyze(TestCompetition situation) =>
        Analyze(situation.Competition, situation.Stages, situation.Matches);

    private static CompletionAnalysis Analyze(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyList<Match> matches) =>
        CompletionAnalyzer.Analyze(
            competition,
            stages,
            stages.DrawsByStage(),
            matches.GroupBy(match => match.StageId)
                .ToDictionary(group => group.Key, group => (IReadOnlyList<Match>)[.. group]),
            new Dictionary<StageId, StageStandingPenalties>());

    private static Dictionary<StageId, IReadOnlyList<Match>> MatchesByStage(TestCompetition situation) =>
        situation.Matches.GroupBy(match => match.StageId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<Match>)[.. group]);

    private static string FinalPairKey(Stage stage) =>
        stage.BracketPairs.Where(pair => !pair.IsThirdPlace).MaxBy(pair => pair.RoundNumber)!.PairKey;

    private static string[] SemiFinalPairKeys(Stage stage) =>
    [
        .. stage.BracketPairs
            .Where(pair => pair.RoundNumber == 1)
            .Select(pair => pair.PairKey)
    ];

    private static OverviewViewDto Assemble(TwoChampionships scenario) =>
        OverviewAssembler.Assemble(
            scenario.Competition,
            scenario.Stages,
            scenario.Stages.DrawsByStage(),
            scenario.MatchesByStage,
            new Dictionary<StageId, StageSchedule>(),
            new Dictionary<StageId, StageStandingPenalties>());

    private void AssertMissing(CupSetup cup, bool playSemis)
    {
        if (playSemis)
        {
            PlaySemiFinals(cup);
        }

        var view = StructureViewAssembler.Assemble(
            cup.Competition,
            [cup.Stage],
            new[] { cup.Stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
            {
                [cup.Stage.Id] = StageStartReadinessGuard.ToSummaryRows(cup.Matches)
            });
        view.Stages.Single().Lifecycle!.Transition.DisabledReasonCode.Should()
            .Be(CompleteStage.ReasonMissingPlannedMatches);
    }

    private void AssertMissing((Competition Competition, Stage Stage, IReadOnlyList<Match> RoundOne) swiss)
    {
        FinishAll(swiss.RoundOne);
        var view = StructureViewAssembler.Assemble(
            swiss.Competition,
            [swiss.Stage],
            new[] { swiss.Stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
            {
                [swiss.Stage.Id] = StageStartReadinessGuard.ToSummaryRows(swiss.RoundOne)
            });
        view.Stages.Single().Lifecycle!.Transition.DisabledReasonCode.Should()
            .Be(CompleteStage.ReasonMissingPlannedMatches);
    }

    private TestCompetition DraftChampionship()
    {
        var situation = TestCompetition.Create("Draft champ", _clock)
            .WithTeams(2)
            .WithStructure(StructureIntent.Championship("League"));
        situation.RequirePrimaryStage().ReplaceManualEntries(
            [.. situation.Competition.Entries.Select(entry => entry.Id)],
            _clock);
        situation.PreparePrimaryStage().StartPrimaryStage().PrepareCompetition().StartCompetition();
        return situation;
    }

    private TestCompetition DraftGroups()
    {
        var situation = TestCompetition.Create("Draft groups", _clock)
            .WithTeams(4)
            .WithStructure(StructureIntent.Groups(groupCount: 2, participantsPerGroup: 2));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ReplaceManualEntries(entries, _clock);
        stage.AssignEntryToGroup(stage.Groups[0].Id, entries[0]);
        stage.AssignEntryToGroup(stage.Groups[0].Id, entries[1]);
        stage.AssignEntryToGroup(stage.Groups[1].Id, entries[2]);
        stage.AssignEntryToGroup(stage.Groups[1].Id, entries[3]);
        situation.PreparePrimaryStage().StartPrimaryStage().PrepareCompetition().StartCompetition();
        return situation;
    }

    private TestCompetition FinishedTwoTeamChampionship()
    {
        var situation = TestCompetition.Create("Finished league", _clock)
            .WithTeams(2)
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
            Finish(match);
        }

        situation.PrepareCompetition().StartCompetition().StartPrimaryStage();
        return situation;
    }

    private CupSetup CreateFourTeamCup(bool thirdPlace)
    {
        var competition = CreateCompetition.Execute("Cup four", _clock);
        var ids = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure
            .Execute(competition, null, StructureIntent.CupTree(2, 2, thirdPlace), _clock, [], TestStageDraws.Empty)
            .Stage;
        stage.ReplaceManualEntries(ids, _clock);
        for (var index = 0; index < ids.Length; index++)
        {
            stage.AssignEntryToSlot($"S{index + 1}", ids[index], CompetitionInboundFeeds.For(stage, stage), _clock);
        }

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
        return new CupSetup(competition, stage, [.. created.CreatedMatches]);
    }

    private (Competition Competition, Stage Stage, IReadOnlyList<Match> RoundOne) CreateRunningSwiss(
        int participantCount,
        int roundCount)
    {
        var competition = CreateCompetition.Execute("Swiss", _clock);
        for (var i = 0; i < participantCount; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(roundCount, participantCount), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        stage.Prepare(_clock);
        competition.Prepare(_clock);
        SwissCaseRoundOne.PlaceComposition(stage, [stage], _clock);
        var roundOne = SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]);
        competition.Start(_clock);
        stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(roundOne));
        return (competition, stage, roundOne);
    }

    private TwoChampionships TwoRunningChampionships()
    {
        var competition = Competition.Create(new CompetitionName("Two leagues"), SampleRegulations.Standard(), _clock);
        var stages = new List<Stage>();
        var matches = new List<Match>();
        var matchesByStage = new Dictionary<StageId, IReadOnlyList<Match>>();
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
                    match.Finish(
                        new MatchResult(ResultType.Played, new Score(phase == 0 ? 6 - pairIndex : pairIndex + 1, 0)),
                        _clock);
                    stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
                    phaseMatches.Add(match);
                    matches.Add(match);
                    pairIndex++;
                }
            }

            stage.Prepare(_clock);
            stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(phaseMatches));
            stages.Add(stage);
            matchesByStage[stage.Id] = phaseMatches;
        }

        competition.Prepare(_clock);
        competition.Start(_clock);
        return new TwoChampionships(competition, stages, matches, matchesByStage);
    }

    private (Competition Competition, Stage Stage, Stage Downstream, Match Match) CreateProgressionCup()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        var stage = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        var downstream = Stage.Create(competition.Id, new StageName("SF"), SampleRegulations.Standard(), _clock);
        stage.AddRound("R1", new TieFormat(TieFormat.SingleLeg, false), _clock);
        downstream.AddRound("SF", _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        downstream.AddSlot("SF1-A");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        competition.AddStage(stage.Id, _clock);
        competition.AddStage(downstream.Id, _clock);
        competition.Prepare(_clock);
        competition.Start(_clock);
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock, "KO-A", "KO-B", "P1");
        stage.ApplyResolvedEntry("KO-A", home.Id, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("KO-B", away.Id, _clock, ResolutionProvenance.Unverified());
        var match = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 1)), _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath("P1", ProgressionOutcome.Winner, new PathDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [stage, downstream]);
        stage.Prepare(_clock);
        stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches([match]));
        return (competition, stage, downstream, match);
    }

    private void PlaySemiFinals(CupSetup cup)
    {
        foreach (var pair in SemiFinalPairKeys(cup.Stage))
        {
            Finish(cup.MatchOf(pair));
        }
    }

    private void PlayAndProgressSemiFinals(CupSetup cup)
    {
        PlaySemiFinals(cup);
        foreach (var pair in SemiFinalPairKeys(cup.Stage))
        {
            ApplyProgression(cup, pair);
        }
    }

    private void MaterializeLaterRounds(CupSetup cup)
    {
        var keys = cup.Stage.BracketPairs
            .Where(pair => pair.RoundNumber > 1 || pair.IsThirdPlace)
            .Select(pair => pair.PairKey)
            .ToArray();
        var created = MaterializeCupFromOccupiedSlots.Execute(
            cup.Competition,
            cup.Stage,
            cup.Stage.DrawsOf(),
            keys,
            cup.Matches,
            _clock,
            [cup.Stage],
            new Dictionary<StageId, StageStandingPenalties>());
        cup.Matches.AddRange(created.CreatedMatches);
    }

    private void MaterializeFinal(CupSetup cup)
    {
        var created = MaterializeCupFromOccupiedSlots.Execute(
            cup.Competition,
            cup.Stage,
            cup.Stage.DrawsOf(),
            [FinalPairKey(cup.Stage)],
            cup.Matches,
            _clock,
            [cup.Stage],
            new Dictionary<StageId, StageStandingPenalties>());
        cup.Matches.AddRange(created.CreatedMatches);
    }

    private void ApplyProgression(CupSetup cup, string pairKey)
    {
        var fixture = cup.Stage.FindFixtureByBracketPairKey(pairKey)!;
        var legs = cup.Matches.Where(match => fixture.MatchIds.Contains(match.Id)).ToArray();
        ApplyProgressionOutcome.Execute(
            cup.Stage,
            fixture.Id,
            legs,
            [cup.Stage],
            _clock,
            cup.Matches);
    }

    private void WithdrawBoth(CupSetup cup, string pairKey)
    {
        var match = cup.MatchOf(pairKey);
        foreach (var side in new[] { match.HomeEntryId!.Value, match.AwayEntryId!.Value })
        {
            WithdrawEntry.Execute(cup.Competition, side, [cup.Stage], cup.Matches, _clock);
        }
    }

    private void Complete(CupSetup cup) =>
        CompleteStage.Execute(cup.Stage, cup.Matches, _clock, [cup.Stage], [], cup.Competition);

    private void Finish(Match match)
    {
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
    }

    private void FinishLevel(Match match)
    {
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 1)), _clock);
    }

    private void FinishAll(IEnumerable<Match> matches)
    {
        foreach (var match in matches)
        {
            Finish(match);
        }
    }

    private ReleasableSetup ReleasableWorld(bool startDestination)
    {
        var competition = Competition.Create(new CompetitionName("Release"), SampleRegulations.Standard(), _clock);
        var north = competition.AddEntry(TeamId.New(), "Nord", _clock);
        var south = competition.AddEntry(TeamId.New(), "Sud", _clock);
        var league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        league.AddMatchday(1, _clock);
        league.ReplaceManualEntries([north.Id, south.Id], _clock);
        league.AddResolvedPopulationEntry(north.Id, _clock, ResolutionProvenance.Unverified());
        league.AddResolvedPopulationEntry(south.Id, _clock, ResolutionProvenance.Unverified());
        competition.AddStage(league.Id, _clock);
        var destination = Stage.Create(competition.Id, new StageName("Terminal"), SampleRegulations.Standard(), _clock);
        destination.AddMatchday(1, _clock);
        destination.AddSlot("Vide");
        competition.AddStage(destination.Id, _clock);
        var path = new QualificationPath(
            1,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 99),
            PathDestination.ForSlot(destination.Id, "Vide"));
        league.ReplaceQualificationRules(new QualificationRules([path]), _clock);
        var provenance = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(league.Id, path),
            "seed");
        destination.AddResolvedPopulationEntry(south.Id, _clock, provenance);
        destination.ApplyResolvedEntry("Vide", south.Id, _clock, provenance);
        var match = Match.Create(competition.Id, league.Id, north.Id, south.Id, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        league.Prepare(_clock);
        league.Start(_clock, MaterializedParticipantSnapshots.FromMatches([match]));
        league.Complete(_clock);
        if (startDestination)
        {
            destination.Prepare(_clock);
            destination.Start(_clock, []);
        }

        competition.Prepare(_clock);
        competition.Start(_clock);
        return new ReleasableSetup(competition, league, destination, [league, destination], match);
    }

    private sealed class CupSetup(Competition competition, Stage stage, List<Match> matches)
    {
        public Competition Competition { get; } = competition;

        public Stage Stage { get; } = stage;

        public List<Match> Matches { get; } = matches;

        public Match MatchOf(string pairKey)
        {
            var fixture = Stage.FindFixtureByBracketPairKey(pairKey)!;
            return Matches.Single(match => fixture.MatchIds.Contains(match.Id));
        }
    }

    private sealed record TwoChampionships(
        Competition Competition,
        IReadOnlyList<Stage> Stages,
        IReadOnlyList<Match> Matches,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>> MatchesByStage);

    private sealed record ReleasableSetup(
        Competition Competition,
        Stage League,
        Stage Destination,
        IReadOnlyList<Stage> Stages,
        Match Match);
}
