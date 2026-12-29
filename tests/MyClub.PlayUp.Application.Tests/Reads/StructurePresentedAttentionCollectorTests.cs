// -----------------------------------------------------------------------
// <copyright file="StructurePresentedAttentionCollectorTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class StructurePresentedAttentionCollectorTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 9, 30, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Collect_reports_PopulationShortfall_when_occupancy_below_Places_N()
    {
        var competition = CreateCompetition.Execute("U1 shortfall", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);

        var poules = Stage.Create(
            competition.Id,
            new StageName("Poules"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        competition.AddStage(poules.Id, _clock);
        poules.AddGroup("A", _clock);
        poules.AddGroup("B", _clock);
        poules.SetPlacesPerGroup(4);
        poules.AddMatchday(1, _clock);

        var view = StructureViewAssembler.Assemble(competition, [poules], new[] { poules }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Single();
        hub.CompositionCapacity.Should().Be(8);

        hub.StructureIssues.Should().Contain(CompetitionFlowAnalyzer.PopulationShortfall);

        var items = new List<NeedsAttentionItemDto>();
        StructurePresentedAttentionCollector.Collect(view, items);

        items.Should().Contain(item =>
            item.Source == CompetitionFlowAnalyzer.PopulationShortfall
            && item.Severity == NeedsAttentionAssembler.SeverityWarning
            && item.TargetId == poules.Id.Value.ToString());

        var readyHub = hub with { Status = StageStatus.Ready };
        var readyView = view with { Stages = [readyHub] };
        var readyItems = new List<NeedsAttentionItemDto>();
        StructurePresentedAttentionCollector.Collect(readyView, readyItems);
        readyItems.Should().Contain(item =>
            item.Source == CompetitionFlowAnalyzer.PopulationShortfall
            && item.Severity == NeedsAttentionAssembler.SeverityBlocking);
    }

    [Fact]
    public void ProjectPresentedIssueCodes_drops_ExpectedRank_when_AuthoredAward_present()
    {
        var codes = new[] { "AuthoredAwardUnreachable", "ExpectedRankUnreachable" };
        StructurePresentedAttentionCollector.ProjectPresentedIssueCodes(codes)
            .Should().Equal("AuthoredAwardUnreachable");
    }

    [Fact]
    public void ProjectPresentedStageIssueCodes_drops_SlotFeedMissing_when_draw_awaiting_apply()
    {
        var competition = CreateCompetition.Execute("Draw awaiting", _clock);
        for (var i = 0; i < 4; i++)
        {
            competition.AddEntry(TeamId.New(), $"Team {i + 1}", _clock);
        }

        var groups = Stage.Create(
            competition.Id,
            new StageName("Groupes"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        competition.AddStage(groups.Id, _clock);
        groups.AddGroup("A", _clock);
        groups.SetPlacesPerGroup(4);
        groups.AddMatchday(1, _clock);
        groups.ReplaceDrawRules(
            new DrawRules(DrawMode.Random, potRules: new PotRules(2)),
            _clock);
        groups.CreateDraw(DrawResolutionKind.Group, _clock);

        var view = StructureViewAssembler.Assemble(competition, [groups], new[] { groups }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Single();
        hub.DrawExecutionBadge.Should().Be(StructureDrawExecutionBadge.InProgress);

        var presented = StructurePresentedAttentionCollector.ProjectPresentedStageIssueCodes(
            [CompetitionFlowAnalyzer.SlotFeedMissing],
            hub);

        presented.Should().NotContain(CompetitionFlowAnalyzer.SlotFeedMissing);
    }

    [Fact]
    public void ProjectPresentedStageIssueCodes_keeps_SlotFeedMissing_on_stage_without_awaiting_draw()
    {
        var competition = CreateCompetition.Execute("Feeds", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);

        var source = Stage.Create(
            competition.Id,
            new StageName("Poules"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        competition.AddStage(source.Id, _clock);
        source.AddGroup("A", _clock);
        source.AddMatchday(1, _clock);

        var target = Stage.Create(
            competition.Id,
            new StageName("KO"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(target.Id, _clock);
        target.AddRound("QF", _clock);
        target.AddSlot("SF1-A");
        target.AddSlot("SF1-B");

        var view = StructureViewAssembler.Assemble(competition, [source, target], new[] { source, target }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var koHub = view.Stages.Single(s => s.Name == "KO");

        var presented = StructurePresentedAttentionCollector.ProjectPresentedStageIssueCodes(
            [CompetitionFlowAnalyzer.SlotFeedMissing],
            koHub);

        presented.Should().ContainSingle(CompetitionFlowAnalyzer.SlotFeedMissing);
    }

    [Fact]
    public void ProjectPresentedStageIssueCodes_drops_NonRootUnfed_when_PopulationShortfall_present()
    {
        var competition = CreateCompetition.Execute("Quarts unfed", _clock);
        var source = Stage.Create(
            competition.Id,
            new StageName("Poules"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        competition.AddStage(source.Id, _clock);
        source.AddGroup("A", _clock);
        source.AddMatchday(1, _clock);

        var target = Stage.Create(
            competition.Id,
            new StageName("Quarts"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(target.Id, _clock);
        target.AddRound("QF", _clock);
        target.AddSlot("QF1-A");
        target.AddSlot("QF1-B");
        target.AddSlot("QF2-A");
        target.AddSlot("QF2-B");

        var view = StructureViewAssembler.Assemble(competition, [source, target], new[] { source, target }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var qfHub = view.Stages.Single(s => s.Name == "Quarts");

        var items = new List<NeedsAttentionItemDto>();
        StructurePresentedAttentionCollector.Collect(view, items);
        var sources = items
            .Where(item =>
                item.TargetType == "Stage"
                && item.TargetId == qfHub.StageId.ToString())
            .Select(item => item.Source)
            .ToList();

        sources.Should().Contain(CompetitionFlowAnalyzer.PopulationShortfall);
        sources.Should().NotContain(CompetitionFlowAnalyzer.NonRootUnfed);
    }

    [Fact]
    public void Assemble_omits_SlotFeedMissing_when_draw_awaiting_on_groups()
    {
        var competition = CreateCompetition.Execute("Draw awaiting attention", _clock);
        for (var i = 0; i < 4; i++)
        {
            competition.AddEntry(TeamId.New(), $"Team {i + 1}", _clock);
        }

        var groups = Stage.Create(
            competition.Id,
            new StageName("Groupes"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        competition.AddStage(groups.Id, _clock);
        groups.AddGroup("A", _clock);
        groups.SetPlacesPerGroup(4);
        groups.AddMatchday(1, _clock);
        groups.ReplaceDrawRules(
            new DrawRules(DrawMode.Random, potRules: new PotRules(2)),
            _clock);
        groups.CreateDraw(DrawResolutionKind.Group, _clock);

        var attention = NeedsAttentionAssembler.Assemble(
            competition,
            [groups],
            new[] { groups }.DrawsByStage(),
            new Dictionary<StageId, IReadOnlyList<Match>>(),
            new Dictionary<StageId, StageStandingPenalties>());

        attention.Items.Should().NotContain(item =>
            item.Source == CompetitionFlowAnalyzer.SlotFeedMissing);
    }

    [Fact]
    public void Collect_emits_NonRootUnfed_as_warning()
    {
        var competition = CreateCompetition.Execute("Unfed", _clock);
        var root = Stage.Create(
            competition.Id,
            new StageName("Root"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        var leaf = Stage.Create(
            competition.Id,
            new StageName("Leaf"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(root.Id, _clock);
        competition.AddStage(leaf.Id, _clock);
        root.AddGroup("A", _clock);
        root.AddMatchday(1, _clock);
        leaf.AddRound("F", _clock);

        var view = StructureViewAssembler.Assemble(competition, [root, leaf], new[] { root, leaf }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var items = new List<NeedsAttentionItemDto>();
        StructurePresentedAttentionCollector.Collect(view, items);

        items.Should().ContainSingle(item =>
            item.Source == CompetitionFlowAnalyzer.NonRootUnfed
            && item.Severity == NeedsAttentionAssembler.SeverityWarning
            && item.TargetId == leaf.Id.Value.ToString());
    }

    [Fact]
    public void Collect_emits_SlotFeedMissing_as_blocking_when_not_awaiting_draw()
    {
        var competition = CreateCompetition.Execute("Feeds", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);

        var source = Stage.Create(
            competition.Id,
            new StageName("Poules"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        competition.AddStage(source.Id, _clock);
        source.AddGroup("A", _clock);
        source.AddMatchday(1, _clock);

        var target = Stage.Create(
            competition.Id,
            new StageName("KO"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(target.Id, _clock);
        target.AddRound("QF", _clock);
        target.AddSlot("SF1-A");
        target.AddSlot("SF1-B");

        var view = StructureViewAssembler.Assemble(competition, [source, target], new[] { source, target }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var items = new List<NeedsAttentionItemDto>();
        StructurePresentedAttentionCollector.Collect(view, items);

        items.Should().ContainSingle(item =>
            item.Source == CompetitionFlowAnalyzer.SlotFeedMissing
            && item.Severity == NeedsAttentionAssembler.SeverityWarning
            && item.TargetType == "Stage"
            && item.TargetId == target.Id.Value.ToString());
    }

    [Fact]
    public void Assemble_includes_structure_diagnostics_with_runtime_T5()
    {
        var competition = CreateCompetition.Execute("Feeds", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);

        var source = Stage.Create(
            competition.Id,
            new StageName("Poules"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        competition.AddStage(source.Id, _clock);
        source.AddGroup("A", _clock);
        source.AddMatchday(1, _clock);

        var target = Stage.Create(
            competition.Id,
            new StageName("KO"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(target.Id, _clock);
        target.AddRound("QF", _clock);
        target.AddSlot("SF1-A");
        target.AddSlot("SF1-B");

        var attention = NeedsAttentionAssembler.Assemble(
            competition,
            [source, target],
            new[] { source, target }.DrawsByStage(),
            new Dictionary<StageId, IReadOnlyList<Match>>(),
            new Dictionary<StageId, StageStandingPenalties>());

        attention.Items.Should().Contain(item =>
            item.Source == CompetitionFlowAnalyzer.SlotFeedMissing);
    }

    [Fact]
    public void Collect_emits_unmaterialized_when_groups_placement_blocks_production()
    {
        var competition = CreateCompetition.Execute("Groups drawer", _clock);
        for (var i = 0; i < 8; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var configured = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 4),
            _clock,
            [],
            TestStageDraws.Empty);
        var stage = configured.Stage;
        var entries = competition.Entries.OrderBy(entry => entry.Id.Value).ToArray();
        stage.AssignEntryToGroup(stage.Groups[0].Id, entries[0].Id);
        stage.AssignEntryToGroup(stage.Groups[0].Id, entries[1].Id);
        stage.AssignEntryToGroup(stage.Groups[1].Id, entries[2].Id);
        stage.AssignEntryToGroup(stage.Groups[1].Id, entries[3].Id);
        StageMaterializationTestSupport.EnsureReadyForMaterialize(competition, stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var view = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var items = new List<NeedsAttentionItemDto>();
        StructurePresentedAttentionCollector.Collect(view, items);

        items.Should().Contain(item =>
            item.Source == StructureStageLifecycleAssembler.DisabledUnmaterializedConfrontations
            && item.Severity == NeedsAttentionAssembler.SeverityBlocking);
    }

    [Fact]
    public void Collect_emits_no_exploitable_initial_confrontations_for_solo_championship()
    {
        var standard = RegulationPacks.Standard();
        var situation = TestCompetition.Create(
                "Solo CH",
                _clock,
                new Regulation(
                    new EntryRules(1, standard.EntryRules.MaximumTeams),
                    standard.MatchRules,
                    standard.StandingRules,
                    standard.DisciplinaryRules))
            .WithTeams("A")
            .WithStructure(StructureIntent.Championship())
            .PreparePrimaryStage();

        var view = StructureViewAssembler.Assemble(situation.Competition, situation.Stages, situation.Stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var items = new List<NeedsAttentionItemDto>();
        StructurePresentedAttentionCollector.Collect(view, items);

        items.Should().Contain(item =>
            item.Source == StructureStageLifecycleAssembler.DisabledNoExploitableInitialConfrontations
            && item.Severity == NeedsAttentionAssembler.SeverityBlocking);
    }

    [Fact]
    public void Collect_emits_blocking_start_transition_reasons_on_structure_hub()
    {
        var situation = TestCompetition.Create("Cup start blockers", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.Unverified());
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
        var items = new List<NeedsAttentionItemDto>();
        StructurePresentedAttentionCollector.Collect(view, items);

        items.Should().Contain(item =>
            item.Source == StructureStageLifecycleAssembler.DisabledIncompleteEntryRound
            && item.Severity == NeedsAttentionAssembler.SeverityBlocking);
    }

    [Fact]
    public void Collect_cup_incomplete_entry_round_does_not_duplicate_unmaterialized_attention()
    {
        var situation = TestCompetition.Create("Cup dual start blockers", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.Unverified());
        situation.PreparePrimaryStage();

        var view = StructureViewAssembler.Assemble(situation.Competition, situation.Stages, situation.Stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Single();
        hub.Lifecycle!.Transition.Code.Should().Be(OverviewAssembler.ActionStartStage);
        hub.Lifecycle.Transition.Enabled.Should().BeFalse();
        hub.Lifecycle.Transition.DisabledReasonCode.Should()
            .Be(StructureStageLifecycleAssembler.DisabledIncompleteEntryRound);

        var items = new List<NeedsAttentionItemDto>();
        StructurePresentedAttentionCollector.Collect(view, items);

        items.Should().Contain(item =>
            item.Source == StructureStageLifecycleAssembler.DisabledIncompleteEntryRound
            && item.Severity == NeedsAttentionAssembler.SeverityBlocking);
        items.Should().NotContain(item =>
            item.Source == StructureStageLifecycleAssembler.DisabledUnmaterializedConfrontations);
    }

    [Fact]
    public void Assemble_does_not_emit_unmaterialized_when_championship_fully_materialized()
    {
        var situation = TestCompetition.Create("Ch materialized", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Championship());
        var stage = situation.RequirePrimaryStage();
        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            situation.Competition,
            stage,
            new[] { stage }.DrawsByStage(),
            [stage],
            _clock);
        var materialized = MaterializeMatches.Execute(situation.Competition, stage, stage.DrawsOf(), [], _clock, situation.Stages);
        var matchesByStage = new Dictionary<StageId, IReadOnlyList<Match>> { [stage.Id] = materialized.CreatedMatches };

        var attention = NeedsAttentionAssembler.Assemble(
            situation.Competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            matchesByStage,
            new Dictionary<StageId, StageStandingPenalties>());

        attention.Items.Should().NotContain(item =>
            item.Source == StructureStageLifecycleAssembler.DisabledUnmaterializedConfrontations);
    }
}
