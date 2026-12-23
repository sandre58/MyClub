// -----------------------------------------------------------------------
// <copyright file="StageReadinessAlignmentTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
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

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// The announced Prepare / Start state matches the outcome of the command.
/// </summary>
public sealed class StageReadinessAlignmentTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 10, 14, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(CompetitionStatus.Running)]
    [InlineData(CompetitionStatus.Suspended)]
    public void Lone_Draft_phase_of_a_live_competition_can_be_prepared(CompetitionStatus status)
    {
        var competition = CreateCompetition.Execute("lone draft", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);
        var stage = AddCompetitionStage.Execute(competition, StructureIntent.Championship("League"), _clock);
        GoLive(competition, status);

        var transition = Transition(competition, stage);
        var command = () => PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        transition.Code.Should().Be(OverviewAssembler.ActionPrepareStage);
        transition.Enabled.Should().BeTrue();
        Offered(competition, stage, OverviewAssembler.ActionPrepareStage).Should().BeTrue();
        command.Should().NotThrow();
    }

    [Theory]
    [InlineData(CompetitionStatus.Running)]
    [InlineData(CompetitionStatus.Suspended)]
    public void Lone_Ready_phase_of_a_live_competition_can_be_started(CompetitionStatus status)
    {
        var competition = CreateCompetition.Execute("lone ready", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);
        var stage = AddCompetitionStage.Execute(competition, StructureIntent.Championship("League"), _clock);
        stage.ReplaceManualEntries([.. competition.Entries.Select(entry => entry.Id)], _clock);
        stage.Prepare(_clock);
        var created = MaterializeMatches.Execute(competition, stage, stage.DrawsOf(), [], _clock, [stage]).CreatedMatches;
        var summaries = StageStartReadinessGuard.ToSummaryRows(created);
        GoLive(competition, status);

        var transition = Transition(competition, stage, summaries);
        var command = () => Start(competition, stage, summaries);

        transition.Code.Should().Be(OverviewAssembler.ActionStartStage);
        transition.Enabled.Should().BeTrue();
        Offered(competition, stage, OverviewAssembler.ActionStartStage, summaries).Should().BeTrue();
        command.Should().NotThrow();
    }

    [Fact]
    public void Draft_phase_without_structure_is_neither_announced_nor_accepted()
    {
        var competition = CreateCompetition.Execute("no structure", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        var stage = Stage.Create(competition.Id, new StageName("Empty"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);

        var command = () => PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        Transition(competition, stage).Enabled.Should().BeFalse();
        Offered(competition, stage, OverviewAssembler.ActionPrepareStage).Should().BeFalse();
        command.Should().Throw<DomainException>();
    }

    [Fact]
    public void Ready_phase_with_missing_matches_is_neither_announced_nor_accepted()
    {
        var situation = TestCompetition.Create("unmaterialized", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Championship())
            .PreparePrimaryStage();
        var stage = situation.RequirePrimaryStage();

        var command = () => Start(situation.Competition, stage, []);

        Transition(situation.Competition, stage).Enabled.Should().BeFalse();
        Offered(situation.Competition, stage, OverviewAssembler.ActionStartStage).Should().BeFalse();
        command.Should().Throw<ApplicationFailureException>();
    }

    [Fact]
    public void Cup_phase_with_an_invalid_entry_bracket_is_neither_announced_nor_accepted()
    {
        var competition = CreateCompetition.Execute("invalid cup", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);
        var stage = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        _ = stage.AddRound("QF", null, _clock);
        _ = stage.AddRound("SF", null, _clock);
        stage.AddSlot("QF-A");
        stage.AddSlot("QF-B");
        stage.AddSlot("SF1-A");

        var command = () => PrepareStage.EnsureReady(competition, stage, new[] { stage }.DrawsByStage(), [stage]);

        Transition(competition, stage).Enabled.Should().BeFalse();
        Offered(competition, stage, OverviewAssembler.ActionPrepareStage).Should().BeFalse();
        command.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CupBracketNotPowerOfTwo);
        stage.Status.Should().Be(StageStatus.Draft);
    }

    private static void Start(Competition competition, Stage stage, IReadOnlyList<Application.Abstractions.MatchSummaryRow> summaries)
    {
        StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            competition,
            summaries,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
    }

    private static StructureStageLifecycleTransitionDto Transition(
        Competition competition,
        Stage stage,
        IReadOnlyList<Application.Abstractions.MatchSummaryRow>? summaries = null) =>
        StructureViewAssembler.Assemble(
                competition,
                [stage],
                new[] { stage }.DrawsByStage(),
                new Dictionary<StageId, StageStandingPenalties>(),
                matchSummariesByStage: Rows(stage, summaries))
            .Stages.Single().Lifecycle!.Transition;

    private static bool Offered(
        Competition competition,
        Stage stage,
        string code,
        IReadOnlyList<Application.Abstractions.MatchSummaryRow>? summaries = null) =>
        OverviewAssembler.Assemble(
                competition,
                [stage],
                new[] { stage }.DrawsByStage(),
                Rows(stage, summaries),
                new Dictionary<StageId, StageSchedule>(),
                new Dictionary<StageId, StageStandingPenalties>())
            .AvailableActions.Any(action => action.Code == code && action.StageId == stage.Id.Value);

    private static Dictionary<StageId, IReadOnlyList<Application.Abstractions.MatchSummaryRow>> Rows(
        Stage stage,
        IReadOnlyList<Application.Abstractions.MatchSummaryRow>? summaries) =>
        new() { [stage.Id] = summaries ?? [] };

    private void GoLive(Competition competition, CompetitionStatus status)
    {
        competition.Prepare(_clock);
        competition.Start(_clock);
        if (status == CompetitionStatus.Suspended)
        {
            competition.Suspend(_clock);
        }
    }
}
