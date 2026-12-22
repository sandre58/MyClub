// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneSlotFeedTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;
using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
using MyClub.PlayUp.Application.Stages.ReleaseResolution;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class SwissRoundOneSlotFeedTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero));

    private static Standing StandingOf(params (EntryId EntryId, int Position, int Points)[] rows) =>
        new([.. rows.Select(row => new StandingRow(row.EntryId, row.Position, 0, 0, 0, 0, 0, 0, row.Points))]);

    private static QualificationIntentSpec FormIntent(Group group, StageId destination) =>
        new(
            Guid.NewGuid(),
            1,
            QualificationIntentSourceKind.SingleGroup,
            1,
            1,
            destination.Value,
            group.Id.Value,
            DestinationForm: true);

    private static QualificationIntentSpec SlotIntent(
        Group group,
        Stage destination,
        string slot,
        Guid? intentId = null,
        int order = 1) =>
        new(
            intentId ?? Guid.NewGuid(),
            order,
            QualificationIntentSourceKind.SingleGroup,
            1,
            1,
            destination.Id.Value,
            group.Id.Value,
            DestinationSlotKeys: [slot]);

    private static QualificationRules Rules(QualificationIntentSpec spec, Group group) =>
        QualificationRules.FromIntents(
            [
                new QualificationIntent(
                    new IntentId(spec.IntentId),
                    spec.Order,
                    spec.SourceKind,
                    spec.PositionFrom,
                    spec.PositionTo,
                    new StageId(spec.DestinationStageId),
                    spec.GroupId is { } groupId ? new GroupId(groupId) : null,
                    destinationSlotKeys: spec.DestinationSlotKeys,
                    destinationGroupIds: spec.DestinationGroupIds?.Select(id => new GroupId(id)).ToArray(),
                    destinationForm: spec.DestinationForm)
            ],
            [group.Id]);

    [Fact]
    public void Qualification_authoring_refuses_a_new_missing_swiss_case_and_keeps_an_unchanged_orphan()
    {
        var (source, group, swiss) = GroupsIntoSwiss(8);
        var orphan = SlotIntent(group, swiss, "S9");
        source.ReplaceQualificationRules(Rules(orphan, group), _clock);

        var resave = () => ReplaceStageQualificationRules.Execute(source, source.DrawsOf(), [orphan], _clock, [source, swiss]);
        resave.Should().NotThrow();

        var missing = () => ReplaceStageQualificationRules.Execute(
            source,
            source.DrawsOf(),
            [SlotIntent(group, swiss, "S10")],
            _clock,
            [source, swiss]);
        missing.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotNotFound);
    }

    [Fact]
    public void Qualification_authoring_refuses_a_swiss_case_that_already_has_a_direct_assignment()
    {
        var (source, group, swiss) = GroupsIntoSwiss(4);
        var entry = EntryId.New();
        swiss.ReplaceAffectationAuthoring([entry], _clock);
        swiss.AssignEntryToSlot("S1", entry, CompetitionInboundFeeds.For(swiss, [swiss]), _clock);

        var act = () => ReplaceStageQualificationRules.Execute(
            source,
            source.DrawsOf(),
            [SlotIntent(group, swiss, "S1")],
            _clock,
            [source, swiss]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotFeedConflict);
    }

    [Fact]
    public void Resolved_form_path_cannot_switch_to_a_swiss_case()
    {
        var competition = Competition.Create(new CompetitionName("Form lock"), SampleRegulations.Standard(), _clock);
        var (source, group, _, standings) = OneGroup(competition);
        var swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(3, 4));
        var form = FormIntent(group, swiss.Id);
        source.ReplaceQualificationRules(Rules(form, group), _clock);
        ApplyQualification.Execute(source, null, standings, [source, swiss], new Dictionary<StageId, StageStandingPenalties>(), _clock);

        var act = () => ReplaceStageQualificationRules.Execute(
            source,
            source.DrawsOf(),
            [SlotIntent(group, swiss, "S1", form.IntentId)],
            _clock,
            [source, swiss]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(ApplicationErrorCodes.SwissResolvedDestinationLocked);
    }

    [Fact]
    public void Cup_and_groups_rule_replacement_stays_allowed()
    {
        var competition = Competition.Create(new CompetitionName("Replay"), SampleRegulations.Standard(), _clock);
        var (source, group, _, _) = OneGroup(competition);
        var cup = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        cup.AddSlot("S1");
        cup.AddSlot("S2");
        cup.SeedEntryRoundBracketPairs();
        var groups = Stage.Create(competition.Id, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var destinationGroup = groups.AddGroup("A", _clock);
        var stages = new[] { source, cup, groups };

        var cupAct = () => ReplaceStageQualificationRules.Execute(
            source,
            source.DrawsOf(),
            [SlotIntent(group, cup, "NOPE")],
            _clock,
            stages);
        cupAct.Should().NotThrow();
        source.Regulation.QualificationRules!.Paths.Should().ContainSingle(path => path.Destination.SlotKey == "NOPE");

        var groupIntent = new QualificationIntentSpec(
            Guid.NewGuid(),
            1,
            QualificationIntentSourceKind.EachGroup,
            1,
            1,
            groups.Id.Value,
            DestinationGroupIds: [destinationGroup.Id.Value]);
        var groupsAct = () => ReplaceStageQualificationRules.Execute(source, source.DrawsOf(), [groupIntent], _clock, stages);
        groupsAct.Should().NotThrow();
        groupsAct.Should().NotThrow();
    }

    [Fact]
    public void Prepare_refuses_two_feeds_on_one_swiss_case_and_volume_above_n()
    {
        var (source, group, swiss) = GroupsIntoSwiss(4);
        var other = Stage.Create(swiss.CompetitionId, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        other.AddSlot("A");
        other.AddSlot("B");
        other.AddRound("Final", _clock);
        other.SeedEntryRoundBracketPairs();
        ReplaceStageQualificationRules.Execute(
            source,
            source.DrawsOf(),
            [SlotIntent(group, swiss, "S1")],
            _clock,
            [source, swiss, other]);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            other,
            new ProgressionRules(
            [
                new ProgressionPath(
                    other.BracketPairs.Single().PairKey,
                    ProgressionOutcome.Winner,
                    PathDestination.ForSlot(swiss.Id, "S1"))
            ]),
            _clock,
            [source, swiss, other]);

        var multiple = () => PrepareStage.Execute(swiss, new[] { source, swiss, other }.DrawsByStage(), [source, swiss, other], _clock);
        multiple.Should().Throw<ApplicationFailureException>().Which.Code.Should()
            .Be(ApplicationErrorCodes.SlotFeedsInvalid);

        var wide = GroupsIntoSwiss(4);
        wide.Source.SetGroupCapacity(wide.Group.Id, 5, 0);
        ReplaceStageQualificationRules.Execute(
            wide.Source,
            wide.Source.DrawsOf(),
            [
                new QualificationIntentSpec(
                    Guid.NewGuid(),
                    1,
                    QualificationIntentSourceKind.SingleGroup,
                    1,
                    5,
                    wide.Swiss.Id.Value,
                    wide.Group.Id.Value)
            ],
            _clock,
            [wide.Source, wide.Swiss]);
        var volume = () => PrepareStage.Execute(wide.Swiss, new[] { wide.Source, wide.Swiss }.DrawsByStage(), [wide.Source, wide.Swiss], _clock);
        volume.Should().Throw<ApplicationFailureException>().Which.Code.Should()
            .Be(ApplicationErrorCodes.OverCapacityEdge);
        CompetitionFlowAnalyzer.IsPrepareGateIssue(CompetitionFlowAnalyzer.OverCapacityEdge).Should().BeFalse();
    }

    [Fact]
    public void Capacity_warning_is_limited_to_non_root_swiss_and_same_group_pairs()
    {
        var root = Stage.Create(CompetitionId.New(), new StageName("Root"), SampleRegulations.Standard(), _clock);
        root.SetSwissSettings(new SwissSettings(3, 4));
        var rootDiagnostics = CompetitionFlowAnalyzer.AnalyzeCapacity([root]);
        rootDiagnostics.Should().NotContain(row => row.Code == CompetitionFlowAnalyzer.PopulationShortfall);

        var (source, _, swiss) = GroupsIntoSwiss(4);
        source.AddGroup("B", _clock);
        ReplaceStageQualificationRules.Execute(
            source,
            source.DrawsOf(),
            [
                new QualificationIntentSpec(
                    Guid.NewGuid(),
                    1,
                    QualificationIntentSourceKind.EachGroup,
                    1,
                    1,
                    swiss.Id.Value,
                    DestinationSlotKeys: ["S1", "S2"])
            ],
            _clock,
            [source, swiss]);
        var differentGroups = CompetitionFlowAnalyzer.AnalyzeCapacity([source, swiss]);
        differentGroups.Should().Contain(row =>
            row.Code == CompetitionFlowAnalyzer.PopulationShortfall && row.StageId == swiss.Id.Value);
        differentGroups.Should().NotContain(row => row.Code == CompetitionFlowAnalyzer.SameSourcePair);

        var same = GroupsIntoSwiss(4);
        ReplaceStageQualificationRules.Execute(
            same.Source,
            same.Source.DrawsOf(),
            [
                new QualificationIntentSpec(
                    Guid.NewGuid(),
                    1,
                    QualificationIntentSourceKind.SingleGroup,
                    1,
                    2,
                    same.Swiss.Id.Value,
                    same.Group.Id.Value,
                    DestinationSlotKeys: ["S1", "S2"])
            ],
            _clock,
            [same.Source, same.Swiss]);
        var sameGroup = CompetitionFlowAnalyzer.AnalyzeCapacity([same.Source, same.Swiss]);
        sameGroup.Should().Contain(row =>
            row.Code == CompetitionFlowAnalyzer.SameSourcePair && row.StageId == same.Swiss.Id.Value);
        CompetitionFlowAnalyzer.IsPrepareGateIssue(CompetitionFlowAnalyzer.SameSourcePair).Should().BeFalse();
        CompetitionFlowAnalyzer.IsStructureGraphGateIssue(CompetitionFlowAnalyzer.SameSourcePair).Should().BeFalse();
    }

    [Fact]
    public void Apply_writes_the_team_into_the_population_and_the_case()
    {
        var competition = Competition.Create(new CompetitionName("Apply"), SampleRegulations.Standard(), _clock);
        var (source, group, winner, standings) = OneGroup(competition);
        var swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(3, 4));
        source.ReplaceQualificationRules(Rules(SlotIntent(group, swiss, "S1"), group), _clock);

        ApplyQualification.Execute(source, null, standings, [source, swiss], new Dictionary<StageId, StageStandingPenalties>(), _clock);

        swiss.CompositionEntries.Should().ContainSingle(entry => entry.EntryId.Equals(winner));
        swiss.FindSlot("S1")!.EntryId.Should().Be(winner);
        swiss.FindSlot("S1")!.ResolutionProvenance!.Kind.Should().Be(ResolutionProvenanceKind.Qualification);
    }

    [Fact]
    public void Form_reapply_removes_the_previous_team_unless_it_still_occupies_a_case()
    {
        var competition = Competition.Create(new CompetitionName("Reapply"), SampleRegulations.Standard(), _clock);
        var (source, group, first, standings) = OneGroup(competition);
        var swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(3, 4));
        source.ReplaceQualificationRules(Rules(FormIntent(group, swiss.Id), group), _clock);
        ApplyQualification.Execute(source, null, standings, [source, swiss], new Dictionary<StageId, StageStandingPenalties>(), _clock);
        var second = standings[group.Id].Rows.Single(row => !row.EntryId.Equals(first)).EntryId;
        var flipped = new Dictionary<GroupId, Standing> { [group.Id] = StandingOf((second, 1, 9), (first, 2, 1)) };

        ApplyQualification.Execute(source, null, flipped, [source, swiss], new Dictionary<StageId, StageStandingPenalties>(), _clock);

        swiss.CompositionEntries.Select(entry => entry.EntryId).Should().Equal(second);

        ApplyQualification.Execute(source, null, standings, [source, swiss], new Dictionary<StageId, StageStandingPenalties>(), _clock);
        swiss.AssignEntryToSlot("S1", first, CompetitionInboundFeeds.For(swiss, [source, swiss]), _clock);
        var blocked = () => ApplyQualification.Execute(source, null, flipped, [source, swiss], new Dictionary<StageId, StageStandingPenalties>(), _clock);
        blocked.Should().Throw<ApplicationFailureException>().Which.Code.Should()
            .Be(ApplicationErrorCodes.SwissFormPathOccupiesSlot);
        swiss.FindSlot("S1")!.EntryId.Should().Be(first);
    }

    [Fact]
    public void Freshness_collects_a_swiss_case_and_release_clears_it()
    {
        var competition = Competition.Create(new CompetitionName("Fresh"), SampleRegulations.Standard(), _clock);
        var entry = competition.AddEntry(TeamId.New(), "A", _clock).Id;
        var swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(3, 4));
        var draw = DrawId.New();
        swiss.AddResolvedPopulationEntry(entry, _clock, ResolutionProvenance.Tirage(draw, "S1", entry));
        swiss.ApplyResolvedEntry("S1", entry, _clock, ResolutionProvenance.Tirage(draw, "S1", entry));

        var occupants = ResolutionFreshnessDetector.Inspect(competition, [swiss], new[] { swiss }.DrawsByStage(), null, new Dictionary<StageId, StageStandingPenalties>());
        occupants.Should().Contain(row =>
            row.Target == StructureResolutionOccupantTarget.Slot && row.SlotKey == "S1" && row.EntryId == entry.Value);

        var population = occupants.Single(row => row.Target == StructureResolutionOccupantTarget.Population);
        ReleaseResolution.Apply(
            competition,
            swiss,
            [],
            population with { State = StructureResolutionFreshness.Perime },
            _clock);

        swiss.FindSlot("S1")!.EntryId.Should().BeNull();
        swiss.CompositionEntries.Should().BeEmpty();
    }

    [Fact]
    public void Composition_must_match_case_occupants_before_matches_and_round_two()
    {
        var competition = CreateCompetition.Execute("Roster", _clock);
        var entries = Enumerable.Range(0, 4).Select(i => AddEntry.Execute(competition, $"T{i}", _clock).Id).ToArray();
        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, 4), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        stage.ReplaceAffectationAuthoring(entries, _clock);
        for (var i = 0; i < entries.Length; i++)
        {
            stage.AssignEntryToSlot($"S{i + 1}", entries[i], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        }

        var match = () => SwissRoundOneRoster.EnsureCompositionMatchesSlotOccupants(stage);
        match.Should().NotThrow();

        var extra = AddEntry.Execute(competition, "Extra", _clock).Id;
        stage.AddResolvedPopulationEntry(extra, _clock, ResolutionProvenance.NonVerifiee());
        match.Should().Throw<ApplicationFailureException>().Which.Code.Should()
            .Be(ApplicationErrorCodes.SwissCompositionSlotMismatch);
    }

    [Fact]
    public void Creating_matches_refuses_only_when_the_entry_round_would_be_complete()
    {
        var competition = CreateCompetition.Execute("Complete round", _clock);
        var entries = Enumerable.Range(0, 4).Select(i => AddEntry.Execute(competition, $"T{i}", _clock).Id).ToArray();
        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, 4), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        stage.ReplaceAffectationAuthoring(entries, _clock);
        stage.AddResolvedPopulationEntry(AddEntry.Execute(competition, "Extra", _clock).Id, _clock, ResolutionProvenance.NonVerifiee());
        var source = Stage.Create(competition.Id, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var group = source.AddGroup("A", _clock);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Top, 1),
                    PathDestination.ForForm(stage.Id))
            ]),
            _clock);
        var stages = new[] { source, stage };
        stage.AssignEntryToSlot("S1", entries[0], CompetitionInboundFeeds.For(stage, stages), _clock);
        stage.AssignEntryToSlot("S2", entries[1], CompetitionInboundFeeds.For(stage, stages), _clock);
        PrepareStage.Execute(stage, stages.DrawsByStage(), stages, _clock);

        var partial = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            stages,
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        partial.CreatedMatches.Should().HaveCount(1);

        stage.AssignEntryToSlot("S3", entries[2], CompetitionInboundFeeds.For(stage, stages), _clock);
        stage.AssignEntryToSlot("S4", entries[3], CompetitionInboundFeeds.For(stage, stages), _clock);
        var act = () => MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P2"],
            [],
            _clock,
            stages,
            new Dictionary<StageId, StageStandingPenalties>());
        act.Should().Throw<ApplicationFailureException>().Which.Code.Should()
            .Be(ApplicationErrorCodes.SwissCompositionSlotMismatch);
    }

    [Fact]
    public void A_withdrawn_occupant_still_matches_composition()
    {
        var competition = CreateCompetition.Execute("Withdrawn", _clock);
        var entries = Enumerable.Range(0, 4).Select(i => AddEntry.Execute(competition, $"T{i}", _clock).Id).ToArray();
        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, 4), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        stage.ReplaceAffectationAuthoring(entries, _clock);
        for (var i = 0; i < entries.Length; i++)
        {
            stage.AssignEntryToSlot($"S{i + 1}", entries[i], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        }

        stage.Prepare(_clock);
        competition.Prepare(_clock);
        competition.Start(_clock);
        competition.WithdrawEntry(entries[3], _clock);

        var act = () => SwissRoundOneRoster.EnsureCompositionMatchesSlotOccupants(stage);
        act.Should().NotThrow();
        SwissRoundOneRoster.ResolveActiveCaseRoster(competition, stage).Should().HaveCount(3);
    }

    [Fact]
    public void Round_two_defense_fails_when_an_active_composition_entry_is_not_in_a_case()
    {
        var competition = CreateCompetition.Execute("Defense", _clock);
        var entries = Enumerable.Range(0, 4).Select(i => AddEntry.Execute(competition, $"T{i}", _clock).Id).ToArray();
        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, 4), competition.Regulation.EntryRules);
        stage.ReplaceAffectationAuthoring([.. entries.Take(3)], _clock);
        stage.AddResolvedPopulationEntry(entries[3], _clock, ResolutionProvenance.NonVerifiee());

        var act = () => SwissRoundOneRoster.EnsureLaterRoundDefense(competition, stage);
        act.Should().Throw<ApplicationFailureException>().Which.Code.Should()
            .Be(ApplicationErrorCodes.SwissCompositionSlotMismatch);
    }

    [Fact]
    public void A_root_swiss_with_a_larger_composition_still_generates_round_two()
    {
        var competition = CreateCompetition.Execute("Root round 2", _clock);
        var entries = Enumerable.Range(0, 6).Select(i => AddEntry.Execute(competition, $"T{i}", _clock).Id).ToArray();
        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(2, 4), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        stage.ReplaceAffectationAuthoring(entries, _clock);
        foreach (var t in entries)
        {
            stage.AddResolvedPopulationEntry(t, _clock, ResolutionProvenance.NonVerifiee());
        }

        for (var i = 0; i < 4; i++)
        {
            stage.AssignEntryToSlot($"S{i + 1}", entries[i], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        }

        stage.Prepare(_clock);
        competition.Prepare(_clock);
        var roundOne = SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]);
        competition.Start(_clock);
        stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(roundOne));
        foreach (var match in roundOne)
        {
            match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        }

        var roundTwo = GenerateNextRound.Execute(competition, stage, roundOne, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>());
        var players = roundTwo.CreatedMatches
            .SelectMany(match => new[] { match.HomeEntryId, match.AwayEntryId })
            .ToHashSet();
        players.Should().Contain(entries[4]);
        players.Should().Contain(entries[5]);
    }

    [Fact]
    public void Round_two_defense_still_blocks_a_fed_swiss_whose_composition_exceeds_the_cases()
    {
        var competition = CreateCompetition.Execute("Fed defense", _clock);
        var entries = Enumerable.Range(0, 4).Select(i => AddEntry.Execute(competition, $"T{i}", _clock).Id).ToArray();
        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, 4), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        stage.ReplaceAffectationAuthoring([.. entries.Take(3)], _clock);
        for (var i = 0; i < 3; i++)
        {
            stage.AssignEntryToSlot($"S{i + 1}", entries[i], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        }

        stage.AddResolvedPopulationEntry(entries[3], _clock, ResolutionProvenance.NonVerifiee());
        var source = Stage.Create(competition.Id, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var group = source.AddGroup("A", _clock);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Top, 1),
                    PathDestination.ForForm(stage.Id))
            ]),
            _clock);

        var act = () => SwissRoundOneRoster.EnsureLaterRoundDefense(competition, stage, [source, stage]);
        act.Should().Throw<ApplicationFailureException>().Which.Code.Should()
            .Be(ApplicationErrorCodes.SwissCompositionSlotMismatch);
    }

    [Fact]
    public void A_swiss_source_that_extracts_more_than_n_is_over_extraction()
    {
        var competition = CreateCompetition.Execute("Extract", _clock);
        var swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(3, 4));
        var destination = Stage.Create(competition.Id, new StageName("Next"), SampleRegulations.Standard(), _clock);
        swiss.ReplaceQualificationRules(
            new QualificationRules(
            [
                .. Enumerable.Range(1, 5).Select(position => new QualificationPath(
                    position,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, position),
                    PathDestination.ForForm(destination.Id)))
            ]),
            _clock);

        var diagnostics = CompetitionFlowAnalyzer.AnalyzeCapacity([swiss, destination]);
        diagnostics.Should().Contain(diagnostic =>
            diagnostic.Code == CompetitionFlowAnalyzer.OverExtraction && diagnostic.StageId == swiss.Id.Value);
        CompetitionFlowAnalyzer.IsPrepareGateIssue(CompetitionFlowAnalyzer.OverExtraction).Should().BeTrue();
    }

    [Fact]
    public void Replace_keeps_the_swiss_case_for_a_draw_and_a_direct_assignment()
    {
        QualifiedSwiss(out var competition, out var league, out var swiss, out var entries, out var matches);
        swiss.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.Tirage(DrawId.New(), "S1", entries[0]));
        Promote(matches, entries);
        CascadeReplace.Execute(
            competition,
            swiss.Id,
            new CascadeReplaceTarget(StructureResolutionOccupantTarget.Population, entries[0].Value, null, null),
            [league, swiss],
            new[] { league, swiss }.DrawsByStage(),
            matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        swiss.FindSlot("S1")!.EntryId.Should().Be(entries[1]);
        swiss.FindSlot("S1")!.ResolutionProvenance!.Kind.Should().Be(ResolutionProvenanceKind.Tirage);
        swiss.CompositionEntries.Select(entry => entry.EntryId).Should().Equal(entries[1]);

        QualifiedSwiss(out competition, out league, out swiss, out entries, out matches);
        swiss.AssignEntryToSlot("S1", entries[0], CompetitionInboundFeeds.For(swiss, [league, swiss]), _clock);
        Promote(matches, entries);
        CascadeReplace.Execute(
            competition,
            swiss.Id,
            new CascadeReplaceTarget(StructureResolutionOccupantTarget.Population, entries[0].Value, null, null),
            [league, swiss],
            new[] { league, swiss }.DrawsByStage(),
            matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        swiss.FindSlot("S1")!.EntryId.Should().Be(entries[1]);
        swiss.FindSlot("S1")!.ResolutionProvenance!.Kind.Should().Be(ResolutionProvenanceKind.Directe);
        swiss.CompositionEntries.Select(entry => entry.EntryId).Should().Equal(entries[1]);
    }

    [Fact]
    public void Replace_refuses_a_team_that_already_occupies_another_swiss_case()
    {
        QualifiedSwiss(out var competition, out var league, out var swiss, out var entries, out var matches);
        swiss.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.Tirage(DrawId.New(), "S1", entries[0]));
        swiss.AddResolvedPopulationEntry(entries[1], _clock, ResolutionProvenance.NonVerifiee());
        swiss.AssignEntryToSlot("S2", entries[1], CompetitionInboundFeeds.For(swiss, [league, swiss]), _clock);
        Promote(matches, entries);

        var act = () => CascadeReplace.Execute(
            competition,
            swiss.Id,
            new CascadeReplaceTarget(StructureResolutionOccupantTarget.Population, entries[0].Value, null, null),
            [league, swiss],
            new[] { league, swiss }.DrawsByStage(),
            matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DuplicateEntry);
        swiss.FindSlot("S1")!.EntryId.Should().Be(entries[0]);
        swiss.FindSlot("S2")!.EntryId.Should().Be(entries[1]);
    }

    [Fact]
    public void Replace_refuses_a_swiss_case_whose_pair_already_has_a_match()
    {
        QualifiedSwiss(out var competition, out var league, out var swiss, out var entries, out var matches);
        swiss.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.Tirage(DrawId.New(), "S1", entries[0]));
        swiss.AddResolvedPopulationEntry(entries[2], _clock, ResolutionProvenance.NonVerifiee());
        swiss.AssignEntryToSlot("S2", entries[2], CompetitionInboundFeeds.For(swiss, [league, swiss]), _clock);
        PrepareStage.Execute(swiss, new[] { league, swiss }.DrawsByStage(), [league, swiss], _clock);
        var created = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            swiss,
            swiss.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [league, swiss],
            new Dictionary<StageId, StageStandingPenalties>());
        Promote(matches, entries);

        var act = () => CascadeReplace.Execute(
            competition,
            swiss.Id,
            new CascadeReplaceTarget(StructureResolutionOccupantTarget.Population, entries[0].Value, null, null),
            [league, swiss],
            new[] { league, swiss }.DrawsByStage(),
            [.. matches, .. created.CreatedMatches],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.MaterializedOpponentConflict);
        swiss.FindSlot("S1")!.EntryId.Should().Be(entries[0]);
    }

    [Fact]
    public void Schematic_exposes_expected_form_teams_and_fed_cases_are_not_placeable()
    {
        var competition = Competition.Create(new CompetitionName("Schematic"), SampleRegulations.Standard(), _clock);
        var (source, group, _, _) = OneGroup(competition);
        var swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(3, 4));
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Top, 1),
                    PathDestination.ForForm(swiss.Id)),
                new QualificationPath(
                    2,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Top, 2),
                    PathDestination.ForSlot(swiss.Id, "S2"))
            ]),
            _clock);

        var schematic = StageSchematicAssembler.Assemble(swiss, swiss.DrawsOf(), competition, [source, swiss], new Dictionary<StageId, StageStandingPenalties>());

        schematic.ExpectedFormParticipants.Should().NotBeNull();
        schematic.ExpectedFormParticipants!.Pending.Should().NotBeEmpty();
        schematic.Cases.Single(item => item.FormPosition.SlotKey == "S2").Placeable.Should().BeFalse();
        schematic.Cases.Single(item => item.FormPosition.SlotKey == "S1").Placeable.Should().BeTrue();
    }

    [Fact]
    public void Reprise_counts_existing_data_without_writing_it()
    {
        var competition = Competition.Create(new CompetitionName("Reprise"), SampleRegulations.Standard(), _clock);
        var directOnly = Stage.Create(
            competition.Id,
            new StageName("DirectOnly"),
            SampleRegulations.Standard(),
            _clock);
        directOnly.SetSwissSettings(new SwissSettings(3, 4));
        var directEntries = Enumerable.Range(0, 4)
            .Select(index => competition.AddEntry(TeamId.New(), $"D{index}", _clock).Id)
            .ToArray();
        directOnly.ReplaceAffectationAuthoring(directEntries, _clock);
        for (var index = 0; index < directEntries.Length; index++)
        {
            directOnly.AssignEntryToSlot($"S{index + 1}", directEntries[index], CompetitionInboundFeeds.For(directOnly, [directOnly]), _clock);
        }

        directOnly.Prepare(_clock);
        SwissCaseRoundOne.Materialize(competition, directOnly, directOnly.DrawsOf(), _clock, [directOnly]);
        var clearEntry = typeof(Slot).GetMethod("ClearEntry", BindingFlags.Instance | BindingFlags.NonPublic);
        clearEntry!.Invoke(directOnly.FindSlot("S1"), null);

        var slotTarget = Stage.Create(
            competition.Id,
            new StageName("SlotTarget"),
            SampleRegulations.Standard(),
            _clock);
        slotTarget.SetSwissSettings(new SwissSettings(3));

        var running = Stage.Create(competition.Id, new StageName("Running"), SampleRegulations.Standard(), _clock);
        running.SetSwissSettings(new SwissSettings(3, 4));
        for (var i = 1; i <= 4; i++)
        {
            var filled = competition.AddEntry(TeamId.New(), $"T{i}", _clock).Id;
            running.AddResolvedPopulationEntry(filled, _clock, ResolutionProvenance.NonVerifiee());
            running.ApplyResolvedEntry($"S{i}", filled, _clock, ResolutionProvenance.NonVerifiee());
        }

        running.Prepare(_clock);
        var roundOne = SwissCaseRoundOne.Materialize(competition, running, running.DrawsOf(), _clock, [running]);
        var extra = competition.AddEntry(TeamId.New(), "Extra", _clock).Id;
        running.AddResolvedPopulationEntry(extra, _clock, ResolutionProvenance.NonVerifiee());
        running.Start(_clock, MaterializedParticipantSnapshots.FromMatches(roundOne));

        var cup = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        cup.AddSlot("S1");
        cup.AddSlot("S2");
        cup.AddRound("Final", _clock);
        cup.SeedEntryRoundBracketPairs();
        var source = Stage.Create(competition.Id, new StageName("Source"), SampleRegulations.Standard(), _clock);
        var group = source.AddGroup("A", _clock);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Top, 1),
                    PathDestination.ForSlot(slotTarget.Id, "S1")),
                new QualificationPath(
                    2,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Top, 2),
                    PathDestination.ForSlot(cup.Id, "GONE"))
            ]),
            _clock);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            cup,
            new ProgressionRules(
            [
                new ProgressionPath(
                    cup.BracketPairs.Single().PairKey,
                    ProgressionOutcome.Winner,
                    PathDestination.ForForm(slotTarget.Id))
            ]),
            _clock,
            [cup, slotTarget]);
        var bare = Stage.Create(competition.Id, new StageName("Bare"), SampleRegulations.Standard(), _clock);
        bare.SetSwissSettings(new SwissSettings(2));
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                .. source.Regulation.QualificationRules!.Paths,
                new QualificationPath(
                    3,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Top, 1),
                    PathDestination.ForPopulation(bare.Id)),
                new QualificationPath(
                    4,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Top, 3),
                    PathDestination.ForForm(running.Id))
            ]),
            _clock);

        var report = SwissRoundOneReprise.Apply(
        [
            new SwissRoundOneRepriseCompetition(
                competition,
                [directOnly, running, cup, source, bare, slotTarget],
                new Dictionary<StageId, IReadOnlyList<Match>>())
        ]);

        report.DirectAssignmentsWithoutOccupant.Should().Be(1);
        report.RunningCompositionSlotGaps.Should().Be(1);
        report.SwissSlotPaths.Should().Be(1);
        report.OrphanCupSlotPaths.Should().Be(1);
        report.ProgressionRelations.Should().Be(1);
        report.NonRootLeftWithoutTeamCount.Should().BeGreaterThan(0);
        directOnly.FindSlot("S1")!.EntryId.Should().BeNull();
        bare.SwissSettings!.TeamCount.Should().BeNull();
        running.SwissSettings!.TeamCount.Should().Be(4);
    }

    private void QualifiedSwiss(
        out Competition competition,
        out Stage league,
        out Stage swiss,
        out EntryId[] entries,
        out List<Match> matches)
    {
        competition = CreateCompetition.Execute($"League {Guid.NewGuid():N}", _clock);
        entries = new EntryId[4];
        for (var index = 0; index < entries.Length; index++)
        {
            entries[index] = AddEntry.Execute(competition, $"T{index}", _clock).Id;
        }

        Array.Sort(entries, (left, right) => left.Value.CompareTo(right.Value));
        league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        league.AddMatchday(1, _clock);
        competition.AddStage(league.Id, _clock);
        swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(3, 4), competition.Regulation.EntryRules);
        competition.AddStage(swiss.Id, _clock);
        matches = [];
        for (var home = 0; home < entries.Length; home++)
        {
            for (var away = home + 1; away < entries.Length; away++)
            {
                var match = Match.Create(competition.Id, league.Id, entries[home], entries[away], _clock);
                match.Finish(new MatchResult(ResultType.Played, new Score(entries.Length - home, 0)), _clock);
                matches.Add(match);
            }
        }

        var standing = CalculateStanding.Execute(entries, matches, league.Regulation.StandingRules!, []);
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
        ApplyQualification.Execute(league, standing, [league, swiss], new Dictionary<StageId, StageStandingPenalties>(), _clock);
    }

    private void Promote(IReadOnlyList<Match> matches, EntryId[] entries)
    {
        var match = matches.Single(candidate =>
            candidate.HomeEntryId.Equals(entries[0]) && candidate.AwayEntryId.Equals(entries[1]));
        match.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 10)), _clock);
    }

    private (Stage Source, Group Group, Stage Swiss) GroupsIntoSwiss(int teamCount)
    {
        var competition =
            Competition.Create(new CompetitionName($"G{teamCount}"), SampleRegulations.Standard(), _clock);
        var (source, group, _, _) = OneGroup(competition);
        var swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(3, teamCount));
        return (source, group, swiss);
    }

    private (Stage Source, Group Group, EntryId First, Dictionary<GroupId, Standing> Standings) OneGroup(
        Competition competition)
    {
        var source = Stage.Create(competition.Id, new StageName("Poules"), SampleRegulations.Standard(), _clock);
        var group = source.AddGroup("A", _clock);
        var first = competition.AddEntry(TeamId.New(), "A1", _clock).Id;
        var second = competition.AddEntry(TeamId.New(), "A2", _clock).Id;
        source.AssignEntryToGroup(group.Id, first);
        source.AssignEntryToGroup(group.Id, second);
        return (source, group, first,
            new Dictionary<GroupId, Standing> { [group.Id] = StandingOf((first, 1, 6), (second, 2, 3)) });
    }
}
