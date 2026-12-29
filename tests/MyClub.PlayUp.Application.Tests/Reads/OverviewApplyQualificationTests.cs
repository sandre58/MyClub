// -----------------------------------------------------------------------
// <copyright file="OverviewApplyQualificationTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class OverviewApplyQualificationTests
{
    private static readonly IReadOnlyDictionary<StageId, StageStandingPenalties> NoPenalties =
        new Dictionary<StageId, StageStandingPenalties>();

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 29, 8, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Groups_into_cup_projects_apply_qualification_on_the_source_stage()
    {
        var scenario = GroupsIntoCup();

        var actions = QualificationActions(scenario.Overview());

        actions.Should().ContainSingle()
            .Which.StageId.Should().Be(scenario.Source.Id.Value);
        actions[0].Params.Should().Contain("stageName", scenario.Source.Name.Value);
        actions[0].Guaranteed.Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Form_destination_projects_the_source_regardless_of_stage_order(bool sourceFirst)
    {
        var scenario = GroupsIntoChampionshipForm(sourceFirst);

        QualificationActions(scenario.Overview())
            .Should()
            .ContainSingle()
            .Which.StageId.Should().Be(scenario.Source.Id.Value);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Group_destination_projects_the_source_regardless_of_stage_order(bool sourceFirst)
    {
        var scenario = LeagueIntoGroups(sourceFirst);

        QualificationActions(scenario.Overview())
            .Should()
            .ContainSingle()
            .Which.StageId.Should().Be(scenario.Source.Id.Value);
    }

    [Fact]
    public void Population_destination_projects_the_source_stage()
    {
        var scenario = LeagueIntoPopulation();

        QualificationActions(scenario.Overview())
            .Should()
            .ContainSingle()
            .Which.StageId.Should().Be(scenario.Source.Id.Value);
    }

    [Fact]
    public void Swiss_source_projects_apply_qualification_on_the_swiss_stage()
    {
        var scenario = SwissIntoCup();

        QualificationActions(scenario.Overview())
            .Should()
            .ContainSingle()
            .Which.StageId.Should().Be(scenario.Source.Id.Value);
    }

    [Fact]
    public void Two_sources_into_the_same_cup_project_one_action_per_source_in_stage_order()
    {
        var scenario = TwoLeaguesIntoCup();

        var actions = QualificationActions(scenario.Overview());

        actions.Should().HaveCount(2);
        actions.Select(action => action.StageId).Should().Equal(
            scenario.First.Id.Value,
            scenario.Second.Id.Value);
        actions.Select(action => action.Params!["stageName"]).Should().Equal(
            scenario.First.Name.Value,
            scenario.Second.Name.Value);
    }

    [Fact]
    public void Applied_source_leaves_only_the_other_source_action()
    {
        var scenario = TwoLeaguesIntoCup();
        Apply(scenario.Competition, scenario.First, scenario.Stages, scenario.Matches[scenario.First.Id]);

        var actions = QualificationActions(scenario.Overview());

        actions.Should().ContainSingle()
            .Which.StageId.Should().Be(scenario.Second.Id.Value);
    }

    [Fact]
    public void One_source_feeding_two_destinations_projects_a_single_action()
    {
        var scenario = LeagueIntoTwoCups();

        QualificationActions(scenario.Overview())
            .Should()
            .ContainSingle()
            .Which.StageId.Should().Be(scenario.Source.Id.Value);
    }

    [Fact]
    public void Completed_destination_hides_the_action_and_keeps_the_attention()
    {
        var scenario = LeagueIntoCup();
        scenario.Destination.Prepare(_clock);
        scenario.Destination.Start(_clock, []);
        scenario.Destination.Complete(_clock);

        var view = scenario.Overview();

        QualificationActions(view).Should().BeEmpty();
        view.Situations.Should().Contain(item =>
            item.Source == NeedsAttentionAssembler.SourceQualificationPending);
    }

    [Fact]
    public void Slot_occupied_by_another_team_hides_the_action()
    {
        var scenario = LeagueIntoCup();
        var occupant = scenario.Entries[1];
        scenario.Destination.AddResolvedPopulationEntry(occupant, _clock, ResolutionProvenance.Unverified());
        scenario.Destination.ApplyResolvedEntry("S1", occupant, _clock, ResolutionProvenance.Unverified());

        QualificationActions(scenario.Overview()).Should().BeEmpty();
        scenario.Attention().Items.Should().Contain(item =>
            item.Source == NeedsAttentionAssembler.SourceQualificationConflict);
    }

    [Fact]
    public void Direct_slot_assignment_hides_the_action()
    {
        var scenario = LeagueIntoCup();
        var occupant = scenario.Entries[1];
        scenario.Destination.AddResolvedPopulationEntry(occupant, _clock, ResolutionProvenance.Unverified());
        scenario.Destination.AssignEntryToSlot(
            "S1",
            occupant,
            CompetitionInboundFeeds.For(scenario.Destination, scenario.Destination),
            _clock);

        QualificationActions(scenario.Overview()).Should().BeEmpty();
        scenario.Attention().Items.Should().Contain(item =>
            item.Source == NeedsAttentionAssembler.SourceQualificationConflict);
    }

    [Fact]
    public void Team_already_in_another_destination_group_hides_the_action()
    {
        var scenario = LeagueIntoGroups(sourceFirst: true);
        var qualified = scenario.Entries[0];
        scenario.Destination.AddResolvedPopulationEntry(qualified, _clock, ResolutionProvenance.Unverified());
        scenario.Destination.AssignEntryToGroup(scenario.OtherGroupId, qualified);

        QualificationActions(scenario.Overview()).Should().BeEmpty();
    }

    [Fact]
    public void Full_destination_group_hides_the_action()
    {
        var scenario = LeagueIntoGroups(
            sourceFirst: true,
            destinationCapacity: 2,
            heldGroupEntries: 2);

        QualificationActions(scenario.Overview()).Should().BeEmpty();
    }

    [Fact]
    public void Form_already_applied_with_another_team_still_projects_the_action()
    {
        var scenario = LeagueIntoSwissForm();
        Apply(scenario.Competition, scenario.Source, scenario.Stages, scenario.Matches);
        scenario.Matches[0].CorrectMatchResult(
            new MatchResult(ResultType.Played, new Score(0, 2)),
            _clock);

        QualificationActions(scenario.Overview())
            .Should()
            .ContainSingle()
            .Which.StageId.Should().Be(scenario.Source.Id.Value);
    }

    [Fact]
    public void Population_already_applied_then_result_corrected_hides_the_action()
    {
        var scenario = LeagueIntoPopulation();
        Apply(scenario.Competition, scenario.Source, scenario.Stages, scenario.Matches);
        CorrectLeagueSoSecondWins(scenario);

        QualificationActions(scenario.Overview()).Should().BeEmpty();
        scenario.Attention().Items.Should().Contain(item =>
            item.Source == NeedsAttentionAssembler.SourceQualificationPending
            || item.Source == NeedsAttentionAssembler.SourceResolutionPerime);
    }

    [Fact]
    public void Group_already_applied_then_result_corrected_hides_the_action()
    {
        var scenario = LeagueIntoGroups(sourceFirst: true);
        Apply(scenario.Competition, scenario.Source, scenario.Stages, scenario.Matches);
        CorrectLeagueSoSecondWins(scenario);

        QualificationActions(scenario.Overview()).Should().BeEmpty();
    }

    [Fact]
    public void Applied_qualification_after_withdrawal_does_not_project_a_new_action()
    {
        var scenario = LeagueIntoCup();
        Apply(scenario.Competition, scenario.Source, scenario.Stages, scenario.Matches);
        WithdrawEntry.Execute(
            scenario.Competition,
            scenario.Entries[0],
            scenario.Stages,
            scenario.Matches,
            _clock);

        QualificationActions(scenario.Overview()).Should().BeEmpty();
    }

    [Fact]
    public void Mixed_source_with_completed_destination_and_open_path_hides_the_action()
    {
        var scenario = LeagueIntoTwoCups();
        scenario.FirstDestination.Prepare(_clock);
        scenario.FirstDestination.Start(_clock, []);
        scenario.FirstDestination.Complete(_clock);

        QualificationActions(scenario.Overview()).Should().BeEmpty();
        scenario.Attention().Items.Should().Contain(item =>
            item.Source == NeedsAttentionAssembler.SourceQualificationPending);
    }

    [Fact]
    public void Mixed_source_with_pending_and_conflict_paths_hides_the_action()
    {
        var scenario = LeagueIntoCupTwoSlots();
        var occupant = scenario.Entries[1];
        scenario.Destination.AddResolvedPopulationEntry(occupant, _clock, ResolutionProvenance.Unverified());
        scenario.Destination.ApplyResolvedEntry("S1", occupant, _clock, ResolutionProvenance.Unverified());

        QualificationActions(scenario.Overview()).Should().BeEmpty();
    }

    [Fact]
    public void Hidden_qualification_action_keeps_the_situation_actionable()
    {
        var scenario = LeagueIntoCup();
        scenario.Destination.Prepare(_clock);
        scenario.Destination.Start(_clock, []);
        scenario.Destination.Complete(_clock);

        var situation = scenario.Overview().Situations.Should()
            .ContainSingle(item => item.Source == NeedsAttentionAssembler.SourceQualificationPending)
            .Subject;
        situation.Actionable.Should().BeTrue();
        situation.ActionCode.Should().Be(OverviewAssembler.ActionApplyQualification);
        QualificationActions(scenario.Overview()).Should().BeEmpty();
    }

    [Fact]
    public void Draft_competition_uses_apply_qualification_as_next_action_when_no_progression_is_pending()
    {
        var scenario = LeagueIntoCup(startCompetition: false);

        var view = scenario.Overview();

        view.Status.Should().Be(CompetitionStatus.Draft);
        QualificationActions(view).Should().ContainSingle();
        view.NaturalProgression!.Code.Should().Be(OverviewAssembler.ActionApplyQualification);
    }

    private static OverviewActionDto[] QualificationActions(OverviewViewDto view) =>
        [.. view.AvailableActions.Where(action => action.Code == OverviewAssembler.ActionApplyQualification)];

    private static QualificationPath SlotPath(int order, int position, StageId destinationId, string slot) =>
        new(
            order,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, position),
            PathDestination.ForSlot(destinationId, slot));

    private void Apply(
        Competition competition,
        Stage source,
        Stage[] stages,
        IReadOnlyList<Match> matches)
    {
        var standings = PhaseStandings.From(competition, source, matches, NoPenalties);
        var (overall, groups) = standings.ForQualification();
        ApplyQualification.Execute(source, overall, groups, matches, stages, NoPenalties, _clock);
    }

    private Scenario LeagueIntoCup(bool startCompetition = true)
    {
        var competition = CreateCompetition.Execute("League cup", _clock);
        var entries = AddTeams(competition, 2);
        var league = Championship(competition, "League");
        var cup = Cup(competition, "Cup", "S1");
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(cup.Id, "S1"))
            ]),
            _clock);
        var matches = PlayLeague(league, entries);
        StartIfNeeded(competition, startCompetition);
        return new Scenario(competition, league, cup, [league, cup], entries, matches, this);
    }

    private Scenario LeagueIntoCupTwoSlots()
    {
        var competition = CreateCompetition.Execute("League two slots", _clock);
        var entries = AddTeams(competition, 2);
        var league = Championship(competition, "League");
        var cup = Cup(competition, "Cup", "S1", "S2");
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                SlotPath(1, 1, cup.Id, "S1"),
                SlotPath(2, 2, cup.Id, "S2")
            ]),
            _clock);
        var matches = PlayLeague(league, entries);
        StartIfNeeded(competition, true);
        return new Scenario(competition, league, cup, [league, cup], entries, matches, this);
    }

    private TwoDestinationScenario LeagueIntoTwoCups()
    {
        var competition = CreateCompetition.Execute("League two cups", _clock);
        var entries = AddTeams(competition, 2);
        var league = Championship(competition, "League");
        var first = Cup(competition, "Cup A", "S1");
        var second = Cup(competition, "Cup B", "S1");
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                SlotPath(1, 1, first.Id, "S1"),
                SlotPath(2, 2, second.Id, "S1")
            ]),
            _clock);
        var matches = PlayLeague(league, entries);
        StartIfNeeded(competition, true);
        return new TwoDestinationScenario(
            competition,
            league,
            first,
            second,
            [league, first, second],
            entries,
            matches,
            this);
    }

    private Scenario LeagueIntoPopulation()
    {
        var competition = CreateCompetition.Execute("League population", _clock);
        var entries = AddTeams(competition, 2);
        var league = Championship(competition, "League");
        var champ = Championship(competition, "Next");
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(champ.Id))
            ]),
            _clock);
        var matches = PlayLeague(league, entries);
        StartIfNeeded(competition, true);
        return new Scenario(competition, league, champ, [league, champ], entries, matches, this);
    }

    private GroupScenario LeagueIntoGroups(
        bool sourceFirst,
        int destinationCapacity = 4,
        int heldGroupEntries = 0)
    {
        var competition = CreateCompetition.Execute("League groups", _clock);
        var entries = AddTeams(competition, 2);
        var held = heldGroupEntries == 0 ? [] : AddTeams(competition, heldGroupEntries, "H");
        var league = Championship(competition, "League");
        var groups = Stage.Create(competition.Id, new StageName("Poules"), SampleRegulations.Standard(), _clock);
        var target = groups.AddGroup("A", destinationCapacity, _clock);
        var other = groups.AddGroup("B", destinationCapacity, _clock);
        groups.AddMatchday(1, _clock);
        competition.AddStage(groups.Id, _clock);
        foreach (var entry in held)
        {
            groups.AssignEntryToGroup(target.Id, entry);
        }

        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForGroup(groups.Id, target.Id))
            ]),
            _clock);
        var matches = PlayLeague(league, entries);
        StartIfNeeded(competition, true);
        Stage[] stages = sourceFirst ? [league, groups] : [groups, league];
        return new GroupScenario(
            competition,
            league,
            groups,
            stages,
            entries,
            matches,
            target.Id,
            other.Id,
            this);
    }

    private Scenario GroupsIntoCup()
    {
        var competition = CreateCompetition.Execute("Groups cup", _clock);
        var source = Stage.Create(competition.Id, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        source.AddMatchday(1, _clock);
        competition.AddStage(source.Id, _clock);
        var cup = Cup(competition, "Cup", "S1", "S2");
        var group = source.AddGroup("A", _clock);
        var teams = AddTeams(competition, 2);
        foreach (var team in teams)
        {
            source.AssignEntryToGroup(group.Id, team);
        }

        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(cup.Id, "S1")),
                new QualificationPath(
                    2,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Position, 2),
                    PathDestination.ForSlot(cup.Id, "S2"))
            ]),
            _clock);
        var matches = PlayLeague(source, teams);
        StartIfNeeded(competition, true);
        return new Scenario(competition, source, cup, [source, cup], teams, matches, this);
    }

    private Scenario GroupsIntoChampionshipForm(bool sourceFirst)
    {
        var competition = CreateCompetition.Execute("Groups form", _clock);
        var source = Stage.Create(competition.Id, new StageName("Poules"), SampleRegulations.Standard(), _clock);
        var groupA = source.AddGroup("A", _clock);
        var groupB = source.AddGroup("B", _clock);
        source.AddMatchday(1, _clock);
        competition.AddStage(source.Id, _clock);
        var champ = Championship(competition, "Championnat");
        var teams = AddTeams(competition, 4);
        source.AssignEntryToGroup(groupA.Id, teams[0]);
        source.AssignEntryToGroup(groupA.Id, teams[1]);
        source.AssignEntryToGroup(groupB.Id, teams[2]);
        source.AssignEntryToGroup(groupB.Id, teams[3]);
        source.ReplaceQualificationRules(
            QualificationRules.FromIntents(
            [
                new QualificationIntent(
                    IntentId.New(),
                    1,
                    QualificationIntentSourceKind.EachGroup,
                    1,
                    1,
                    champ.Id,
                    destinationForm: true)
            ],
            [groupA.Id, groupB.Id]),
            _clock);
        var matches = new List<Match>();
        matches.AddRange(PlayPair(source, teams[0], teams[1]));
        matches.AddRange(PlayPair(source, teams[2], teams[3]));
        StartIfNeeded(competition, true);
        Stage[] stages = sourceFirst ? [source, champ] : [champ, source];
        return new Scenario(competition, source, champ, stages, teams, matches, this);
    }

    private Scenario SwissIntoCup()
    {
        var competition = CreateCompetition.Execute("Swiss cup", _clock);
        var entries = AddTeams(competition, 2);
        var swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(1, 2), competition.Regulation.EntryRules);
        swiss.ReplaceManualEntries(entries, _clock);
        swiss.AddMatchday(1, _clock);
        competition.AddStage(swiss.Id, _clock);
        var cup = Cup(competition, "Cup", "S1");
        swiss.ReplaceQualificationRules(
            new QualificationRules([SlotPath(1, 1, cup.Id, "S1")]),
            _clock);
        var matches = PlayAttachedSwiss(swiss, entries);
        StartIfNeeded(competition, true);
        return new Scenario(competition, swiss, cup, [swiss, cup], entries, matches, this);
    }

    private Scenario LeagueIntoSwissForm()
    {
        var competition = CreateCompetition.Execute("League swiss form", _clock);
        var entries = AddTeams(competition, 2);
        var league = Championship(competition, "League");
        var swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(3, 4), competition.Regulation.EntryRules);
        competition.AddStage(swiss.Id, _clock);
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForForm(swiss.Id))
            ]),
            _clock);
        var matches = PlayLeague(league, entries);
        StartIfNeeded(competition, true);
        return new Scenario(competition, league, swiss, [league, swiss], entries, matches, this);
    }

    private TwoSourceScenario TwoLeaguesIntoCup()
    {
        var competition = CreateCompetition.Execute("Two leagues", _clock);
        var firstTeams = AddTeams(competition, 2, "A");
        var secondTeams = AddTeams(competition, 2, "B");
        var first = Championship(competition, "L1");
        var second = Championship(competition, "L2");
        var cup = Cup(competition, "Cup", "S1", "S2");
        first.ReplaceQualificationRules(
            new QualificationRules([SlotPath(1, 1, cup.Id, "S1")]),
            _clock);
        second.ReplaceQualificationRules(
            new QualificationRules([SlotPath(1, 1, cup.Id, "S2")]),
            _clock);
        var firstMatches = PlayLeague(first, firstTeams);
        var secondMatches = PlayLeague(second, secondTeams);
        StartIfNeeded(competition, true);
        return new TwoSourceScenario(
            competition,
            first,
            second,
            cup,
            [first, second, cup],
            new Dictionary<StageId, IReadOnlyList<Match>>
            {
                [first.Id] = firstMatches,
                [second.Id] = secondMatches
            },
            this);
    }

    private void CorrectLeagueSoSecondWins(Scenario scenario)
    {
        scenario.Matches[0].CorrectMatchResult(
            new MatchResult(ResultType.Played, new Score(0, 3)),
            _clock);
    }

    private void CorrectLeagueSoSecondWins(GroupScenario scenario)
    {
        scenario.Matches[0].CorrectMatchResult(
            new MatchResult(ResultType.Played, new Score(0, 3)),
            _clock);
    }

    private Stage Championship(Competition competition, string name)
    {
        var stage = Stage.Create(competition.Id, new StageName(name), SampleRegulations.Standard(), _clock);
        stage.AddMatchday(1, _clock);
        competition.AddStage(stage.Id, _clock);
        return stage;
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

    private EntryId[] AddTeams(Competition competition, int count, string prefix = "T")
    {
        var ids = new EntryId[count];
        for (var index = 0; index < count; index++)
        {
            ids[index] = AddEntry.Execute(competition, $"{prefix}{index}", _clock).Id;
        }

        return ids;
    }

    private List<Match> PlayAttachedSwiss(Stage swiss, EntryId[] entries)
    {
        var matchday = swiss.Matchdays[0];
        var fixture = swiss.AddFixture(matchday.Id, _clock);
        var match = Match.Create(swiss.CompetitionId, swiss.Id, entries[0], entries[1], _clock);
        swiss.AttachMatch(fixture.Id, match.Id, 1, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        return [match];
    }

    private List<Match> PlayLeague(Stage stage, EntryId[] entries)
    {
        var matches = new List<Match>();
        for (var home = 0; home < entries.Length; home++)
        {
            for (var away = home + 1; away < entries.Length; away++)
            {
                matches.AddRange(PlayPair(stage, entries[home], entries[away], entries.Length - home));
            }
        }

        return matches;
    }

    private List<Match> PlayPair(Stage stage, EntryId home, EntryId away, int homeGoals = 2)
    {
        var match = Match.Create(stage.CompetitionId, stage.Id, home, away, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(homeGoals, 0)), _clock);
        return [match];
    }

    private void StartIfNeeded(Competition competition, bool startCompetition)
    {
        if (!startCompetition)
        {
            return;
        }

        competition.Prepare(_clock);
        competition.Start(_clock);
    }

    private sealed class Scenario
    {
        public Scenario(
            Competition competition,
            Stage source,
            Stage destination,
            Stage[] stages,
            EntryId[] entries,
            List<Match> matches,
            OverviewApplyQualificationTests owner)
        {
            Competition = competition;
            Source = source;
            Destination = destination;
            Stages = stages;
            Entries = entries;
            Matches = matches;
            _ = owner;
        }

        public Competition Competition { get; }

        public Stage Source { get; }

        public Stage Destination { get; }

        public Stage[] Stages { get; }

        public EntryId[] Entries { get; }

        public List<Match> Matches { get; }

        public OverviewViewDto Overview() =>
            OverviewAssembler.Assemble(
                Competition,
                Stages,
                Stages.DrawsByStage(),
                MatchesByStage(),
                new Dictionary<StageId, StageSchedule>(),
                NoPenalties);

        public NeedsAttentionDto Attention() =>
            NeedsAttentionAssembler.Assemble(
                Competition,
                Stages,
                Stages.DrawsByStage(),
                MatchesByStage(),
                NoPenalties);

        private Dictionary<StageId, IReadOnlyList<Match>> MatchesByStage()
        {
            var map = Stages.ToDictionary(stage => stage.Id, _ => (IReadOnlyList<Match>)[]);
            map[Source.Id] = Matches;
            return map;
        }
    }

    private sealed class GroupScenario
    {
        public GroupScenario(
            Competition competition,
            Stage source,
            Stage destination,
            Stage[] stages,
            EntryId[] entries,
            List<Match> matches,
            GroupId targetGroupId,
            GroupId otherGroupId,
            OverviewApplyQualificationTests owner)
        {
            Competition = competition;
            Source = source;
            Destination = destination;
            Stages = stages;
            Entries = entries;
            Matches = matches;
            TargetGroupId = targetGroupId;
            OtherGroupId = otherGroupId;
            _ = owner;
        }

        public Competition Competition { get; }

        public Stage Source { get; }

        public Stage Destination { get; }

        public Stage[] Stages { get; }

        public EntryId[] Entries { get; }

        public List<Match> Matches { get; }

        public GroupId TargetGroupId { get; }

        public GroupId OtherGroupId { get; }

        public OverviewViewDto Overview() =>
            OverviewAssembler.Assemble(
                Competition,
                Stages,
                Stages.DrawsByStage(),
                MatchesByStage(),
                new Dictionary<StageId, StageSchedule>(),
                NoPenalties);

        private Dictionary<StageId, IReadOnlyList<Match>> MatchesByStage()
        {
            var map = Stages.ToDictionary(stage => stage.Id, _ => (IReadOnlyList<Match>)[]);
            map[Source.Id] = Matches;
            return map;
        }
    }

    private sealed class TwoDestinationScenario
    {
        public TwoDestinationScenario(
            Competition competition,
            Stage source,
            Stage firstDestination,
            Stage secondDestination,
            Stage[] stages,
            EntryId[] entries,
            List<Match> matches,
            OverviewApplyQualificationTests owner)
        {
            Competition = competition;
            Source = source;
            FirstDestination = firstDestination;
            SecondDestination = secondDestination;
            Stages = stages;
            Entries = entries;
            Matches = matches;
            _ = owner;
        }

        public Competition Competition { get; }

        public Stage Source { get; }

        public Stage FirstDestination { get; }

        public Stage SecondDestination { get; }

        public Stage[] Stages { get; }

        public EntryId[] Entries { get; }

        public List<Match> Matches { get; }

        public OverviewViewDto Overview() =>
            OverviewAssembler.Assemble(
                Competition,
                Stages,
                Stages.DrawsByStage(),
                new Dictionary<StageId, IReadOnlyList<Match>>
                {
                    [Source.Id] = Matches,
                    [FirstDestination.Id] = [],
                    [SecondDestination.Id] = []
                },
                new Dictionary<StageId, StageSchedule>(),
                NoPenalties);

        public NeedsAttentionDto Attention() =>
            NeedsAttentionAssembler.Assemble(
                Competition,
                Stages,
                Stages.DrawsByStage(),
                new Dictionary<StageId, IReadOnlyList<Match>>
                {
                    [Source.Id] = Matches,
                    [FirstDestination.Id] = [],
                    [SecondDestination.Id] = []
                },
                NoPenalties);
    }

    private sealed class TwoSourceScenario
    {
        public TwoSourceScenario(
            Competition competition,
            Stage first,
            Stage second,
            Stage cup,
            Stage[] stages,
            Dictionary<StageId, IReadOnlyList<Match>> matches,
            OverviewApplyQualificationTests owner)
        {
            Competition = competition;
            First = first;
            Second = second;
            Cup = cup;
            Stages = stages;
            Matches = matches;
            _ = owner;
        }

        public Competition Competition { get; }

        public Stage First { get; }

        public Stage Second { get; }

        public Stage Cup { get; }

        public Stage[] Stages { get; }

        public Dictionary<StageId, IReadOnlyList<Match>> Matches { get; }

        public OverviewViewDto Overview() =>
            OverviewAssembler.Assemble(
                Competition,
                Stages,
                Stages.DrawsByStage(),
                MatchesWithEmptyCup(),
                new Dictionary<StageId, StageSchedule>(),
                NoPenalties);

        private Dictionary<StageId, IReadOnlyList<Match>> MatchesWithEmptyCup()
        {
            var map = new Dictionary<StageId, IReadOnlyList<Match>>(Matches)
            {
                [Cup.Id] = []
            };
            return map;
        }
    }
}
