// -----------------------------------------------------------------------
// <copyright file="StructureMaterializeAssemblerTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class StructureMaterializeAssemblerTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 16, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Championship_materialize_command_disabled_while_stage_is_Draft()
    {
        var situation = TestCompetition.Create("Champ draft", _clock)
            .WithTeams("A", "B", "C")
            .WithStructure(StructureIntent.Championship());
        var stage = situation.RequirePrimaryStage();
        stage.Status.Should().Be(StageStatus.Draft);

        var view = StructureViewAssembler.Assemble(situation.Competition, situation.Stages, situation.Stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Should().ContainSingle().Subject;

        var materialize = hub.Materialize;
        materialize.Should().NotBeNull();
        materialize.CommandEnabled.Should().BeFalse();
        materialize.EligibleCount.Should().Be(0);
    }

    [Fact]
    public void Championship_ready_incomplete_roster_projects_PhaseRosterIncomplete()
    {
        var competition = CreateCompetition.Execute("Form partial", _clock);
        var source = Stage.Create(
            competition.Id,
            new StageName("Poules"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        competition.AddStage(source.Id, _clock);
        _ = source.AddGroup("A", _clock);
        _ = source.AddGroup("B", _clock);
        source.AddMatchday(1, _clock);

        var champ = Stage.Create(competition.Id, new StageName("Championnat"), SampleRegulations.Standard(), _clock);
        champ.AddMatchday(1, _clock);
        competition.AddStage(champ.Id, _clock);
        var e1 = competition.AddEntry(TeamId.New(), "E1", _clock).Id;
        var e2 = competition.AddEntry(TeamId.New(), "E2", _clock).Id;
        champ.ReplaceAffectationAuthoring([e1, e2], _clock);

        ReplaceStageQualificationRules.Execute(
            source,
            source.DrawsOf(),
            [
                new QualificationIntentSpec(
                    Guid.NewGuid(),
                    1,
                    QualificationIntentSourceKind.EachGroup,
                    1,
                    2,
                    champ.Id.Value,
                    DestinationForm: true)
            ],
            _clock,
            [source]);

        PrepareStage.Execute(champ, new[] { source, champ }.DrawsByStage(), [source, champ], _clock);
        champ.Status.Should().Be(StageStatus.Ready);

        var materialize = StructureMaterializeAssembler.Assemble(
            competition,
            champ,
            champ.DrawsOf(),
            [source, champ],
            [],
            new Dictionary<StageId, StageStandingPenalties>())!;

        materialize.CommandEnabled.Should().BeFalse();
        materialize.DeterminedCount.Should().Be(0);
        materialize.DisabledReason.Should()
            .Be(StructureMaterializeDisabledReasons.PhaseRosterIncomplete);
    }

    [Fact]
    public void Hub_championship_ready_before_materialize_exposes_zero_matchdays()
    {
        var situation = TestCompetition.Create("Champ", _clock)
            .WithTeams("A", "B", "C")
            .WithStructure(StructureIntent.Championship());
        var stage = situation.PreparePrimaryStageForMaterialization();

        var hub = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();

        hub.MatchCount.Should().Be(0);
        hub.MatchdayCount.Should().Be(0);
        stage.Matchdays.Count.Should().Be(1);
        hub.ConfiguredMatchdayCount.Should().Be(0);
    }

    [Fact]
    public void Championship_create_is_counts_only_without_pair_rows()
    {
        var situation = TestCompetition.Create("Champ", _clock)
            .WithTeams("A", "B", "C")
            .WithStructure(StructureIntent.Championship());
        situation.PreparePrimaryStageForMaterialization();

        var view = StructureViewAssembler.Assemble(situation.Competition, situation.Stages, situation.Stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var materialize = view.Stages.Should().ContainSingle().Subject.Materialize;

        materialize.Should().NotBeNull();
        materialize.CommandCode.Should().Be(OverviewAssembler.ActionMaterializeMatches);
        materialize.LabelVariant.Should().Be(OverviewAssembler.LabelVariantCreate);
        materialize.DeterminedCount.Should().Be(3);
        materialize.EligibleCount.Should().Be(3);
        materialize.MaterializedCount.Should().Be(0);
        materialize.CommandEnabled.Should().BeTrue();
        materialize.Confrontations.Should().BeEmpty();
    }

    [Fact]
    public void Championship_complete_when_some_matches_exist()
    {
        var situation = TestCompetition.Create("Champ", _clock)
            .WithTeams("A", "B", "C")
            .WithStructure(StructureIntent.Championship());
        var stage = situation.RequirePrimaryStage();
        var ids = situation.Competition.Entries.Select(entry => entry.Id).OrderBy(id => id.Value).ToArray();
        var fixture = stage.AddFixture(stage.Matchdays[0].Id, _clock);
        var match = Match.Create(situation.Competition.Id, stage.Id, ids[0], ids[1], _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        situation.PreparePrimaryStageForMaterialization();

        var view = StructureViewAssembler.Assemble(
            situation.Competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
            {
                [stage.Id] = [Summary(match)]
            });
        var materialize = view.Stages[0].Materialize!;

        materialize.LabelVariant.Should().Be(OverviewAssembler.LabelVariantComplete);
        materialize.DeterminedCount.Should().Be(3);
        materialize.MaterializedCount.Should().Be(1);
        materialize.EligibleCount.Should().Be(2);
        materialize.CommandEnabled.Should().BeTrue();
        materialize.Confrontations.Should().BeEmpty();
    }

    [Fact]
    public void Groups_not_ready_exposes_placement_progress_for_matchs_gauge()
    {
        var competition = CreateCompetition.Execute("Groups partial", _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        var configured = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 2),
            _clock,
            [],
            TestStageDraws.Empty);
        var stage = configured.Stage;
        var entry = competition.Entries[0].Id;
        stage.AssignEntryToGroup(stage.Groups[0].Id, entry);
        StageMaterializationTestSupport.EnsureReadyForMaterialize(competition, stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var view = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var materialize = view.Stages[0].Materialize!;

        materialize.DisabledReason.Should().Be(StructureMaterializeDisabledReasons.GroupsNotReady);
        materialize.GroupsPlacementFilledCount.Should().Be(1);
        materialize.GroupsPlacementCapacityCount.Should().Be(4);
        materialize.ProspectiveConfrontationCount.Should().Be(2);
        materialize.Confrontations.Should().BeEmpty();
    }

    [Fact]
    public void Groups_lists_determined_pairs_and_keeps_command_when_uncovered()
    {
        var competition = CreateCompetition.Execute("Groups", _clock);
        var e1 = AddEntry.Execute(competition, "A", _clock);
        var e2 = AddEntry.Execute(competition, "B", _clock);
        var e3 = AddEntry.Execute(competition, "C", _clock);
        var e4 = AddEntry.Execute(competition, "D", _clock);
        var configured = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 2),
            _clock,
            [],
            TestStageDraws.Empty);
        var stage = configured.Stage;
        stage.AssignEntryToGroup(stage.Groups[0].Id, e1.Id);
        stage.AssignEntryToGroup(stage.Groups[0].Id, e2.Id);
        stage.AssignEntryToGroup(stage.Groups[1].Id, e3.Id);
        stage.AssignEntryToGroup(stage.Groups[1].Id, e4.Id);
        StageMaterializationTestSupport.EnsureReadyForMaterialize(competition, stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var view = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var materialize = view.Stages[0].Materialize!;

        materialize.CommandCode.Should().Be(OverviewAssembler.ActionMaterializeMatches);
        materialize.Confrontations.Should().HaveCount(2);
        materialize.CommandEnabled.Should().BeTrue();
        materialize.LabelVariant.Should().Be(OverviewAssembler.LabelVariantCreate);
        materialize.Confrontations.Should().OnlyContain(row => row.Determined && row.Eligible && !row.Selectable);
    }

    [Fact]
    public void Ready_cup_keeps_slot_actions_when_matches_attached_but_entry_round_incomplete()
    {
        var situation = TestCompetition.Create("Cup partial mat", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.NonVerifiee());
        situation.PreparePrimaryStage();
        MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        var view = StructureViewAssembler.Assemble(situation.Competition, situation.Stages, situation.Stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages[0];

        hub.Actions.Should().Contain(StructureViewAssembler.ActionAssignEntryToSlot);
        hub.Actions.Should().Contain(StructureViewAssembler.ActionReplaceAffectationAuthoring);
    }

    [Fact]
    public void Cup_reports_canonical_entry_round_progress_when_incomplete()
    {
        var situation = TestCompetition.Create("Cup partial", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.NonVerifiee());
        stage.Prepare(_clock);

        var view = StructureViewAssembler.Assemble(situation.Competition, situation.Stages, situation.Stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var materialize = view.Stages[0].Materialize!;

        materialize.CanonicalEntryPairCount.Should().Be(2);
        materialize.UndeterminedCanonicalEntryPairCount.Should().Be(1);
    }

    [Fact]
    public void Cup_SF_with_progression_fed_slot_reports_single_canonical_entry_pair_complete_for_start()
    {
        var competition = CreateCompetition.Execute("Cup SF placement", _clock);
        var source = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        var round = source.AddRound("QF", null, _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        source.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");

        var destination = Stage.Create(competition.Id, new StageName("SF"), SampleRegulations.Standard(), _clock);
        var destinationRound = destination.AddRound("SF", null, _clock);
        destination.AddSlot("SF1-A");
        destination.AddSlot("SF1-B");
        destination.ReplaceBracketPairs([new BracketPair("P1", "SF1-A", "SF1-B")]);
        destination.AddFixture(destinationRound.Id, _clock, "SF1-A", "SF1-B", "P1");
        var direct = EntryId.New();
        destination.ReplaceAffectationAuthoring([direct], _clock);
        destination.AssignEntryToSlot("SF1-A", direct, CompetitionInboundFeeds.For(destination, [destination]), _clock);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForSlot(destination.Id, "SF1-B"))
            ]),
            _clock,
            [source, destination]);
        destination.Prepare(_clock);

        var materialize = StructureMaterializeAssembler.Assemble(
            competition,
            destination,
            destination.DrawsOf(),
            [source, destination],
            [],
            new Dictionary<StageId, StageStandingPenalties>())!;

        materialize.CanonicalEntryPairCount.Should().Be(1,
            "shared entry-round pair selection uses bracket round-1 pairs without CupShape");
        materialize.UndeterminedCanonicalEntryPairCount.Should().Be(0);
        CupCanonicalEntryRoundStartGate.BlocksStart(competition, destination, destination.DrawsOf(), [source, destination], new Dictionary<StageId, StageStandingPenalties>())
            .Should()
            .BeFalse();
    }

    [Fact]
    public void Cup_lists_pair_keys_and_selection_flags()
    {
        var situation = TestCompetition.Create("Cup", _clock)
            .WithTeams("Alpha", "Bravo")
            .WithStructure(StructureIntent.Cup(2));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry(stage.Slots[0].SlotKey, entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry(stage.Slots[1].SlotKey, entries[1], _clock, ResolutionProvenance.NonVerifiee());
        stage.Prepare(_clock);

        var view = StructureViewAssembler.Assemble(situation.Competition, situation.Stages, situation.Stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var materialize = view.Stages[0].Materialize!;

        materialize.CommandCode.Should().Be(OverviewAssembler.ActionMaterializeFromOccupiedSlots);
        materialize.CommandEnabled.Should().BeTrue();
        materialize.Confrontations.Should().ContainSingle();
        var row = materialize.Confrontations[0];
        row.Key.Should().Be(stage.BracketPairs[0].PairKey);
        row.Selectable.Should().BeTrue();
        row.Eligible.Should().BeTrue();
        row.Determined.Should().BeTrue();
        row.SideA.Should().Be("Alpha");
        row.SideB.Should().Be("Bravo");
    }

    [Fact]
    public void Cup_materialize_lists_confrontations_in_natural_pair_key_order()
    {
        var competition = CreateCompetition.Execute("Cup natural order", _clock);
        var stage = Stage.Create(competition.Id, new StageName("KO"), SampleRegulations.Standard(), _clock);
        stage.AddRound("R1", new TieFormat(TieFormat.SingleLeg, false), _clock);
        var pairs = new List<BracketPair>();
        for (var i = 1; i <= 11; i++)
        {
            stage.AddSlot($"S{i}-A");
            stage.AddSlot($"S{i}-B");
            pairs.Add(new BracketPair($"P{i}", $"S{i}-A", $"S{i}-B"));
        }

        stage.ReplaceBracketPairs([.. pairs.OrderByDescending(pair => pair.PairKey, StringComparer.Ordinal)]);
        stage.Prepare(_clock);

        var materialize = StructureMaterializeAssembler.Assemble(
            competition,
            stage,
            stage.DrawsOf(),
            [stage],
            [],
            new Dictionary<StageId, StageStandingPenalties>())!;

        materialize.Confrontations.Select(row => row.Key)
            .Should()
            .Equal(Enumerable.Range(1, 11).Select(index => $"P{index}"));
    }

    [Fact]
    public void Cup_exhausted_when_fixture_already_bound()
    {
        var situation = TestCompetition.Create("Cup", _clock)
            .WithTeams("Alpha", "Bravo")
            .WithStructure(StructureIntent.Cup(2));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry(stage.Slots[0].SlotKey, entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry(stage.Slots[1].SlotKey, entries[1], _clock, ResolutionProvenance.NonVerifiee());
        stage.Prepare(_clock);
        var result = MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            [],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        result.CreatedMatches.Should().NotBeEmpty();

        var view = StructureViewAssembler.Assemble(situation.Competition, situation.Stages, situation.Stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var materialize = view.Stages[0].Materialize!;

        materialize.LabelVariant.Should().Be(StructureMaterializeAssembler.LabelVariantExhausted);
        materialize.CommandEnabled.Should().BeFalse();
        materialize.Confrontations[0].Materialized.Should().BeTrue();
        materialize.Confrontations[0].Selectable.Should().BeFalse();
        materialize.DisabledReason.Should().BeNull();
    }

    [Fact]
    public void Cup_tree_running_with_eligible_round2_enables_materialize_command()
    {
        var competition = CreateCompetition.Execute("CupTree-Run", _clock);
        var configured = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(8, 4, false),
            _clock,
            [],
            TestStageDraws.Empty);
        var stage = configured.Stage;
        const int entryCount = 16;
        var entries = new List<EntryId>(entryCount);
        for (var i = 0; i < entryCount; i++)
        {
            entries.Add(competition.AddEntry(TeamId.New(), $"Team {i + 1}", _clock).Id);
        }

        stage.ReplaceAffectationAuthoring(entries, _clock);
        for (var i = 0; i < entryCount; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i], _clock, ResolutionProvenance.NonVerifiee());
        }

        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var entryRoundMaterialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        StartStage.ExecuteForLoadedMatches(stage, _clock, entryRoundMaterialized.CreatedMatches);
        stage.Status.Should().Be(StageStatus.Running);

        var materialize = StructureMaterializeAssembler.Assemble(
            competition,
            stage,
            stage.DrawsOf(),
            [stage],
            [],
            new Dictionary<StageId, StageStandingPenalties>())!;

        materialize.CommandEnabled.Should().BeTrue();
        materialize.DisabledReason.Should().BeNull();
        materialize.EligibleCount.Should().Be(4);
    }

    [Fact]
    public void Groups_running_partial_materialization_sets_structure_not_mutable_reason()
    {
        var competition = CreateCompetition.Execute("Running", _clock);
        var e1 = AddEntry.Execute(competition, "A", _clock);
        var e2 = AddEntry.Execute(competition, "B", _clock);
        var e3 = AddEntry.Execute(competition, "C", _clock);
        var e4 = AddEntry.Execute(competition, "D", _clock);
        var configured = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 2),
            _clock,
            [],
            TestStageDraws.Empty);
        var stage = configured.Stage;
        stage.AssignEntryToGroup(stage.Groups[0].Id, e1.Id);
        stage.AssignEntryToGroup(stage.Groups[0].Id, e2.Id);
        stage.AssignEntryToGroup(stage.Groups[1].Id, e3.Id);
        stage.AssignEntryToGroup(stage.Groups[1].Id, e4.Id);
        var (home, away) = MaterializeMatches
            .BuildRoundRobinRounds([.. stage.Groups[0].EntryIds], stage.MatchGenerationFormat)[0][0];
        var fixture = stage.AddFixture(stage.Matchdays[0].Id, _clock);
        var match = Match.Create(competition.Id, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);

        var view = StructureViewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
            {
                [stage.Id] = [Summary(match)]
            });
        var materialize = view.Stages[0].Materialize!;

        materialize.CommandEnabled.Should().BeFalse();
        materialize.MaterializedCount.Should().Be(1);
        materialize.DeterminedCount.Should().Be(2);
        materialize.DisabledReason.Should().Be(StructureMaterializeDisabledReasons.StructureNotMutable);
    }

    [Fact]
    public void Groups_idle_when_no_determined_pairs_sets_no_determined_reason()
    {
        var competition = CreateCompetition.Execute("Idle", _clock);
        _ = AddEntry.Execute(competition, "A", _clock);
        _ = AddEntry.Execute(competition, "B", _clock);
        var configured = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 2),
            _clock,
            [],
            TestStageDraws.Empty);
        var stage = configured.Stage;

        var view = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var materialize = view.Stages[0].Materialize!;

        materialize.CommandEnabled.Should().BeFalse();
        materialize.DeterminedCount.Should().Be(0);
        materialize.DisabledReason.Should().Be(StructureMaterializeDisabledReasons.StructureNotMutable);
    }

    [Fact]
    public void Championship_create_does_not_set_disabled_reason()
    {
        var situation = TestCompetition.Create("Champ", _clock)
            .WithTeams("A", "B", "C")
            .WithStructure(StructureIntent.Championship());
        situation.PreparePrimaryStageForMaterialization();

        var view = StructureViewAssembler.Assemble(situation.Competition, situation.Stages, situation.Stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var materialize = view.Stages[0].Materialize!;

        materialize.CommandEnabled.Should().BeTrue();
        materialize.DisabledReason.Should().BeNull();
    }

    [Fact]
    public void Cup_progression_projected_pair_shows_determined_but_not_eligible_without_slot_apply()
    {
        var competition = CreateCompetition.Execute("Cup SF prog", _clock);
        var hyeres = competition.AddEntry(TeamId.New(), "ES Hyères", _clock);
        var menton = competition.AddEntry(TeamId.New(), "FC Menton", _clock);
        var fillerA = competition.AddEntry(TeamId.New(), "Filler A", _clock);
        var fillerB = competition.AddEntry(TeamId.New(), "Filler B", _clock);
        var source = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        source.AddRound("QF", new TieFormat(TieFormat.SingleLeg, false), _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        source.AddSlot("KO-C");
        source.AddSlot("KO-D");
        source.ReplaceBracketPairs(
        [
            new BracketPair("P1", "KO-A", "KO-B"),
            new BracketPair("P2", "KO-C", "KO-D")
        ]);
        competition.AddStage(source.Id, _clock);

        var destination = Stage.Create(competition.Id, new StageName("SF"), SampleRegulations.Standard(), _clock);
        destination.AddRound("SF", new TieFormat(TieFormat.SingleLeg, false), _clock);
        destination.AddSlot("S1");
        destination.AddSlot("S2");
        destination.AddSlot("S3");
        destination.AddSlot("S4");
        destination.ReplaceBracketPairs(
        [
            new BracketPair("P1", "S1", "S2"),
            new BracketPair("P2", "S3", "S4")
        ]);
        competition.AddStage(destination.Id, _clock);

        var fixtureP1 = source.AddFixture(source.Rounds[0].Id, _clock, "KO-A", "KO-B", "P1");
        source.ApplyResolvedEntry("KO-A", menton.Id, _clock, ResolutionProvenance.NonVerifiee());
        source.ApplyResolvedEntry("KO-B", fillerA.Id, _clock, ResolutionProvenance.NonVerifiee());
        var matchP1 = Match.Create(competition.Id, source.Id, menton.Id, fillerA.Id, _clock);
        matchP1.Start(_clock);
        matchP1.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        source.AttachMatch(fixtureP1.Id, matchP1.Id, 1, _clock);

        var fixtureP2 = source.AddFixture(source.Rounds[0].Id, _clock, "KO-C", "KO-D", "P2");
        source.ApplyResolvedEntry("KO-C", hyeres.Id, _clock, ResolutionProvenance.NonVerifiee());
        source.ApplyResolvedEntry("KO-D", fillerB.Id, _clock, ResolutionProvenance.NonVerifiee());
        var matchP2 = Match.Create(competition.Id, source.Id, hyeres.Id, fillerB.Id, _clock);
        matchP2.Start(_clock);
        matchP2.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        source.AttachMatch(fixtureP2.Id, matchP2.Id, 1, _clock);

        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P2",
                    ProgressionOutcome.Winner,
                    PathDestination.ForSlot(destination.Id, "S1")),
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForSlot(destination.Id, "S2"))
            ]),
            _clock,
            [source, destination]);
        destination.Prepare(_clock);

        var summaries = new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
        {
            [source.Id] = [Summary(matchP1), Summary(matchP2)]
        };

        var view = StructureViewAssembler.Assemble(
            competition,
            [source, destination],
            new[] { source, destination }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: summaries);
        var hub = view.Stages.Single(stage => stage.StageId == destination.Id.Value);
        var materialize = hub.Materialize!;

        materialize.DeterminedCount.Should().Be(1);
        materialize.EligibleCount.Should().Be(2);
        materialize.CommandEnabled.Should().BeTrue();
        materialize.Confrontations.Should().ContainSingle(row =>
            row.Key == "P1" && row.Determined && row.Eligible && row.SideA == "ES Hyères" && row.SideB == "FC Menton");
    }

    [Fact]
    public void Cup_ready_partial_entry_materialization_keeps_create_matches_cta_disabled()
    {
        var competition = CreateCompetition.Execute("Cup SF partial", _clock);
        var hyeres = competition.AddEntry(TeamId.New(), "ES Hyères", _clock);
        var menton = competition.AddEntry(TeamId.New(), "FC Menton", _clock);
        var fillerA = competition.AddEntry(TeamId.New(), "Filler A", _clock);
        var fillerB = competition.AddEntry(TeamId.New(), "Filler B", _clock);
        var source = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        source.AddRound("QF", new TieFormat(TieFormat.SingleLeg, false), _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        source.AddSlot("KO-C");
        source.AddSlot("KO-D");
        source.ReplaceBracketPairs(
        [
            new BracketPair("P1", "KO-A", "KO-B"),
            new BracketPair("P2", "KO-C", "KO-D")
        ]);
        competition.AddStage(source.Id, _clock);

        var destination = Stage.Create(competition.Id, new StageName("SF"), SampleRegulations.Standard(), _clock);
        destination.AddRound("SF", new TieFormat(TieFormat.SingleLeg, false), _clock);
        destination.AddSlot("S1");
        destination.AddSlot("S2");
        destination.AddSlot("S3");
        destination.AddSlot("S4");
        destination.ReplaceBracketPairs(
        [
            new BracketPair("P1", "S1", "S2"),
            new BracketPair("P2", "S3", "S4")
        ]);
        competition.AddStage(destination.Id, _clock);

        var fixtureP1 = source.AddFixture(source.Rounds[0].Id, _clock, "KO-A", "KO-B", "P1");
        source.ApplyResolvedEntry("KO-A", menton.Id, _clock, ResolutionProvenance.NonVerifiee());
        source.ApplyResolvedEntry("KO-B", fillerA.Id, _clock, ResolutionProvenance.NonVerifiee());
        var matchP1 = Match.Create(competition.Id, source.Id, menton.Id, fillerA.Id, _clock);
        matchP1.Start(_clock);
        matchP1.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        source.AttachMatch(fixtureP1.Id, matchP1.Id, 1, _clock);

        var fixtureP2 = source.AddFixture(source.Rounds[0].Id, _clock, "KO-C", "KO-D", "P2");
        source.ApplyResolvedEntry("KO-C", hyeres.Id, _clock, ResolutionProvenance.NonVerifiee());
        source.ApplyResolvedEntry("KO-D", fillerB.Id, _clock, ResolutionProvenance.NonVerifiee());
        var matchP2 = Match.Create(competition.Id, source.Id, hyeres.Id, fillerB.Id, _clock);
        matchP2.Start(_clock);
        matchP2.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        source.AttachMatch(fixtureP2.Id, matchP2.Id, 1, _clock);

        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P2",
                    ProgressionOutcome.Winner,
                    PathDestination.ForSlot(destination.Id, "S1")),
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForSlot(destination.Id, "S2"))
            ]),
            _clock,
            [source, destination]);
        destination.Prepare(_clock);
        destination.ApplyResolvedEntry("S1", hyeres.Id, _clock, ResolutionProvenance.NonVerifiee());
        destination.ApplyResolvedEntry("S2", menton.Id, _clock, ResolutionProvenance.NonVerifiee());
        destination.AddResolvedPopulationEntry(hyeres.Id, _clock, ResolutionProvenance.NonVerifiee());
        destination.AddResolvedPopulationEntry(menton.Id, _clock, ResolutionProvenance.NonVerifiee());

        var summaries = new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
        {
            [source.Id] = [Summary(matchP1), Summary(matchP2)]
        };
        var stages = new[] { source, destination };

        MaterializeCupFromOccupiedSlots.Execute(
            competition,
            destination,
            destination.DrawsOf(),
            ["P1"],
            [],
            _clock,
            stages,
            new Dictionary<StageId, StageStandingPenalties>(),
            summaries);

        var view = StructureViewAssembler.Assemble(competition, stages, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>(), matchSummariesByStage: summaries);
        var hub = view.Stages.Single(stage => stage.StageId == destination.Id.Value);
        var presentation = hub.MatchProductionPresentation!;

        presentation.Materialize.Visible.Should().BeTrue();
        presentation.Materialize.Enabled.Should().BeTrue();
        presentation.Materialize.DisabledReason.Should().BeNull();
        presentation.PrimaryGauge.Current.Should().Be(1);
    }

    private static MatchSummaryRow Summary(Match match) =>
        new(match.Id, match.StageId, match.Status, match.HomeEntryId, match.AwayEntryId, match.Result);
}
