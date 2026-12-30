// -----------------------------------------------------------------------
// <copyright file="ProgressionFromDestinationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Moq;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Application.Tests.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Scheduling;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;
using Match = MyClub.PlayUp.Domain.Matches.Match;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class ProgressionFromDestinationTests
{
    private static readonly IReadOnlyDictionary<StageId, StageStandingPenalties> NoPenalties =
        new Dictionary<StageId, StageStandingPenalties>();

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 29, 8, 0, 0, TimeSpan.Zero));

    private static Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> Summaries(Stage stage, List<Match> matches) =>
        new()
        {
            [stage.Id] =
            [
                .. matches.Select(match => new MatchSummaryRow(
                    match.Id,
                    match.StageId,
                    match.Status,
                    match.HomeEntryId,
                    match.AwayEntryId,
                    match.Result,
                    match.HasObservedLive))
            ]
        };

    private static Dictionary<StageId, IReadOnlyList<Match>> MatchesByStage(Scenario scenario)
    {
        var matches = scenario.Matches.Count > 0 ? scenario.Matches : [scenario.Match];
        var map = scenario.Stages.ToDictionary(stage => stage.Id, _ => (IReadOnlyList<Match>)[]);
        map[scenario.Source.Id] = matches;
        return map;
    }

    private static ProgressionPath PathFor(string pair, Stage destination, string kind) =>
        kind switch
        {
            "Slot" => new ProgressionPath(pair, ProgressionOutcome.Winner, PathDestination.ForSlot(destination.Id, "S1")),
            "Group" => new ProgressionPath(
                pair,
                ProgressionOutcome.Winner,
                PathDestination.ForGroup(destination.Id, destination.Groups[0].Id)),
            "Form" => new ProgressionPath(pair, ProgressionOutcome.Winner, PathDestination.ForForm(destination.Id)),
            _ => new ProgressionPath(pair, ProgressionOutcome.Winner, PathDestination.ForPopulation(destination.Id))
        };

    private static StructureStageHubSummaryDto Hub(Scenario scenario, Stage destination) =>
        StructureViewAssembler.Assemble(
                scenario.Competition,
                scenario.Stages,
                scenario.Stages.DrawsByStage(),
                NoPenalties,
                matchSummariesByStage: Summaries(scenario))
            .Stages.Single(stage => stage.StageId == destination.Id.Value);

    private static OverviewViewDto Overview(Scenario scenario) =>
        OverviewAssembler.Assemble(
            scenario.Competition,
            scenario.Stages,
            scenario.Stages.DrawsByStage(),
            MatchesByStage(scenario),
            new Dictionary<StageId, StageSchedule>(),
            NoPenalties);

    private static OverviewActionDto[] OverviewActions(Scenario scenario) =>
        Overview(scenario).AvailableActions
            .Where(action => action.Code == OverviewAssembler.ActionApplyProgression)
            .ToArray();

    private static Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> Summaries(Scenario scenario) =>
        MatchesByStage(scenario).ToDictionary(
            pair => pair.Key,
            pair => SummariesFor(pair.Value));

    private static IReadOnlyList<MatchSummaryRow> SummariesFor(IReadOnlyList<Match> matches) =>
    [
        .. matches.Select(match => new MatchSummaryRow(
            match.Id,
            match.StageId,
            match.Status,
            match.HomeEntryId,
            match.AwayEntryId,
            match.Result,
            match.HasObservedLive))
    ];

    [Theory]
    [InlineData("Slot")]
    [InlineData("Group")]
    [InlineData("Form")]
    [InlineData("Population")]
    public void Applicable_progression_is_offered_on_structure_and_overview(string kind)
    {
        var scenario = CupInto(kind);

        Hub(scenario, scenario.Destination).ApplicableProgressionSources.Should().ContainSingle()
            .Which.FixtureIds.Should().Equal(scenario.FixtureId.Value);
        OverviewActions(scenario).Should().ContainSingle()
            .Which.FixtureId.Should().Be(scenario.FixtureId.Value);
        OverviewActions(scenario)[0].MatchId.Should().Be(scenario.Match.Id.Value);
        OverviewActions(scenario)[0].StageId.Should().Be(scenario.Source.Id.Value);
    }

    [Fact]
    public void Group_full_blocks_structure_and_overview()
    {
        var scenario = CupInto("Group");
        var occupant = EntryId.New();
        var secondOccupant = EntryId.New();
        scenario.Destination.AddResolvedPopulationEntry(occupant, _clock, ResolutionProvenance.Unverified());
        scenario.Destination.AddResolvedPopulationEntry(secondOccupant, _clock, ResolutionProvenance.Unverified());
        scenario.Destination.AssignEntryToGroup(scenario.Destination.Groups[0].Id, occupant);
        scenario.Destination.AssignEntryToGroup(scenario.Destination.Groups[0].Id, secondOccupant);

        Hub(scenario, scenario.Destination).ApplicableProgressionSources.Should().BeNullOrEmpty();
        Hub(scenario, scenario.Destination).BlockedInboundSources.Should().ContainSingle(source =>
            source.Kind == "Progression"
            && source.Reasons.Any(reason => reason.Code == BlockedInboundCodes.GroupFull));
        OverviewActions(scenario).Should().BeEmpty();
    }

    [Fact]
    public void Direct_assignment_blocks_slot_progression()
    {
        var scenario = CupInto("Slot");
        var occupant = EntryId.New();
        scenario.Destination.AddResolvedPopulationEntry(occupant, _clock, ResolutionProvenance.Unverified());
        scenario.Destination.ApplyResolvedEntry(
            "S1",
            occupant,
            _clock,
            ResolutionProvenance.Direct("S1", occupant));

        Hub(scenario, scenario.Destination).ApplicableProgressionSources.Should().BeNullOrEmpty();
        OverviewActions(scenario).Should().BeEmpty();
        Hub(scenario, scenario.Destination).BlockedInboundSources.Should().Contain(source =>
            source.Kind == "Progression");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Completed_other_destination_blocks_even_when_already_filled(bool alreadyFilled)
    {
        var scenario = CupIntoTwoDestinations();
        if (alreadyFilled)
        {
            scenario.Second.AddResolvedPopulationEntry(
                scenario.Match.AwayEntryId!.Value,
                _clock,
                ResolutionProvenance.Unverified());
        }

        Complete(scenario.Second);

        Hub(scenario, scenario.Destination).ApplicableProgressionSources.Should().BeNullOrEmpty();
        Hub(scenario, scenario.Destination).BlockedInboundSources.Should().ContainSingle(source =>
            source.Kind == "Progression"
            && source.Reasons.Any(reason =>
                reason.Code == BlockedInboundCodes.DestinationCompleted
                && reason.BlockedStageName == scenario.Second.Name.Value));
        OverviewActions(scenario).Should().BeEmpty();
    }

    [Fact]
    public void Population_reapply_is_refused_after_the_expected_team_changes()
    {
        var scenario = CupInto("Population");
        ApplyProgressionOutcome.Execute(
            scenario.Source,
            scenario.FixtureId,
            [scenario.Match],
            scenario.Stages,
            _clock);
        scenario.Match.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 2)), _clock);

        Hub(scenario, scenario.Destination).ApplicableProgressionSources.Should().BeNullOrEmpty();
        OverviewActions(scenario).Should().BeEmpty();
        Overview(scenario).Situations.Should().Contain(item =>
            item.Source == NeedsAttentionAssembler.SourceProgressionPending
            || item.Source == NeedsAttentionAssembler.SourceProgressionConflict);

        var refused = async () =>
            await Executor(scenario).ApplyProgressionOutcomeAsync(scenario.Source.Id, scenario.FixtureId);
        refused.Should().ThrowAsync<ApplicationFailureException>()
            .Where(exception => exception.Code == ApplicationErrorCodes.ProgressionAlreadyApplied);
    }

    [Fact]
    public void Completed_source_cup_blocks_internal_advance_even_when_already_done()
    {
        var (competition, stage, matches) = FinishedCupTree();
        ApplyProgressionOutcome.Execute(
            stage,
            stage.FindFixtureByBracketPairKey("P1")!.Id,
            matches,
            [stage],
            _clock);
        stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(matches));
        stage.Complete(_clock);

        var overview = OverviewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            Summaries(stage, matches),
            new Dictionary<StageId, StageSchedule>(),
            NoPenalties);
        overview.AvailableActions.Should().NotContain(action =>
            action.Code == OverviewAssembler.ActionApplyProgression);
    }

    [Fact]
    public void Completed_source_without_internal_advance_still_offers_external_progression()
    {
        var scenario = CupInto("Population");
        scenario.Source.Prepare(_clock);
        scenario.Source.Start(_clock, MaterializedParticipantSnapshots.FromMatches([scenario.Match]));
        scenario.Source.Complete(_clock);

        Hub(scenario, scenario.Destination).ApplicableProgressionSources.Should().ContainSingle();
        OverviewActions(scenario).Should().ContainSingle();
    }

    [Fact]
    public void Intra_phase_conflict_hides_the_overview_action_and_keeps_the_alert()
    {
        var (competition, stage, matches) = FinishedCupTree();
        var fixture = stage.FindFixtureByBracketPairKey("P1")!;
        var nextSlot = stage.Slots.First(slot => slot.EntryId is null).SlotKey;
        var occupant = competition.Entries[^1].Id;
        stage.ApplyResolvedEntry(nextSlot, occupant, _clock, ResolutionProvenance.Unverified());

        var overview = OverviewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            Summaries(stage, matches),
            new Dictionary<StageId, StageSchedule>(),
            NoPenalties);
        overview.AvailableActions.Should().NotContain(action =>
            action.Code == OverviewAssembler.ActionApplyProgression);
        overview.Situations.Should().Contain(item =>
            item.Source == NeedsAttentionAssembler.SourceProgressionPending
            || item.Source == NeedsAttentionAssembler.SourceProgressionConflict);
        _ = fixture;
    }

    [Fact]
    public void Swiss_form_reapply_is_blocked_when_the_previous_team_occupies_a_case()
    {
        var scenario = CupIntoSwissForm();
        ApplyProgressionOutcome.Execute(
            scenario.Source,
            scenario.FixtureId,
            [scenario.Match],
            scenario.Stages,
            _clock);
        var previous = scenario.Destination.FormPathResolutions.Single().EntryId;
        var caseKey = scenario.Destination.Slots[0].SlotKey;
        scenario.Destination.AssignEntryToSlot(
            caseKey,
            previous,
            CompetitionInboundFeeds.For(scenario.Destination, scenario.Stages),
            _clock);
        scenario.Match.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 2)), _clock);

        Hub(scenario, scenario.Destination).ApplicableProgressionSources.Should().BeNullOrEmpty();
        Hub(scenario, scenario.Destination).BlockedInboundSources.Should().ContainSingle(source =>
            source.Reasons.Any(reason => reason.Code == BlockedInboundCodes.SwissPreviousTeamOccupiesSlot));
        OverviewActions(scenario).Should().BeEmpty();
    }

    [Fact]
    public void Swiss_form_reapply_stays_applicable_when_the_previous_team_left_the_cases()
    {
        var scenario = CupIntoSwissForm();
        ApplyProgressionOutcome.Execute(
            scenario.Source,
            scenario.FixtureId,
            [scenario.Match],
            scenario.Stages,
            _clock);
        scenario.Match.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 2)), _clock);

        Hub(scenario, scenario.Destination).ApplicableProgressionSources.Should().ContainSingle();
        OverviewActions(scenario).Should().ContainSingle();
    }

    [Theory]
    [InlineData(CompetitionStatus.Draft)]
    [InlineData(CompetitionStatus.Ready)]
    [InlineData(CompetitionStatus.Running)]
    public void Open_competition_statuses_offer_progression(CompetitionStatus status)
    {
        var scenario = CupInto("Population", start: false);
        if (status is CompetitionStatus.Ready or CompetitionStatus.Running)
        {
            scenario.Competition.Prepare(_clock);
        }

        if (status == CompetitionStatus.Running)
        {
            scenario.Competition.Start(_clock);
        }

        Hub(scenario, scenario.Destination).ApplicableProgressionSources.Should().ContainSingle();
        OverviewActions(scenario).Should().ContainSingle();
    }

    [Theory]
    [InlineData("Suspended")]
    [InlineData("Completed")]
    [InlineData("Archived")]
    public void Closed_competition_statuses_hide_progression_on_both_reads(string status)
    {
        var scenario = CupInto("Population");
        if (status == "Suspended")
        {
            scenario.Competition.Suspend(_clock);
        }
        else
        {
            scenario.Competition.Complete(CompletionMode.Normal, _clock);
            if (status == "Archived")
            {
                scenario.Competition.Archive(_clock);
            }
        }

        Hub(scenario, scenario.Destination).ApplicableProgressionSources.Should().BeNullOrEmpty();
        OverviewActions(scenario).Should().BeEmpty();
    }

    [Fact]
    public void One_overview_action_covers_two_destinations_of_the_same_confrontation()
    {
        var scenario = CupIntoTwoDestinations();

        var action = OverviewActions(scenario).Should().ContainSingle().Subject;
        action.FixtureIds.Should().Equal(scenario.FixtureId.Value);
        Hub(scenario, scenario.Destination).ApplicableProgressionSources.Should().ContainSingle()
            .Which.AlsoAppliesToStageNames.Should().Equal(scenario.Second.Name.Value);
        Hub(scenario, scenario.Second).ApplicableProgressionSources.Should().ContainSingle();
    }

    [Fact]
    public void Several_ready_confrontations_of_one_source_are_grouped_on_the_overview()
    {
        var scenario = TwoConfrontationsIntoPopulation();

        var action = OverviewActions(scenario).Should().ContainSingle().Subject;
        action.FixtureIds.Should().HaveCount(2);
        Hub(scenario, scenario.Destination).ApplicableProgressionSources.Should().ContainSingle()
            .Which.FixtureIds.Should().HaveCount(2);
    }

    [Fact]
    public void Team_already_in_another_destination_slot_blocks_progression()
    {
        var scenario = CupInto("Slot");
        scenario.Destination.AddSlot("S2");
        scenario.Destination.ApplyResolvedEntry(
            "S2",
            scenario.Match.HomeEntryId!.Value,
            _clock,
            ResolutionProvenance.Unverified());

        Hub(scenario, scenario.Destination).ApplicableProgressionSources.Should().BeNullOrEmpty();
        Hub(scenario, scenario.Destination).BlockedInboundSources.Should().ContainSingle(source =>
            source.Kind == "Progression"
            && source.Reasons.Any(reason => reason.Code == BlockedInboundCodes.TeamInAnotherSlot));
        OverviewActions(scenario).Should().BeEmpty();
    }

    [Fact]
    public void Completed_source_cup_blocks_internal_advance_that_is_not_yet_done()
    {
        var (competition, stage, matches) = FinishedCupTree();
        stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(matches));
        stage.Complete(_clock);

        var overview = OverviewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            Summaries(stage, matches),
            new Dictionary<StageId, StageSchedule>(),
            NoPenalties);
        overview.AvailableActions.Should().NotContain(action =>
            action.Code == OverviewAssembler.ActionApplyProgression);
    }

    [Fact]
    public void Internal_only_cup_advance_stays_on_the_overview()
    {
        var (competition, stage, matches) = FinishedCupTree();
        var overview = OverviewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            Summaries(stage, matches),
            new Dictionary<StageId, StageSchedule>(),
            NoPenalties);
        var actions = overview.AvailableActions
            .Where(action => action.Code == OverviewAssembler.ActionApplyProgression)
            .ToArray();
        actions.Should().ContainSingle();
        actions[0].FixtureId.Should().NotBeNull();
        actions[0].Params.Should().ContainKey("stageName").WhoseValue.Should().Be(stage.Name.Value);
        actions[0].Params!["alsoAdvancesInSourceCup"].Should().Be("true");
        actions[0].FixtureIds.Should().ContainSingle().Which.Should().Be(actions[0].FixtureId!.Value);
    }

    [Fact]
    public void Internal_only_cup_advances_group_per_source_on_the_overview()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var matches = new List<Match>();
        CupTreeLot3TestScaffold.Track(
            matches,
            MaterializeCupFromOccupiedSlots.Execute(
                competition,
                stage,
                stage.DrawsOf(),
                null,
                [],
                _clock,
                [stage],
                NoPenalties,
                planEntireRound: true));

        foreach (var match in matches)
        {
            match.Start(_clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        }

        var overview = OverviewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            Summaries(stage, matches),
            new Dictionary<StageId, StageSchedule>(),
            NoPenalties);
        var actions = overview.AvailableActions
            .Where(action => action.Code == OverviewAssembler.ActionApplyProgression)
            .ToArray();
        actions.Should().ContainSingle();
        actions[0].StageId.Should().Be(stage.Id.Value);
        actions[0].Params!["stageName"].Should().Be(stage.Name.Value);
        actions[0].FixtureIds.Should().NotBeNull().And.HaveCountGreaterThan(1);
        actions[0].FixtureId.Should().Be(actions[0].FixtureIds![0]);
    }

    private Scenario CupInto(string kind, bool start = true)
    {
        var competition = Competition.Create(new CompetitionName($"Cup {kind}"), SampleRegulations.Standard(), _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        var source = Cup(competition, "QF", "KO-A", "KO-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var destination = Destination(competition, "Next", kind);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules([PathFor("P1", destination, kind)]),
            _clock,
            [source, destination]);
        source.ApplyResolvedEntry("KO-A", home.Id, _clock, ResolutionProvenance.Unverified());
        source.ApplyResolvedEntry("KO-B", away.Id, _clock, ResolutionProvenance.Unverified());
        var fixture = source.AddFixture(source.Rounds[0].Id, _clock, "KO-A", "KO-B", "P1");
        var match = Finish(competition, source, fixture, home.Id, away.Id);
        if (start)
        {
            Start(competition);
        }

        return new Scenario(competition, source, destination, destination, [source, destination], fixture.Id, match, []);
    }

    private Scenario CupIntoTwoDestinations()
    {
        var competition = Competition.Create(new CompetitionName("Cup two dest"), SampleRegulations.Standard(), _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        var source = Cup(competition, "QF", "KO-A", "KO-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var first = Destination(competition, "Open", "Population");
        var second = Destination(competition, "Also", "Population");
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1", ProgressionOutcome.Winner, PathDestination.ForPopulation(first.Id)),
                new ProgressionPath("P1", ProgressionOutcome.Loser, PathDestination.ForPopulation(second.Id))
            ]),
            _clock,
            [source, first, second]);
        source.ApplyResolvedEntry("KO-A", home.Id, _clock, ResolutionProvenance.Unverified());
        source.ApplyResolvedEntry("KO-B", away.Id, _clock, ResolutionProvenance.Unverified());
        var fixture = source.AddFixture(source.Rounds[0].Id, _clock, "KO-A", "KO-B", "P1");
        var match = Finish(competition, source, fixture, home.Id, away.Id);
        Start(competition);
        return new Scenario(competition, source, first, second, [source, first, second], fixture.Id, match, []);
    }

    private Scenario CupIntoSwissForm()
    {
        var competition = Competition.Create(new CompetitionName("Cup swiss"), SampleRegulations.Standard(), _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        var source = Cup(competition, "QF", "KO-A", "KO-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(3, 4), competition.Regulation.EntryRules);
        competition.AddStage(swiss.Id, _clock);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1", ProgressionOutcome.Winner, PathDestination.ForForm(swiss.Id))
            ]),
            _clock,
            [source, swiss]);
        source.ApplyResolvedEntry("KO-A", home.Id, _clock, ResolutionProvenance.Unverified());
        source.ApplyResolvedEntry("KO-B", away.Id, _clock, ResolutionProvenance.Unverified());
        var fixture = source.AddFixture(source.Rounds[0].Id, _clock, "KO-A", "KO-B", "P1");
        var match = Finish(competition, source, fixture, home.Id, away.Id);
        Start(competition);
        return new Scenario(competition, source, swiss, swiss, [source, swiss], fixture.Id, match, []);
    }

    private Scenario TwoConfrontationsIntoPopulation()
    {
        var competition = Competition.Create(new CompetitionName("Cup two ties"), SampleRegulations.Standard(), _clock);
        var entries = new[]
        {
            competition.AddEntry(TeamId.New(), "A", _clock),
            competition.AddEntry(TeamId.New(), "B", _clock),
            competition.AddEntry(TeamId.New(), "C", _clock),
            competition.AddEntry(TeamId.New(), "D", _clock)
        };
        var source = Cup(competition, "QF", "KO-A", "KO-B", "KO-C", "KO-D");
        source.ReplaceBracketPairs(
        [
            new BracketPair("P1", "KO-A", "KO-B"),
            new BracketPair("P2", "KO-C", "KO-D")
        ]);
        var destination = Destination(competition, "Next", "Population");
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1", ProgressionOutcome.Winner, PathDestination.ForPopulation(destination.Id)),
                new ProgressionPath("P2", ProgressionOutcome.Winner, PathDestination.ForPopulation(destination.Id))
            ]),
            _clock,
            [source, destination]);
        source.ApplyResolvedEntry("KO-A", entries[0].Id, _clock, ResolutionProvenance.Unverified());
        source.ApplyResolvedEntry("KO-B", entries[1].Id, _clock, ResolutionProvenance.Unverified());
        source.ApplyResolvedEntry("KO-C", entries[2].Id, _clock, ResolutionProvenance.Unverified());
        source.ApplyResolvedEntry("KO-D", entries[3].Id, _clock, ResolutionProvenance.Unverified());
        var first = source.AddFixture(source.Rounds[0].Id, _clock, "KO-A", "KO-B", "P1");
        var second = source.AddFixture(source.Rounds[0].Id, _clock, "KO-C", "KO-D", "P2");
        var matches = new List<Match>
        {
            Finish(competition, source, first, entries[0].Id, entries[1].Id),
            Finish(competition, source, second, entries[2].Id, entries[3].Id)
        };
        Start(competition);
        return new Scenario(
            competition,
            source,
            destination,
            destination,
            [source, destination],
            first.Id,
            matches[0],
            matches);
    }

    private (Competition Competition, Stage Stage, List<Match> Matches) FinishedCupTree()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var matches = new List<Match>();
        CupTreeLot3TestScaffold.Track(
            matches,
            MaterializeCupFromOccupiedSlots.Execute(
                competition,
                stage,
                stage.DrawsOf(),
                ["P1"],
                [],
                _clock,
                [stage],
                NoPenalties));
        var match = matches.Single();
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        return (competition, stage, matches);
    }

    private UseCaseExecutor Executor(Scenario scenario)
    {
        var matches = scenario.Matches.Count > 0 ? scenario.Matches : [scenario.Match];
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Loose);
        var stageRepo = new Mock<IStageRepository>(MockBehavior.Loose);
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Loose);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Loose);
        competitions.Setup(repository => repository.GetByIdForUpdateAsync(scenario.Competition.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario.Competition);
        foreach (var stage in scenario.Stages)
        {
            stageRepo.Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(stage);
            stageRepo.Setup(repository => repository.GetCompetitionIdReadOnlyAsync(stage.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(scenario.Competition.Id);
        }

        stageRepo.Setup(repository => repository.GetByIdsForUpdateAsync(
                It.IsAny<IReadOnlyList<StageId>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario.Stages);
        matchRepo.Setup(repository => repository.ListByStageForUpdateAsync(
                It.IsAny<StageId>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((StageId id, CancellationToken _) =>
                matches.Where(match => match.StageId.Equals(id)).ToArray());
        matchRepo.Setup(repository => repository.ListByStageIdsForUpdateAsync(
                It.IsAny<IReadOnlyList<StageId>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, IReadOnlyList<Match>>());
        unitOfWork.Setup(uow => uow.ExecuteExclusiveAsync(
                scenario.Competition.Id,
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()))
            .Returns((CompetitionId _, Func<CancellationToken, Task> write, CancellationToken token) => write(token));
        unitOfWork.Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        return UseCaseExecutorTestFactory.Create(stageRepo, matchRepo, competitions, unitOfWork, _clock);
    }

    private Stage Cup(Competition competition, string name, params string[] slots)
    {
        var cup = Stage.Create(competition.Id, new StageName(name), SampleRegulations.Standard(), _clock);
        cup.AddRound("First round", _clock);
        foreach (var slot in slots)
        {
            cup.AddSlot(slot);
        }

        competition.AddStage(cup.Id, _clock);
        return cup;
    }

    private Stage Destination(Competition competition, string name, string kind)
    {
        if (kind == "Slot")
        {
            return Cup(competition, name, "S1");
        }

        var stage = Stage.Create(competition.Id, new StageName(name), SampleRegulations.Standard(), _clock);
        if (kind == "Group")
        {
            stage.AddGroup("A", 2, _clock);
            stage.AddMatchday(1, _clock);
        }
        else
        {
            stage.AddMatchday(1, _clock);
        }

        competition.AddStage(stage.Id, _clock);
        return stage;
    }

    private Match Finish(Competition competition, Stage stage, Fixture fixture, EntryId home, EntryId away)
    {
        var match = Match.Create(competition.Id, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        return match;
    }

    private void Complete(Stage stage)
    {
        stage.Prepare(_clock);
        stage.Start(_clock, []);
        stage.Complete(_clock);
    }

    private void Start(Competition competition)
    {
        competition.Prepare(_clock);
        competition.Start(_clock);
    }

    private sealed record Scenario(
        Competition Competition,
        Stage Source,
        Stage Destination,
        Stage Second,
        Stage[] Stages,
        FixtureId FixtureId,
        Match Match,
        List<Match> Matches);
}
