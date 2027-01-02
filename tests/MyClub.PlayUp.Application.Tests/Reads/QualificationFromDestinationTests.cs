// -----------------------------------------------------------------------
// <copyright file="QualificationFromDestinationTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Scheduling;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;
using MyClub.PlayUp.TestKit;
using Xunit;
using Match = MyClub.PlayUp.Domain.Matches.Match;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class QualificationFromDestinationTests
{
    private static readonly IReadOnlyDictionary<StageId, StageStandingPenalties> NoPenalties =
        new Dictionary<StageId, StageStandingPenalties>();

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 29, 8, 0, 0, TimeSpan.Zero));

    private static Dictionary<StageId, IReadOnlyList<Match>> MatchesByStage(
        Stage[] stages,
        StageId sourceId,
        List<Match> matches)
    {
        var map = stages.ToDictionary(stage => stage.Id, _ => (IReadOnlyList<Match>)[]);
        map[sourceId] = matches;
        return map;
    }

    private static Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> Summaries(
        Stage[] stages,
        StageId sourceId,
        List<Match> matches) =>
        MatchesByStage(stages, sourceId, matches).ToDictionary(
            pair => pair.Key,
            pair => SummariesFor(pair.Value));

    private static IReadOnlyList<MatchSummaryRow> SummariesFor(IReadOnlyList<Match> matches)
    {
        return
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
    }

    private static Dictionary<StageId, IReadOnlyList<MatchAttentionSlice>> Slices(
        Stage source,
        List<Match> matches) =>
        new()
        {
            [source.Id] = matches.Select(MatchAttentionSlice.FromMatch).ToArray()
        };

    private static QualificationPath SlotPath(int order, int position, StageId destination, string slot) =>
        new(
            order,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, position),
            PathDestination.ForSlot(destination, slot));

    private static QualificationPath PathFor(int order, int position, Stage destination, string kind, string slot) =>
        kind switch
        {
            "Slot" => SlotPath(order, position, destination.Id, slot),
            "Group" => new QualificationPath(
                order,
                QualificationSource.Overall(),
                new QualificationSelection(SelectionMode.Position, position),
                PathDestination.ForGroup(destination.Id, destination.Groups[0].Id)),
            "Form" => new QualificationPath(
                order,
                QualificationSource.Overall(),
                new QualificationSelection(SelectionMode.Position, position),
                PathDestination.ForForm(destination.Id)),
            _ => new QualificationPath(
                order,
                QualificationSource.Overall(),
                new QualificationSelection(SelectionMode.Position, position),
                PathDestination.ForPopulation(destination.Id))
        };

    private static OverviewActionDto[] QualificationActions(Scenario scenario) =>
        OverviewAssembler.Assemble(
                scenario.Competition,
                scenario.Stages,
                scenario.Stages.DrawsByStage(),
                MatchesByStage(scenario.Stages, scenario.Source.Id, scenario.Matches),
                new Dictionary<StageId, StageSchedule>(),
                NoPenalties)
            .AvailableActions.Where(action => action.Code == OverviewAssembler.ActionApplyQualification)
            .ToArray();

    private static OverviewActionDto[] QualificationActions(TwoDestinationScenario scenario) =>
        OverviewAssembler.Assemble(
                scenario.Competition,
                scenario.Stages,
                scenario.Stages.DrawsByStage(),
                MatchesByStage(scenario.Stages, scenario.Source.Id, scenario.Matches),
                new Dictionary<StageId, StageSchedule>(),
                NoPenalties)
            .AvailableActions.Where(action => action.Code == OverviewAssembler.ActionApplyQualification)
            .ToArray();

    private static StructureStageHubSummaryDto Hub(Scenario scenario, Stage destination) =>
        StructureViewAssembler.Assemble(
                scenario.Competition,
                scenario.Stages,
                scenario.Stages.DrawsByStage(),
                NoPenalties,
                matchSummariesByStage: Summaries(scenario.Stages, scenario.Source.Id, scenario.Matches))
            .Stages.Single(stage => stage.StageId == destination.Id.Value);

    private static StructureStageHubSummaryDto Hub(TwoDestinationScenario scenario, Stage destination) =>
        StructureViewAssembler.Assemble(
                scenario.Competition,
                scenario.Stages,
                scenario.Stages.DrawsByStage(),
                NoPenalties,
                matchSummariesByStage: Summaries(scenario.Stages, scenario.Source.Id, scenario.Matches))
            .Stages.Single(stage => stage.StageId == destination.Id.Value);

    [Theory]
    [InlineData(MatchStatus.Scheduled)]
    [InlineData(MatchStatus.Live)]
    [InlineData(MatchStatus.Postponed)]
    public void Open_championship_match_blocks_read_and_command(MatchStatus status)
    {
        var scenario = LeagueIntoCup(compose: true);
        var open = Match.Create(
            scenario.Competition.Id,
            scenario.Source.Id,
            scenario.Entries[0],
            scenario.Entries[1],
            _clock);
        if (status == MatchStatus.Live)
        {
            open.Start(_clock);
        }
        else if (status == MatchStatus.Postponed)
        {
            open.Postpone(_clock);
        }

        QualificationApplyReadiness.HasIncompleteMatches(
                scenario.Competition,
                scenario.Source,
                [open])
            .Should()
            .BeTrue();
        QualificationActions(scenario with { Matches = [open] }).Should().BeEmpty();
    }

    [Fact]
    public void Cancelled_championship_match_does_not_block_when_planned_pair_exists()
    {
        var scenario = LeagueIntoCup(compose: true);
        var cancelled = Match.Create(
            scenario.Competition.Id,
            scenario.Source.Id,
            scenario.Entries[0],
            scenario.Entries[1],
            _clock);
        cancelled.Cancel(_clock);

        QualificationApplyReadiness.HasIncompleteMatches(
                scenario.Competition,
                scenario.Source,
                [cancelled])
            .Should()
            .BeFalse();
    }

    [Fact]
    public void Missing_planned_championship_pair_blocks_read()
    {
        var scenario = LeagueIntoCup(compose: true, teams: 3, playedPairs: 1);

        QualificationApplyReadiness.HasIncompleteMatches(
                scenario.Competition,
                scenario.Source,
                scenario.Matches)
            .Should()
            .BeTrue();
        QualificationActions(scenario).Should().BeEmpty();
        Hub(scenario, scenario.Destination).BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().Contain(reason =>
                reason.Code == BlockedInboundCodes.SourceMatchesIncomplete);
    }

    [Fact]
    public void Incomplete_group_with_played_present_matches_does_not_block()
    {
        var competition = CreateCompetition.Execute("Incomplete group", _clock);
        var source = Stage.Create(competition.Id, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        source.AddMatchday(1, _clock);
        competition.AddStage(source.Id, _clock);
        var cup = Cup(competition, "Cup", "S1");
        var group = source.AddGroup("A", 4, _clock);
        var teams = AddTeams(competition, 2);
        source.AssignEntryToGroup(group.Id, teams[0]);
        source.AssignEntryToGroup(group.Id, teams[1]);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(cup.Id, "S1"))
            ]),
            _clock);
        var matches = PlayPair(source, teams[0], teams[1]);
        Start(competition);

        QualificationApplyReadiness.HasIncompleteMatches(competition, source, matches)
            .Should()
            .BeFalse();
        QualificationApplyOpportunity.ApplicableSources(
                competition,
                [source, cup],
                Slices(source, matches),
                NoPenalties)
            .Should()
            .ContainSingle();
    }

    [Fact]
    public void Missing_swiss_round_blocks_read()
    {
        var competition = CreateCompetition.Execute("Swiss missing", _clock);
        var entries = AddTeams(competition, 2);
        var swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(2, 2), competition.Regulation.EntryRules);
        swiss.ReplaceManualEntries(entries, _clock);
        swiss.AddMatchday(1, _clock);
        competition.AddStage(swiss.Id, _clock);
        var cup = Cup(competition, "Cup", "S1");
        swiss.ReplaceQualificationRules(
            new QualificationRules([SlotPath(1, 1, cup.Id, "S1")]),
            _clock);
        var matches = PlayAttachedSwiss(swiss, entries);
        Start(competition);

        QualificationApplyReadiness.HasIncompleteMatches(competition, swiss, matches)
            .Should()
            .BeTrue();
    }

    [Fact]
    public void Source_feeding_two_destinations_hides_the_filled_destination()
    {
        var scenario = LeagueIntoTwoCups();
        scenario.FirstDestination.AddResolvedPopulationEntry(
            scenario.Entries[0],
            _clock,
            ResolutionProvenance.Unverified());
        scenario.FirstDestination.ApplyResolvedEntry(
            "S1",
            scenario.Entries[0],
            _clock,
            ResolutionProvenance.Unverified());

        var first = Hub(scenario, scenario.FirstDestination);
        var second = Hub(scenario, scenario.SecondDestination);

        first.ApplicableQualificationSources.Should().BeNullOrEmpty();
        second.ApplicableQualificationSources.Should().ContainSingle()
            .Which.StageId.Should().Be(scenario.Source.Id.Value);
    }

    [Fact]
    public void Source_feeding_two_open_destinations_mentions_the_other_destination()
    {
        var scenario = LeagueIntoTwoCups();

        Hub(scenario, scenario.FirstDestination).ApplicableQualificationSources.Should().ContainSingle()
            .Which.AlsoAppliesToStageNames.Should().Equal(scenario.SecondDestination.Name.Value);
    }

    [Theory]
    [InlineData("Slot")]
    [InlineData("Group")]
    [InlineData("Form")]
    [InlineData("Population")]
    public void Completed_filled_destination_blocks_the_whole_source(string kind)
    {
        var scenario = LeagueIntoTwoDestinations(kind);
        Fill(scenario.SecondDestination, scenario.Entries[0], kind);
        Complete(scenario.SecondDestination);

        QualificationActions(scenario).Should().BeEmpty();
        var hub = Hub(scenario, scenario.FirstDestination);
        hub.ApplicableQualificationSources.Should().BeNullOrEmpty();
        hub.BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().Contain(reason =>
                reason.Code == BlockedInboundCodes.DestinationCompleted
                && reason.BlockedStageName == scenario.SecondDestination.Name.Value);
    }

    [Fact]
    public void Population_reapply_after_result_change_is_blocked()
    {
        var scenario = LeagueIntoPopulation();
        Apply(scenario);
        Correct(scenario);

        QualificationActions(scenario).Should().BeEmpty();
        Hub(scenario, scenario.Destination).BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().Contain(reason =>
                reason.Code == BlockedInboundCodes.ResultChangedAfterApply);
    }

    [Fact]
    public void Swiss_form_reapply_stays_applicable_when_previous_team_left_the_case()
    {
        var scenario = LeagueIntoSwissForm();
        Apply(scenario);
        Correct(scenario);

        QualificationActions(scenario).Should().ContainSingle();
    }

    [Fact]
    public void Manual_slot_occupant_explains_the_block()
    {
        var scenario = LeagueIntoCup();
        var occupant = scenario.Entries[1];
        scenario.Destination.AddResolvedPopulationEntry(occupant, _clock, ResolutionProvenance.Unverified());
        scenario.Destination.AssignEntryToSlot(
            "S1",
            occupant,
            CompetitionInboundFeeds.For(scenario.Destination, scenario.Destination),
            _clock);

        var reason = Hub(scenario, scenario.Destination).BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().ContainSingle().Subject;
        reason.Code.Should().Be(BlockedInboundCodes.ManualAssignment);
        reason.Correction.Should().Be(BlockedInboundCorrections.ClearManualSlot);
    }

    [Fact]
    public void Before_the_first_counting_match_blocked_list_stays_empty()
    {
        var scenario = LeagueIntoCup(play: false);

        Hub(scenario, scenario.Destination).BlockedInboundSources.Should().BeNullOrEmpty();
    }

    [Fact]
    public void Suspended_competition_hides_qualification_opportunities()
    {
        var scenario = LeagueIntoCup();
        scenario.Competition.Suspend(_clock);

        QualificationActions(scenario).Should().BeEmpty();
        Hub(scenario, scenario.Destination).ApplicableQualificationSources.Should().BeNullOrEmpty();
        Hub(scenario, scenario.Destination).BlockedInboundSources.Should().BeNullOrEmpty();
    }

    [Fact]
    public void Progression_to_population_attention_targets_the_destination()
    {
        var competition = CreateCompetition.Execute("Cup population", _clock);
        var entries = AddTeams(competition, 2);
        var cup = Cup(competition, "Cup", "S1", "S2");
        cup.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.Unverified());
        cup.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.Unverified());
        var population = Stage.Create(competition.Id, new StageName("Next"), SampleRegulations.Standard(), _clock);
        competition.AddStage(population.Id, _clock);
        cup.ReplaceBracketPairs([new BracketPair("P1", "S1", "S2")]);
        cup.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath("P1", ProgressionOutcome.Winner, PathDestination.ForPopulation(population.Id))
            ]),
            _clock);
        var fixture = cup.AddFixture(cup.Rounds[0].Id, _clock, "S1", "S2", "P1");
        var match = Match.Create(competition.Id, cup.Id, entries[0], entries[1], _clock);
        cup.AttachMatch(fixture.Id, match.Id, 1, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        Start(competition);

        var attention = NeedsAttentionAssembler.Assemble(
            competition,
            [cup, population],
            new[] { cup, population }.DrawsByStage(),
            new Dictionary<StageId, IReadOnlyList<Match>> { [cup.Id] = [match], [population.Id] = [] },
            NoPenalties);
        var item = attention.Items.Should().Contain(row =>
            row.Source == NeedsAttentionAssembler.SourceProgressionPending).Subject;
        item.TargetId.Should().Be(population.Id.Value.ToString());
        item.Params.Should().Contain("fixtureId", fixture.Id.Value.ToString());

        var overview = OverviewAssembler.Assemble(
            competition,
            [cup, population],
            new[] { cup, population }.DrawsByStage(),
            new Dictionary<StageId, IReadOnlyList<Match>> { [cup.Id] = [match], [population.Id] = [] },
            new Dictionary<StageId, StageSchedule>(),
            NoPenalties);
        overview.Situations.Should().Contain(situation =>
            situation.Source == NeedsAttentionAssembler.SourceProgressionPending
            && situation.TargetId == population.Id.Value.ToString());
    }

    [Fact]
    public async Task Command_refuses_open_matches_and_population_reapply()
    {
        var scenario = LeagueIntoCup(compose: true);
        var scheduled = Match.Create(
            scenario.Competition.Id,
            scenario.Source.Id,
            scenario.Entries[0],
            scenario.Entries[1],
            _clock);
        var executor = Executor(scenario.Competition, scenario.Stages, [scheduled]);
        var open = async () => await executor.ApplyQualificationAsync(scenario.Source.Id);
        (await open.Should().ThrowAsync<ApplicationFailureException>()).Which.Code
            .Should().Be(ApplicationErrorCodes.QualificationMatchesRequired);

        var applied = LeagueIntoPopulation();
        Apply(applied);
        Correct(applied);
        var reapply = Executor(applied.Competition, applied.Stages, applied.Matches);
        var refused = async () => await reapply.ApplyQualificationAsync(applied.Source.Id);
        (await refused.Should().ThrowAsync<ApplicationFailureException>()).Which.Code
            .Should().Be(ApplicationErrorCodes.QualificationAlreadyApplied);
    }

    [Fact]
    public void Group_and_non_swiss_form_reapply_are_blocked()
    {
        var group = LeagueIntoGroup();
        Apply(group);
        Correct(group);
        QualificationActions(group).Should().BeEmpty();
        Hub(group, group.Destination).BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().Contain(reason =>
                reason.Code == BlockedInboundCodes.ResultChangedAfterApply);

        var form = LeagueIntoChampionshipForm();
        Apply(form);
        Correct(form);
        QualificationActions(form).Should().BeEmpty();
        Hub(form, form.Destination).BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().Contain(reason =>
                reason.Code == BlockedInboundCodes.ResultChangedAfterApply);
    }

    [Fact]
    public void Swiss_population_reapply_stays_applicable_when_previous_team_left_the_case()
    {
        var scenario = LeagueIntoSwissPopulation();
        Apply(scenario);
        Correct(scenario);

        QualificationActions(scenario).Should().ContainSingle();
        Hub(scenario, scenario.Destination).ApplicableQualificationSources.Should().ContainSingle();
    }

    [Fact]
    public void Swiss_previous_team_in_a_case_blocks_the_batch()
    {
        var scenario = LeagueIntoSwissForm();
        Apply(scenario);
        scenario.Destination.AssignEntryToSlot(
            "S1",
            scenario.Entries[0],
            CompetitionInboundFeeds.For(scenario.Destination, scenario.Stages),
            _clock);
        Correct(scenario);

        QualificationActions(scenario).Should().BeEmpty();
        Hub(scenario, scenario.Destination).BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().Contain(reason =>
                reason.Code == BlockedInboundCodes.SwissPreviousTeamOccupiesSlot);
    }

    [Fact]
    public void Swiss_previous_team_kept_by_another_path_stays_applicable()
    {
        var scenario = LeagueIntoSwissTwoPaths();
        Apply(scenario);
        Correct(scenario);

        QualificationActions(scenario).Should().ContainSingle();
    }

    [Fact]
    public void Unknown_slot_occupant_explains_the_block()
    {
        var scenario = LeagueIntoCup();
        var occupant = scenario.Entries[1];
        scenario.Destination.AddResolvedPopulationEntry(occupant, _clock, ResolutionProvenance.Unverified());
        scenario.Destination.ApplyResolvedEntry("S1", occupant, _clock, ResolutionProvenance.Unverified());

        var reason = Hub(scenario, scenario.Destination).BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().ContainSingle().Subject;
        reason.Code.Should().Be(BlockedInboundCodes.UnknownOccupant);
        reason.Correction.Should().Be(BlockedInboundCorrections.None);
    }

    [Theory]
    [InlineData(false, BlockedInboundCorrections.IncreaseGroupCapacity)]
    [InlineData(true, BlockedInboundCorrections.None)]
    public void Full_group_offers_a_capacity_increase_only_before_the_competition_starts(
        bool started,
        string expectedCorrection)
    {
        var full = LeagueIntoGroup(capacity: 2, held: true, start: started);
        foreach (var occupant in full.Destination.Groups[0].EntryIds.ToArray())
        {
            full.Destination.ApplyResolvedGroupEntry(
                full.Destination.Groups[0].Id,
                occupant,
                new ResolutionProvenance(ResolutionProvenanceKind.Qualification, "other-path", "fingerprint"));
        }

        var reason = Hub(full, full.Destination).BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().ContainSingle().Subject;

        reason.Code.Should().Be(BlockedInboundCodes.GroupFull);
        reason.Correction.Should().Be(expectedCorrection);
    }

    [Fact]
    public void Full_group_and_team_in_another_group_explain_the_block()
    {
        var full = LeagueIntoGroup(capacity: 2, held: true);
        var fullReason = Hub(full, full.Destination).BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().ContainSingle().Subject;
        fullReason.Code.Should().Be(BlockedInboundCodes.GroupFull);
        fullReason.GroupName.Should().NotBeNullOrEmpty();
        fullReason.GroupId.Should().NotBeNull();

        var other = LeagueIntoGroup();
        other.Destination.AddResolvedPopulationEntry(other.Entries[0], _clock, ResolutionProvenance.Unverified());
        other.Destination.AssignEntryToGroup(other.OtherGroup!.Id, other.Entries[0]);
        var otherReason = Hub(other, other.Destination).BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().ContainSingle(reason =>
                reason.Code == BlockedInboundCodes.TeamInAnotherGroup).Subject;
        otherReason.GroupName.Should().NotBeNullOrEmpty();
        otherReason.GroupId.Should().NotBeNull();
    }

    [Fact]
    public void Applied_then_withdrawn_path_does_not_block_the_source()
    {
        var scenario = LeagueIntoCup();
        Apply(scenario);
        WithdrawEntry.Execute(
            scenario.Competition,
            scenario.Entries[0],
            scenario.Stages,
            scenario.Matches,
            _clock);

        Hub(scenario, scenario.Destination).BlockedInboundSources.Should().BeNullOrEmpty();
        QualificationActions(scenario).Should().BeEmpty();
    }

    [Fact]
    public void Draft_competition_still_offers_qualification()
    {
        var competition = CreateCompetition.Execute("Draft league cup", _clock);
        var entries = AddTeams(competition, 2);
        var league = Championship(competition, "League");
        var cup = Cup(competition, "Cup", "S1");
        league.ReplaceQualificationRules(new QualificationRules([SlotPath(1, 1, cup.Id, "S1")]), _clock);
        var matches = PlayLeague(league, entries);
        var scenario = new Scenario(competition, league, cup, cup, [league, cup], entries, matches);

        QualificationActions(scenario).Should().ContainSingle();
        Hub(scenario, cup).ApplicableQualificationSources.Should().ContainSingle();
    }

    [Fact]
    public void Completed_and_archived_competitions_hide_qualification()
    {
        var completed = LeagueIntoCup();
        completed.Competition.Complete(CompletionMode.Normal, _clock);
        QualificationActions(completed).Should().BeEmpty();
        Hub(completed, completed.Destination).ApplicableQualificationSources.Should().BeNullOrEmpty();

        var archived = LeagueIntoCup();
        archived.Competition.Complete(CompletionMode.Normal, _clock);
        archived.Competition.Archive(_clock);
        QualificationActions(archived).Should().BeEmpty();
        Hub(archived, archived.Destination).ApplicableQualificationSources.Should().BeNullOrEmpty();
    }

    [Fact]
    public void Applied_qualification_leaves_the_blocked_list_empty()
    {
        var scenario = LeagueIntoCup();
        Apply(scenario);

        Hub(scenario, scenario.Destination).ApplicableQualificationSources.Should().BeNullOrEmpty();
        Hub(scenario, scenario.Destination).BlockedInboundSources.Should().BeNullOrEmpty();
    }

    [Fact]
    public void Completed_population_destination_hides_the_progression_overview_action()
    {
        var competition = CreateCompetition.Execute("Cup population done", _clock);
        var entries = AddTeams(competition, 2);
        var cup = Cup(competition, "Cup", "S1", "S2");
        cup.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.Unverified());
        cup.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.Unverified());
        var population = Stage.Create(competition.Id, new StageName("Next"), SampleRegulations.Standard(), _clock);
        population.AddMatchday(1, _clock);
        competition.AddStage(population.Id, _clock);
        cup.ReplaceBracketPairs([new BracketPair("P1", "S1", "S2")]);
        cup.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath("P1", ProgressionOutcome.Winner, PathDestination.ForPopulation(population.Id))
            ]),
            _clock);
        var fixture = cup.AddFixture(cup.Rounds[0].Id, _clock, "S1", "S2", "P1");
        var match = Match.Create(competition.Id, cup.Id, entries[0], entries[1], _clock);
        cup.AttachMatch(fixture.Id, match.Id, 1, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        Start(competition);
        population.Prepare(_clock);
        population.Start(_clock, []);
        population.Complete(_clock);

        var overview = OverviewAssembler.Assemble(
            competition,
            [cup, population],
            new[] { cup, population }.DrawsByStage(),
            new Dictionary<StageId, IReadOnlyList<Match>> { [cup.Id] = [match], [population.Id] = [] },
            new Dictionary<StageId, StageSchedule>(),
            NoPenalties);
        overview.AvailableActions.Should().NotContain(action =>
            action.Code == OverviewAssembler.ActionApplyProgression);
        overview.Situations.Should().Contain(situation =>
            situation.Source == NeedsAttentionAssembler.SourceProgressionPending);
    }

    [Fact]
    public async Task Command_refuses_group_reapply_completed_destination_and_swiss_case()
    {
        var group = LeagueIntoGroup();
        Apply(group);
        Correct(group);
        var groupExecutor = Executor(group.Competition, group.Stages, group.Matches);
        var groupRefuse = async () => await groupExecutor.ApplyQualificationAsync(group.Source.Id);
        (await groupRefuse.Should().ThrowAsync<ApplicationFailureException>()).Which.Code
            .Should().Be(ApplicationErrorCodes.QualificationAlreadyApplied);

        var completed = LeagueIntoTwoCups();
        Complete(completed.SecondDestination);
        var completedExecutor = Executor(
            completed.Competition,
            completed.Stages,
            completed.Matches);
        var completedRefuse = async () => await completedExecutor.ApplyQualificationAsync(completed.Source.Id);
        await completedRefuse.Should().ThrowAsync<Exception>();

        var swiss = LeagueIntoSwissForm();
        Apply(swiss);
        swiss.Destination.AssignEntryToSlot(
            "S1",
            swiss.Entries[0],
            CompetitionInboundFeeds.For(swiss.Destination, swiss.Stages),
            _clock);
        Correct(swiss);
        var swissExecutor = Executor(swiss.Competition, swiss.Stages, swiss.Matches);
        var swissRefuse = async () => await swissExecutor.ApplyQualificationAsync(swiss.Source.Id);
        (await swissRefuse.Should().ThrowAsync<ApplicationFailureException>()).Which.Code
            .Should().Be(ApplicationErrorCodes.SwissFormPathOccupiesSlot);
    }

    [Fact]
    public async Task Command_refuses_missing_planned_championship_pairs()
    {
        var scenario = LeagueIntoCup(compose: true, teams: 3, playedPairs: 1);
        var executor = Executor(scenario.Competition, scenario.Stages, scenario.Matches);
        var refused = async () => await executor.ApplyQualificationAsync(scenario.Source.Id);
        (await refused.Should().ThrowAsync<ApplicationFailureException>()).Which.Code
            .Should().Be(ApplicationErrorCodes.QualificationMatchesRequired);
    }

    [Fact]
    public void Cancelled_group_match_does_not_block_when_present_pair_exists()
    {
        var competition = CreateCompetition.Execute("Cancelled group", _clock);
        var source = Stage.Create(competition.Id, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        source.AddMatchday(1, _clock);
        competition.AddStage(source.Id, _clock);
        var cup = Cup(competition, "Cup", "S1");
        var group = source.AddGroup("A", 4, _clock);
        var teams = AddTeams(competition, 2);
        source.AssignEntryToGroup(group.Id, teams[0]);
        source.AssignEntryToGroup(group.Id, teams[1]);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(cup.Id, "S1"))
            ]),
            _clock);
        var cancelled = Match.Create(competition.Id, source.Id, teams[0], teams[1], _clock);
        cancelled.Cancel(_clock);
        Start(competition);

        QualificationApplyReadiness.HasIncompleteMatches(competition, source, [cancelled])
            .Should()
            .BeFalse();
    }

    [Fact]
    public void Open_group_match_blocks_read()
    {
        var competition = CreateCompetition.Execute("Open group", _clock);
        var source = Stage.Create(competition.Id, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        source.AddMatchday(1, _clock);
        competition.AddStage(source.Id, _clock);
        var cup = Cup(competition, "Cup", "S1");
        var group = source.AddGroup("A", 4, _clock);
        var teams = AddTeams(competition, 2);
        source.AssignEntryToGroup(group.Id, teams[0]);
        source.AssignEntryToGroup(group.Id, teams[1]);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(cup.Id, "S1"))
            ]),
            _clock);
        var open = Match.Create(competition.Id, source.Id, teams[0], teams[1], _clock);
        Start(competition);

        QualificationApplyReadiness.HasIncompleteMatches(competition, source, [open])
            .Should()
            .BeTrue();
    }

    [Fact]
    public void Generated_swiss_round_without_attached_matches_blocks_read()
    {
        var competition = CreateCompetition.Execute("Swiss unattached", _clock);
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
        var matches = PlayLeague(swiss, entries);
        Start(competition);

        QualificationApplyReadiness.HasIncompleteMatches(competition, swiss, matches)
            .Should()
            .BeTrue();
    }

    [Fact]
    public void Slot_result_change_after_apply_explains_the_block()
    {
        var scenario = LeagueIntoCup();
        Apply(scenario);
        Correct(scenario);

        QualificationActions(scenario).Should().BeEmpty();
        Hub(scenario, scenario.Destination).BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().Contain(reason =>
                reason.Code == BlockedInboundCodes.SlotResultChanged);
    }

    [Fact]
    public void Draw_occupant_on_a_running_cup_has_no_correction()
    {
        var running = LeagueIntoCup();
        var drawOccupant = running.Entries[1];
        running.Destination.AddResolvedPopulationEntry(
            drawOccupant,
            _clock,
            ResolutionProvenance.Draw(DrawId.New(), "S1", drawOccupant));
        running.Destination.ApplyResolvedEntry(
            "S1",
            drawOccupant,
            _clock,
            ResolutionProvenance.Draw(DrawId.New(), "S1", drawOccupant));
        running.Destination.Prepare(_clock);
        running.Destination.Start(_clock, []);

        var blocked = Hub(running, running.Destination).BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().ContainSingle().Subject;
        blocked.Code.Should().Be(BlockedInboundCodes.DrawOccupant);
        blocked.Correction.Should().Be(BlockedInboundCorrections.None);
    }

    [Fact]
    public void Draw_occupant_on_a_draft_cup_without_a_releasable_draw_has_no_correction()
    {
        var scenario = LeagueIntoCup();
        var occupant = scenario.Entries[1];
        scenario.Destination.AddResolvedPopulationEntry(
            occupant,
            _clock,
            ResolutionProvenance.Draw(DrawId.New(), "S1", occupant));
        scenario.Destination.ApplyResolvedEntry(
            "S1",
            occupant,
            _clock,
            ResolutionProvenance.Draw(DrawId.New(), "S1", occupant));

        var blocked = Hub(scenario, scenario.Destination).BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().ContainSingle().Subject;
        blocked.Code.Should().Be(BlockedInboundCodes.DrawOccupant);
        blocked.Correction.Should().Be(BlockedInboundCorrections.None);
    }

    [Fact]
    public void Other_path_occupant_explains_the_block()
    {
        var competition = CreateCompetition.Execute("Two leagues one slot", _clock);
        var firstTeams = AddTeams(competition, 2);
        var secondTeams = AddTeams(competition, 2);
        var first = Championship(competition, "L1");
        var second = Championship(competition, "L2");
        var cup = Cup(competition, "Cup", "S1");
        first.ReplaceQualificationRules(new QualificationRules([SlotPath(1, 1, cup.Id, "S1")]), _clock);
        second.ReplaceQualificationRules(new QualificationRules([SlotPath(1, 1, cup.Id, "S1")]), _clock);
        var firstMatches = PlayLeague(first, firstTeams);
        var secondMatches = PlayLeague(second, secondTeams);
        var firstScenario = new Scenario(
            competition,
            first,
            cup,
            cup,
            [first, second, cup],
            firstTeams,
            firstMatches);
        Apply(firstScenario);

        var hub = StructureViewAssembler.Assemble(
                competition,
                [first, second, cup],
                new[] { first, second, cup }.DrawsByStage(),
                NoPenalties,
                matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
                {
                    [first.Id] = SummariesFor(firstMatches),
                    [second.Id] = SummariesFor(secondMatches),
                    [cup.Id] = []
                })
            .Stages.Single(stage => stage.StageId == cup.Id.Value);
        hub.ApplicableQualificationSources.Should().BeNullOrEmpty();
        hub.BlockedInboundSources.Should().Contain(source => source.StageId == second.Id.Value)
            .Which.Reasons.Should().Contain(reason =>
                reason.Code == BlockedInboundCodes.OtherPathOccupant);
    }

    [Fact]
    public void Stale_other_path_occupant_explains_the_block()
    {
        var competition = CreateCompetition.Execute("Stale other path", _clock);
        var firstTeams = AddTeams(competition, 2);
        var secondTeams = AddTeams(competition, 2);
        var first = Championship(competition, "L1");
        var second = Championship(competition, "L2");
        var cup = Cup(competition, "Cup", "S1");
        first.ReplaceQualificationRules(new QualificationRules([SlotPath(1, 1, cup.Id, "S1")]), _clock);
        second.ReplaceQualificationRules(new QualificationRules([SlotPath(1, 1, cup.Id, "S1")]), _clock);
        var firstMatches = PlayLeague(first, firstTeams);
        var secondMatches = PlayLeague(second, secondTeams);
        Apply(new Scenario(competition, first, cup, cup, [first, second, cup], firstTeams, firstMatches));
        firstMatches[0].CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 3)), _clock);

        var hub = StructureViewAssembler.Assemble(
                competition,
                [first, second, cup],
                new[] { first, second, cup }.DrawsByStage(),
                NoPenalties,
                matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
                {
                    [first.Id] = SummariesFor(firstMatches),
                    [second.Id] = SummariesFor(secondMatches),
                    [cup.Id] = []
                })
            .Stages.Single(stage => stage.StageId == cup.Id.Value);
        hub.BlockedInboundSources.Should().Contain(source => source.StageId == second.Id.Value)
            .Which.Reasons.Should().Contain(reason =>
                reason.Code == BlockedInboundCodes.StaleOtherPathOccupant);
    }

    [Fact]
    public async Task Completed_destination_blocks_even_after_an_applied_withdrawal()
    {
        var scenario = LeagueIntoTwoDestinations("Slot");
        Apply(scenario);
        WithdrawEntry.Execute(
            scenario.Competition,
            scenario.Entries[0],
            scenario.Stages,
            scenario.Matches,
            _clock);
        Complete(scenario.SecondDestination);

        QualificationActions(scenario).Should().BeEmpty();
        var executor = Executor(scenario.Competition, scenario.Stages, scenario.Matches);
        var refused = async () => await executor.ApplyQualificationAsync(scenario.Source.Id);
        await refused.Should().ThrowAsync<Exception>();
    }

    [Fact]
    public void Vacated_path_to_a_completed_destination_does_not_block()
    {
        var competition = CreateCompetition.Execute("Vacated completed", _clock);
        var entries = AddTeams(competition, 3);
        var league = Championship(competition, "League");
        var open = Cup(competition, "Open", "S1");
        var done = Cup(competition, "Done", "S2");
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                SlotPath(1, 1, open.Id, "S1"),
                SlotPath(2, 3, done.Id, "S2")
            ]),
            _clock);
        var matches = PlayLeague(league, entries);
        Start(competition);
        WithdrawEntry.Execute(competition, entries[2], [league, open, done], matches, _clock);
        Complete(done);

        var scenario = new TwoDestinationScenario(
            competition,
            league,
            open,
            done,
            [league, open, done],
            entries,
            matches);
        Hub(scenario, open).ApplicableQualificationSources.Should().ContainSingle()
            .Which.StageId.Should().Be(league.Id.Value);
        QualificationActions(scenario).Should().ContainSingle();
    }

    [Fact]
    public void Ready_competition_still_offers_qualification()
    {
        var competition = CreateCompetition.Execute("Ready league cup", _clock);
        var entries = AddTeams(competition, 2);
        var league = Championship(competition, "League");
        var cup = Cup(competition, "Cup", "S1");
        league.ReplaceQualificationRules(new QualificationRules([SlotPath(1, 1, cup.Id, "S1")]), _clock);
        var matches = PlayLeague(league, entries);
        competition.Prepare(_clock);
        var scenario = new Scenario(competition, league, cup, cup, [league, cup], entries, matches);

        QualificationActions(scenario).Should().ContainSingle();
        Hub(scenario, cup).ApplicableQualificationSources.Should().ContainSingle();
    }

    [Fact]
    public void Suspended_competition_hides_overview_progression_actions()
    {
        var competition = CreateCompetition.Execute("Cup population suspended", _clock);
        var entries = AddTeams(competition, 2);
        var cup = Cup(competition, "Cup", "S1", "S2");
        cup.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.Unverified());
        cup.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.Unverified());
        var population = Stage.Create(competition.Id, new StageName("Next"), SampleRegulations.Standard(), _clock);
        competition.AddStage(population.Id, _clock);
        cup.ReplaceBracketPairs([new BracketPair("P1", "S1", "S2")]);
        cup.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath("P1", ProgressionOutcome.Winner, PathDestination.ForPopulation(population.Id))
            ]),
            _clock);
        var fixture = cup.AddFixture(cup.Rounds[0].Id, _clock, "S1", "S2", "P1");
        var match = Match.Create(competition.Id, cup.Id, entries[0], entries[1], _clock);
        cup.AttachMatch(fixture.Id, match.Id, 1, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        Start(competition);
        competition.Suspend(_clock);

        var overview = OverviewAssembler.Assemble(
            competition,
            [cup, population],
            new[] { cup, population }.DrawsByStage(),
            new Dictionary<StageId, IReadOnlyList<Match>> { [cup.Id] = [match], [population.Id] = [] },
            new Dictionary<StageId, StageSchedule>(),
            NoPenalties);
        overview.AvailableActions.Should().NotContain(action =>
            action.Code == OverviewAssembler.ActionApplyProgression);
        overview.Situations.Should().Contain(situation =>
            situation.Source == NeedsAttentionAssembler.SourceProgressionPending);
    }

    private UseCaseExecutor Executor(Competition competition, Stage[] stages, IReadOnlyList<Match> matches)
    {
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Loose);
        var stageRepo = new Mock<IStageRepository>(MockBehavior.Loose);
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Loose);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Loose);
        competitions.Setup(repository => repository.GetByIdForUpdateAsync(competition.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(competition);
        foreach (var stage in stages)
        {
            stageRepo.Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(stage);
            stageRepo.Setup(repository => repository.GetCompetitionIdReadOnlyAsync(stage.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(competition.Id);
        }

        stageRepo.Setup(repository => repository.GetByIdsForUpdateAsync(
                It.IsAny<IReadOnlyList<StageId>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(stages);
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
                competition.Id,
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()))
            .Returns((CompetitionId _, Func<CancellationToken, Task> write, CancellationToken token) => write(token));
        unitOfWork.Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        return UseCaseExecutorTestFactory.Create(stageRepo, matchRepo, competitions, unitOfWork, _clock);
    }

    private Scenario LeagueIntoCup(
        bool compose = false,
        bool play = true,
        int teams = 2,
        int? playedPairs = null)
    {
        var competition = CreateCompetition.Execute("League cup dest", _clock);
        var entries = AddTeams(competition, teams);
        var league = Championship(competition, "League");
        if (compose)
        {
            league.ReplaceManualEntries(entries, _clock);
        }

        var cup = Cup(competition, "Cup", "S1");
        league.ReplaceQualificationRules(new QualificationRules([SlotPath(1, 1, cup.Id, "S1")]), _clock);
        var matches = play ? PlayLeague(league, entries, playedPairs) : [];
        Start(competition);
        return new Scenario(competition, league, cup, cup, [league, cup], entries, matches);
    }

    private Scenario LeagueIntoPopulation()
    {
        var competition = CreateCompetition.Execute("League population dest", _clock);
        var entries = AddTeams(competition, 2);
        var league = Championship(competition, "League");
        var population = Stage.Create(competition.Id, new StageName("Next"), SampleRegulations.Standard(), _clock);
        competition.AddStage(population.Id, _clock);
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(population.Id))
            ]),
            _clock);
        var matches = PlayLeague(league, entries);
        Start(competition);
        return new Scenario(competition, league, population, population, [league, population], entries, matches);
    }

    private Scenario LeagueIntoGroup(int capacity = 4, bool held = false, bool start = true)
    {
        var competition = CreateCompetition.Execute("League group dest", _clock);
        var entries = AddTeams(competition, 2);
        var league = Championship(competition, "League");
        var groups = Stage.Create(competition.Id, new StageName("Poules"), SampleRegulations.Standard(), _clock);
        var target = groups.AddGroup("A", capacity, _clock);
        var other = groups.AddGroup("B", capacity, _clock);
        groups.AddMatchday(1, _clock);
        competition.AddStage(groups.Id, _clock);
        if (held)
        {
            foreach (var occupant in new[]
                     {
                         AddEntry.Execute(competition, "H0", _clock).Id,
                         AddEntry.Execute(competition, "H1", _clock).Id
                     })
            {
                groups.AddResolvedPopulationEntry(occupant, _clock, ResolutionProvenance.Unverified());
                groups.AssignEntryToGroup(target.Id, occupant);
            }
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
        if (start)
        {
            Start(competition);
        }

        return new Scenario(competition, league, groups, groups, [league, groups], entries, matches)
        {
            OtherGroup = other,
        };
    }

    private Scenario LeagueIntoChampionshipForm()
    {
        var competition = CreateCompetition.Execute("League form dest", _clock);
        var entries = AddTeams(competition, 2);
        var league = Championship(competition, "League");
        var form = Championship(competition, "Next");
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForForm(form.Id))
            ]),
            _clock);
        var matches = PlayLeague(league, entries);
        Start(competition);
        return new Scenario(competition, league, form, form, [league, form], entries, matches);
    }

    private Scenario LeagueIntoSwissPopulation()
    {
        var scenario = LeagueIntoSwissForm();
        scenario.Source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(scenario.Destination.Id))
            ]),
            _clock);
        return scenario;
    }

    private Scenario LeagueIntoSwissTwoPaths()
    {
        var competition = CreateCompetition.Execute("League swiss two", _clock);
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
                    PathDestination.ForForm(swiss.Id)),
                new QualificationPath(
                    2,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 2),
                    PathDestination.ForForm(swiss.Id))
            ]),
            _clock);
        var matches = PlayLeague(league, entries);
        Start(competition);
        return new Scenario(competition, league, swiss, swiss, [league, swiss], entries, matches);
    }

    private Scenario LeagueIntoSwissForm()
    {
        var competition = CreateCompetition.Execute("League swiss dest", _clock);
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
        Start(competition);
        return new Scenario(competition, league, swiss, swiss, [league, swiss], entries, matches);
    }

    private TwoDestinationScenario LeagueIntoTwoCups()
    {
        var competition = CreateCompetition.Execute("League two cups", _clock);
        var entries = AddTeams(competition, 2);
        var league = Championship(competition, "League");
        var first = Cup(competition, "Cup A", "S1");
        var second = Cup(competition, "Cup B", "S2");
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                SlotPath(1, 1, first.Id, "S1"),
                SlotPath(2, 2, second.Id, "S2")
            ]),
            _clock);
        var matches = PlayLeague(league, entries);
        Start(competition);
        return new TwoDestinationScenario(competition, league, first, second, [league, first, second], entries, matches);
    }

    private TwoDestinationScenario LeagueIntoTwoDestinations(string kind)
    {
        var competition = CreateCompetition.Execute($"League two {kind}", _clock);
        var entries = AddTeams(competition, 2);
        var league = Championship(competition, "League");
        var first = Destination(competition, "Open", kind, "S1");
        var second = Destination(competition, "Done", kind, "S2");
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                PathFor(1, 1, first, kind, "S1"),
                PathFor(2, 2, second, kind, "S2")
            ]),
            _clock);
        var matches = PlayLeague(league, entries);
        Start(competition);
        return new TwoDestinationScenario(competition, league, first, second, [league, first, second], entries, matches);
    }

    private Stage Destination(Competition competition, string name, string kind, string slot)
    {
        if (kind == "Slot")
        {
            return Cup(competition, name, slot);
        }

        var stage = Stage.Create(competition.Id, new StageName(name), SampleRegulations.Standard(), _clock);
        if (kind == "Group")
        {
            stage.AddGroup("A", _clock);
            stage.AddMatchday(1, _clock);
        }

        if (kind is "Form" or "Population")
        {
            stage.AddMatchday(1, _clock);
        }

        competition.AddStage(stage.Id, _clock);
        return stage;
    }

    private void Fill(Stage destination, EntryId entry, string kind)
    {
        destination.AddResolvedPopulationEntry(entry, _clock, ResolutionProvenance.Unverified());
        if (kind == "Slot")
        {
            destination.ApplyResolvedEntry(destination.Slots[0].SlotKey, entry, _clock, ResolutionProvenance.Unverified());
        }

        if (kind == "Group")
        {
            destination.AssignEntryToGroup(destination.Groups[0].Id, entry);
        }
    }

    private void Complete(Stage stage)
    {
        stage.Prepare(_clock);
        stage.Start(_clock, []);
        stage.Complete(_clock);
    }

    private void Apply(Scenario scenario)
    {
        var standings = PhaseStandings.From(scenario.Competition, scenario.Source, scenario.Matches, NoPenalties);
        var (overall, groups) = standings.ForQualification();
        ApplyQualification.Execute(scenario.Source, overall, groups, scenario.Matches, scenario.Stages, NoPenalties, _clock);
    }

    private void Apply(TwoDestinationScenario scenario)
    {
        var standings = PhaseStandings.From(scenario.Competition, scenario.Source, scenario.Matches, NoPenalties);
        var (overall, groups) = standings.ForQualification();
        ApplyQualification.Execute(scenario.Source, overall, groups, scenario.Matches, scenario.Stages, NoPenalties, _clock);
    }

    private void Correct(Scenario scenario) =>
        scenario.Matches[0].CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 3)), _clock);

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

    private EntryId[] AddTeams(Competition competition, int count)
    {
        var ids = new EntryId[count];
        for (var index = 0; index < count; index++)
        {
            ids[index] = AddEntry.Execute(competition, $"T{index}", _clock).Id;
        }

        return ids;
    }

    private List<Match> PlayLeague(Stage stage, EntryId[] entries, int? playedPairs = null)
    {
        var matches = new List<Match>();
        for (var home = 0; home < entries.Length; home++)
        {
            for (var away = home + 1; away < entries.Length; away++)
            {
                matches.AddRange(PlayPair(stage, entries[home], entries[away], entries.Length - home));
                if (playedPairs is { } limit && matches.Count >= limit)
                {
                    return matches;
                }
            }
        }

        return matches;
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

    private List<Match> PlayPair(Stage stage, EntryId home, EntryId away, int homeGoals = 2)
    {
        var match = Match.Create(stage.CompetitionId, stage.Id, home, away, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(homeGoals, 0)), _clock);
        return [match];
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
        Stage Other,
        Stage[] Stages,
        EntryId[] Entries,
        List<Match> Matches)
    {
        public Group? OtherGroup { get; init; }
    }

    private sealed record TwoDestinationScenario(
        Competition Competition,
        Stage Source,
        Stage FirstDestination,
        Stage SecondDestination,
        Stage[] Stages,
        EntryId[] Entries,
        List<Match> Matches);
}
