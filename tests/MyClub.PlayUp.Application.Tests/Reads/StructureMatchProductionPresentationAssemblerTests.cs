// -----------------------------------------------------------------------
// <copyright file="StructureMatchProductionPresentationAssemblerTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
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

public sealed class StructureMatchProductionPresentationAssemblerTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 16, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Championship_ready_before_materialize_uses_prospective_match_slots_and_info_primary()
    {
        var situation = TestCompetition.Create("Champ", _clock)
            .WithTeams("A", "B", "C")
            .WithStructure(StructureIntent.Championship());
        situation.PreparePrimaryStageForMaterialization();

        var view = StructureViewAssembler.Assemble(situation.Competition, situation.Stages, situation.Stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Should().ContainSingle().Subject;
        var presentation = hub.MatchProductionPresentation;

        presentation.Should().NotBeNull();
        presentation.ProductionVisible.Should().BeTrue();
        presentation.PrimaryGaugeMode.Should().Be(StructureMatchProductionPresentationAssembler.GaugeModeMaterialized);
        presentation.PrimaryGauge.Current.Should().Be(0);
        presentation.PrimaryGauge.Capacity.Should().Be(3);
        presentation.PrimaryGauge.MessageKind.Should()
            .Be(StructureMatchProductionPresentationAssembler.MessageKindInfo);
        presentation.Materialize.Visible.Should().BeTrue();
        presentation.Materialize.Enabled.Should().BeTrue();
        presentation.PrerequisiteGauge.Should().BeNull();
    }

    [Fact]
    public void Championship_incomplete_roster_primary_info_and_composition_prerequisite_attention()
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

        var view = StructureViewAssembler.Assemble(competition, [source, champ], new[] { source, champ }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Single(stage => stage.StageId == champ.Id.Value);
        var presentation = hub.MatchProductionPresentation;

        presentation.Should().NotBeNull();
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindInfo);
        presentation.PrerequisiteGauge.Should().NotBeNull();
        presentation.PrerequisiteGauge.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.PrerequisiteComposition);
        presentation.PrerequisiteGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindAttention);
        presentation.Materialize.Enabled.Should().BeFalse();
        presentation.Materialize.DisabledReason.Should().Be(
            StructureMaterializeDisabledReasons.PhaseRosterIncomplete);
    }

    [Fact]
    public void Swiss_ready_partial_round_one_primary_gauge_uses_total_pair_capacity()
    {
        var situation = TestCompetition.Create("Swiss partial gauge", _clock)
            .WithTeams("A", "B", "C", "D", "E", "F", "G", "H")
            .WithStructure(StructureIntent.Swiss(3, 8));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.NonVerifiee());
        situation.PreparePrimaryStage();

        MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);

        var hub = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0];
        var presentation = hub.MatchProductionPresentation!;

        presentation.PrimaryGauge.Current.Should().Be(1);
        presentation.PrimaryGauge.Capacity.Should().Be(4);
        presentation.PrimaryGauge.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.Partial);
    }

    [Fact]
    public void Swiss_ready_round_one_exposes_materialize_from_slots_presentation()
    {
        var situation = TestCompetition.Create("Swiss", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Swiss(3, 4));
        var stage = situation.PreparePrimaryStageForMaterialization();

        var view = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Should().ContainSingle().Subject;
        var presentation = hub.MatchProductionPresentation;

        presentation.Should().NotBeNull();
        presentation.ProductionVisible.Should().BeTrue();
        presentation.Materialize.CommandCode.Should().Be(OverviewAssembler.ActionMaterializeFromOccupiedSlots);
        presentation.Materialize.Visible.Should().BeTrue();
        hub.Materialize.Should().NotBeNull();
        hub.Materialize!.CommandCode.Should().Be(OverviewAssembler.ActionMaterializeFromOccupiedSlots);
    }

    [Fact]
    public void Groups_draw_to_launch_uses_info_for_placement_prerequisite()
    {
        var competition = CreateCompetition.Execute("Groups draw pending", _clock);
        for (var i = 0; i < 4; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var configured = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 2),
            _clock,
            [],
            TestStageDraws.Empty);
        var stage = configured.Stage;
        ReplaceStageDrawRules.Execute(
            stage,
            stage.DrawsOf(),
            new DrawRules(DrawMode.Random, potRules: new PotRules(2)),
            _clock);
        StageMaterializationTestSupport.EnsureReadyForMaterialize(competition, stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var presentation = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0]
            .MatchProductionPresentation;

        presentation.Should().NotBeNull();
        presentation.PrerequisiteGauge.Should().NotBeNull();
        presentation.PrerequisiteGauge.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.PrerequisiteGroupsPlacement);
        presentation.PrerequisiteGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindInfo);
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindInfo);
    }

    [Fact]
    public void Groups_not_ready_prospective_match_slots_and_groups_prerequisite()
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
        stage.AssignEntryToGroup(stage.Groups[0].Id, competition.Entries[0].Id);
        StageMaterializationTestSupport.EnsureReadyForMaterialize(competition, stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var presentation = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0]
            .MatchProductionPresentation;

        presentation.Should().NotBeNull();
        presentation.PrimaryGauge.Current.Should().Be(0);
        presentation.PrimaryGauge.Capacity.Should().Be(2);
        presentation.PrimaryGauge.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.MatchesBlockedByGroupsPools);
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindAttention);
        presentation.PrerequisiteGauge.Should().NotBeNull();
        presentation.PrerequisiteGauge.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.PrerequisiteGroupsPlacement);
        presentation.PrerequisiteGauge.Current.Should().Be(1);
        presentation.PrerequisiteGauge.Capacity.Should().Be(4);
        presentation.Materialize.Enabled.Should().BeFalse();
        presentation.Materialize.DisabledReason.Should().Be(
            StructureMaterializeDisabledReasons.GroupsNotReady);
    }

    [Fact]
    public void Groups_ready_partial_materialization_uses_attached_match_count()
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
        var (home, away) = MaterializeMatches
            .BuildRoundRobinRounds([.. stage.Groups[0].EntryIds], stage.MatchGenerationFormat)[0][0];
        var fixture = stage.AddFixture(stage.Matchdays[0].Id, _clock);
        var match = Match.Create(competition.Id, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        StageMaterializationTestSupport.EnsureReadyForMaterialize(competition, stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var hub = StructureViewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
            {
                [stage.Id] = [Summary(match)]
            }).Stages[0];
        var presentation = hub.MatchProductionPresentation;

        presentation.Should().NotBeNull();
        presentation.PrimaryGauge.Current.Should().Be(1);
        presentation.PrimaryGauge.Capacity.Should().Be(2);
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindAttention);
        presentation.Materialize.Enabled.Should().BeTrue();
        presentation.PrerequisiteGauge.Should().BeNull();
    }

    [Fact]
    public void Cup_two_leg_regulation_doubles_match_slot_capacity()
    {
        var situation = TestCompetition.Create("Cup-2L", _clock)
            .WithTeams("Alpha", "Bravo")
            .WithStructure(StructureIntent.Cup(2));
        var stage = situation.RequirePrimaryStage();
        stage.ReplaceRegulation(
            stage.Regulation.WithTieFormat(new TieFormat(TieFormat.TwoLegs, true)),
            _clock);
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry(stage.Slots[0].SlotKey, entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry(stage.Slots[1].SlotKey, entries[1], _clock, ResolutionProvenance.NonVerifiee());
        stage.Prepare(_clock);

        var presentation = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0]
            .MatchProductionPresentation;

        presentation.Should().NotBeNull();
        presentation.PrimaryGauge.Capacity.Should().Be(2);
        presentation.PrimaryGauge.Current.Should().Be(0);
        presentation.Materialize.Enabled.Should().BeTrue();
    }

    [Fact]
    public void Cup_entry_round_two_legs_overrides_phase_default_one_leg_for_gauge_capacity()
    {
        var situation = TestCompetition.Create("Cup-entry-2L", _clock)
            .WithTeams("Alpha", "Bravo")
            .WithStructure(StructureIntent.Cup(2));
        var stage = situation.RequirePrimaryStage();
        stage.ReplaceRegulation(
            stage.Regulation.WithTieFormat(new TieFormat(TieFormat.SingleLeg, false)),
            _clock);
        stage.ReplaceRoundTieFormat(
            stage.Rounds[0].Id,
            new TieFormat(TieFormat.TwoLegs, true),
            _clock);

        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry(stage.Slots[0].SlotKey, entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry(stage.Slots[1].SlotKey, entries[1], _clock, ResolutionProvenance.NonVerifiee());
        stage.Prepare(_clock);

        var presentation = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0]
            .MatchProductionPresentation;

        presentation.Should().NotBeNull();
        presentation.PrimaryGauge.Capacity.Should().Be(2);
    }

    [Fact]
    public void Cup_mono_round_exhausted_primary_success_without_follow_up()
    {
        var situation = TestCompetition.Create("Cup", _clock)
            .WithTeams("Alpha", "Bravo")
            .WithStructure(StructureIntent.Cup(2));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry(stage.Slots[0].SlotKey, entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry(stage.Slots[1].SlotKey, entries[1], _clock, ResolutionProvenance.NonVerifiee());
        stage.Prepare(_clock);
        MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            [],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);

        var hub = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0];
        var presentation = hub.MatchProductionPresentation;

        presentation.Should().NotBeNull();
        presentation.PrimaryGauge.Current.Should().Be(hub.MatchCount);
        presentation.PrimaryGauge.Capacity.Should().Be(hub.MatchCount);
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindSuccess);
        presentation.FollowUp.Should().BeNull();
        presentation.Materialize.Enabled.Should().BeFalse();
        presentation.PrerequisiteGauge.Should().BeNull();
    }

    [Fact]
    public void Cup_no_determined_shows_entry_round_prerequisite_from_confrontation_rows()
    {
        var situation = TestCompetition.Create("Cup partial pair", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        stage.ApplyResolvedEntry("S1", situation.Competition.Entries[0].Id, _clock, ResolutionProvenance.NonVerifiee());
        situation.PreparePrimaryStage();

        var hub = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0];
        var presentation = hub.MatchProductionPresentation;

        presentation.Should().NotBeNull();
        hub.Materialize!.CommandEnabled.Should().BeTrue();
        hub.Materialize.DisabledReason.Should().BeNull();
        presentation.PrerequisiteGauge.Should().NotBeNull();
        presentation.PrerequisiteGauge!.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.PrerequisiteCupEntryRound);
        presentation.PrerequisiteGauge.Current.Should().Be(0);
        presentation.PrerequisiteGauge.Capacity.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Cup_entry_round_prerequisite_follows_materialize_command_enabled_gate()
    {
        var situation = TestCompetition.Create("Cup partial", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.NonVerifiee());
        stage.Prepare(_clock);

        var hub = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0];
        var materialize = hub.Materialize!;
        var presentation = hub.MatchProductionPresentation;

        presentation.Should().NotBeNull();
        materialize.UndeterminedCanonicalEntryPairCount.Should().BeGreaterThan(0);

        presentation.PrerequisiteGauge.Should().NotBeNull();
        presentation.PrerequisiteGauge!.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.PrerequisiteCupEntryRound);
        presentation.PrerequisiteGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindDanger);
        if (!materialize.CommandEnabled)
        {
            presentation.PrerequisiteGauge.BlocksPhaseStart.Should().BeTrue();
        }
    }

    [Fact]
    public void Cup_partial_materialized_with_unknown_pairs_keeps_danger_partial_while_start_is_blocked()
    {
        var situation = TestCompetition.Create("Cup partial R0 gauge", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.PrimaryStage!;
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.NonVerifiee());
        situation.PreparePrimaryStage();

        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        var summaries = new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
        {
            [stage.Id] = StageStartReadinessGuard.ToSummaryRows(materialized.CreatedMatches)
        };

        var hub = StructureViewAssembler.Assemble(
            situation.Competition,
            situation.Stages,
            situation.Stages.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: summaries).Stages.Single();
        var presentation = hub.MatchProductionPresentation;

        presentation.Should().NotBeNull();
        hub.Materialize!.CommandEnabled.Should().BeTrue();
        hub.Lifecycle!.Transition.Enabled.Should().BeFalse();
        presentation.PrimaryGauge.Capacity.Should().BeGreaterThan(presentation.PrimaryGauge.Current);
        presentation.PrimaryGauge.MessageCode.Should().Be(StructureMatchProductionMessageCodes.Partial);
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindDanger);
    }

    [Fact]
    public void Cup_one_determined_pair_uses_full_round_match_capacity_entry_prerequisite_and_danger_partial()
    {
        var situation = TestCompetition.Create("Cup16 partial", _clock)
            .WithTeams(16)
            .WithStructure(StructureIntent.Cup(16));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.NonVerifiee());
        stage.Prepare(_clock);

        var hub = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0];
        var materialize = hub.Materialize!;
        var presentation = hub.MatchProductionPresentation;

        presentation.Should().NotBeNull();
        materialize.DeterminedCount.Should().BeGreaterThan(0);
        materialize.CommandEnabled.Should().BeTrue();
        presentation.PrimaryGauge.Current.Should().Be(0);
        presentation.PrimaryGauge.Capacity.Should().Be(8);
        presentation.PrimaryGauge.MessageCode.Should().Be(StructureMatchProductionMessageCodes.Partial);
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindDanger);
        presentation.PrerequisiteGauge.Should().NotBeNull();
        presentation.PrerequisiteGauge!.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.PrerequisiteCupEntryRound);
        presentation.PrerequisiteGauge.Current.Should().Be(1);
        presentation.PrerequisiteGauge.Capacity.Should().Be(8);
        presentation.Materialize.Visible.Should().BeTrue();
    }

    [Fact]
    public void Cup_ready_all_entry_pairs_shows_materialize_cta_when_no_matches_attached()
    {
        var situation = TestCompetition.Create("Cup4 ready", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        for (var i = 0; i < 4; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i], _clock, ResolutionProvenance.NonVerifiee());
        }

        stage.Prepare(_clock);

        var hub = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0];
        var presentation = hub.MatchProductionPresentation;

        presentation.Should().NotBeNull();
        hub.Materialize!.CommandEnabled.Should().BeTrue();
        presentation.PrimaryGauge.Current.Should().Be(0);
        presentation.PrimaryGauge.Capacity.Should().Be(2);
        presentation.PrimaryGauge.MessageCode.Should().Be(StructureMatchProductionMessageCodes.Partial);
        presentation.PrerequisiteGauge.Should().BeNull();
        presentation.Materialize.Visible.Should().BeTrue();
    }

    [Fact]
    public void Cup_direct_assignments_count_as_resolved_form_teams_without_prog_resolution()
    {
        var situation = TestCompetition.Create("Cup4 direct", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.NonVerifiee());

        var resolved = CupEntryRoundResolvedTeamGauge.CountResolvedEntryRoundTeams(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        resolved.Should().Be(2);
    }

    [Fact]
    public void Cup_ready_keeps_materialize_visible_when_fixtures_exist_without_attached_matches()
    {
        var situation = TestCompetition.Create("Cup4 fixtures", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        for (var i = 0; i < 4; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i], _clock, ResolutionProvenance.NonVerifiee());
        }

        foreach (var pair in stage.BracketPairs)
        {
            _ = stage.AddFixture(
                stage.Rounds[0].Id,
                _clock,
                pair.SlotAKey,
                pair.SlotBKey,
                pair.PairKey);
        }

        stage.Prepare(_clock);

        var hub = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0];
        var presentation = hub.MatchProductionPresentation;

        presentation.Should().NotBeNull();
        hub.Materialize!.MaterializedCount.Should().Be(0);
        hub.Materialize.EligibleCount.Should().Be(2);
        hub.Materialize.CommandEnabled.Should().BeTrue();
        presentation.PrimaryGauge.Current.Should().Be(0);
        presentation.PrimaryGauge.Capacity.Should().Be(2);
        presentation.Materialize.Visible.Should().BeTrue();
        presentation.Materialize.Enabled.Should().BeTrue();
    }

    [Fact]
    public void Groups_match_production_awaiting_inbound_feed_uses_info_no_determined_and_inbound_prerequisite()
    {
        var situation = TestCompetition.Create("Groups inbound", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Groups(2, 2));
        var stage = situation.RequirePrimaryStage();
        situation.PreparePrimaryStage();
        var inbound = new StructureInboundCompositionDto(4, 0, []);
        var materialize = new StructureMaterializeDto(
            OverviewAssembler.ActionMaterializeMatches,
            StructureMaterializeAssembler.LabelVariantIdle,
            0,
            0,
            0,
            false,
            [],
            StructureMaterializeDisabledReasons.NoDeterminedConfrontations,
            GroupsPlacementFilledCount: 0,
            GroupsPlacementCapacityCount: 4,
            ProspectiveConfrontationCount: 2);

        var presentation = StructureMatchProductionPresentationAssembler.Assemble(
            new StructureMatchProductionPresentationAssembler.Input(
                situation.Competition,
                stage,
                stage.DrawsOf(),
                [stage],
                StructureFormatKind.Groups,
                materialize,
                null,
                0,
                1,
                null,
                4,
                0,
                null,
                new StructureStageLifecycleDto(
                    new StructureStageLifecycleTransitionDto(
                        OverviewAssembler.ActionStartStage,
                        false,
                        StructureStageLifecycleAssembler.DisabledNoDeterminedConfrontations),
                    null),
                false,
                null,
                inbound,
                new Dictionary<StageId, StageStandingPenalties>()))!;

        presentation.PrimaryGauge.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.NoDeterminedConfrontations);
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindInfo);
        presentation.PrerequisiteGauge.Should().NotBeNull();
        presentation.PrerequisiteGauge!.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.PrerequisiteInboundFeed);
        presentation.PrerequisiteGauge.Current.Should().Be(0);
        presentation.PrerequisiteGauge.Capacity.Should().Be(4);
        presentation.PrerequisiteGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindInfo);
    }

    [Fact]
    public void Cup_explicit_bracket_topology_prerequisite_gauge_uses_entry_round_pair_placement_progress()
    {
        var competition = CreateCompetition.Execute("SF explicit", _clock);
        for (var i = 0; i < 4; i++)
        {
            competition.AddEntry(TeamId.New(), $"T{i}", _clock);
        }

        var stage = Stage.Create(
            competition.Id,
            new StageName("Demi"),
            SampleRegulations.Standard(),
            _clock);
        stage.AddRound("Tour", new TieFormat(TieFormat.SingleLeg, false), _clock);
        stage.AddSlot("SF-A");
        stage.AddSlot("SF-B");
        stage.AddSlot("SF-C");
        stage.AddSlot("SF-D");
        stage.ReplaceBracketPairs(
        [
            new BracketPair("P1", "SF-A", "SF-B"),
            new BracketPair("P2", "SF-C", "SF-D")
        ]);
        competition.AddStage(stage.Id, _clock);
        _ = stage.AddFixture(stage.Rounds[0].Id, _clock, "SF-A", "SF-B", "P1");
        _ = stage.AddFixture(stage.Rounds[0].Id, _clock, "SF-C", "SF-D", "P2");
        var entries = competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry("SF-A", entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("SF-B", entries[1], _clock, ResolutionProvenance.NonVerifiee());
        stage.Prepare(_clock);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0];
        var presentation = hub.MatchProductionPresentation;

        presentation.Should().NotBeNull();
        hub.Materialize!.CanonicalEntryPairCount.Should().Be(2,
            "shared CupEntryRoundStartRules treats bracket round-1 pairs as entry round");
        presentation.PrerequisiteGauge.Should().NotBeNull();
        presentation.PrerequisiteGauge!.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.PrerequisiteCupEntryRound);
        presentation.PrerequisiteGauge.Current.Should().Be(1);
        presentation.PrerequisiteGauge.Capacity.Should().Be(2);
    }

    [Fact]
    public void Cup_incomplete_entry_round_prerequisite_takes_priority_over_inbound_feed_deferral()
    {
        var situation = TestCompetition.Create("Cup inbound defer", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.NonVerifiee());
        situation.PreparePrimaryStage();
        var inbound = new StructureInboundCompositionDto(2, 0, []);
        var materialize = new StructureMaterializeDto(
            OverviewAssembler.ActionMaterializeFromOccupiedSlots,
            StructureMaterializeAssembler.LabelVariantIdle,
            0,
            0,
            0,
            false,
            [],
            StructureMaterializeDisabledReasons.NoDeterminedConfrontations,
            2,
            1);

        var presentation = StructureMatchProductionPresentationAssembler.Assemble(
            new StructureMatchProductionPresentationAssembler.Input(
                situation.Competition,
                stage,
                stage.DrawsOf(),
                [stage],
                StructureFormatKind.Cup,
                materialize,
                null,
                0,
                1,
                null,
                3,
                0,
                null,
                new StructureStageLifecycleDto(
                    new StructureStageLifecycleTransitionDto(
                        OverviewAssembler.ActionStartStage,
                        false,
                        StructureStageLifecycleAssembler.DisabledIncompleteEntryRound),
                    null),
                false,
                null,
                inbound,
                new Dictionary<StageId, StageStandingPenalties>()))!;

        presentation.PrerequisiteGauge.Should().NotBeNull();
        presentation.PrerequisiteGauge!.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.PrerequisiteCupEntryRound);
        presentation.PrerequisiteGauge.Current.Should().Be(1);
        presentation.PrerequisiteGauge.Capacity.Should().Be(2);
    }

    [Fact]
    public void Championship_partial_materialization_reflects_attached_matches_not_confrontation_count_only()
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

        var hub = StructureViewAssembler.Assemble(
            situation.Competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
            {
                [stage.Id] = [Summary(match)]
            }).Stages[0];
        var presentation = hub.MatchProductionPresentation;

        presentation.Should().NotBeNull();
        presentation.PrimaryGauge.Current.Should().Be(1);
        presentation.PrimaryGauge.Capacity.Should().Be(3);
        presentation.Materialize.LabelVariant.Should().Be(OverviewAssembler.LabelVariantComplete);
    }

    [Fact]
    public void Groups_running_frozen_partial_keeps_production_projection_with_match_counts()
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

        var hub = StructureViewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
            {
                [stage.Id] = [Summary(match)]
            }).Stages[0];
        var presentation = hub.MatchProductionPresentation;

        presentation.Should().NotBeNull();
        presentation.ProductionVisible.Should().BeTrue();
        presentation.ShowPrimaryGauge.Should().BeFalse();
        presentation.FrozenPartial.Should().NotBeNull();
        presentation.FrozenPartial.Current.Should().Be(1);
        presentation.FrozenPartial.Capacity.Should().Be(2);
        presentation.FrozenPartial.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.FrozenPartial);
        presentation.PrimaryGaugeMode.Should().Be(
            StructureMatchProductionPresentationAssembler.GaugeModeMaterialized);
        presentation.PrimaryGauge.Current.Should().Be(1);
        presentation.PrimaryGauge.Capacity.Should().Be(2);
        presentation.Materialize.Visible.Should().BeFalse();
        presentation.Materialize.Enabled.Should().BeFalse();
        presentation.Materialize.DisabledReason.Should().Be(
            StructureMaterializeDisabledReasons.StructureNotMutable);
        presentation.Dematerialize.Visible.Should().BeFalse();
        presentation.Dematerialize.Enabled.Should().BeFalse();
    }

    [Fact]
    public void Groups_suspended_frozen_partial_uses_compact_signal_without_production_ctas()
    {
        var competition = CreateCompetition.Execute("Suspended", _clock);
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
        stage.Suspend(_clock);

        var presentation = StructureViewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
            {
                [stage.Id] = [Summary(match)]
            }).Stages[0].MatchProductionPresentation;

        presentation.Should().NotBeNull();
        presentation.ShowPrimaryGauge.Should().BeFalse();
        presentation.FrozenPartial.Should().NotBeNull();
        presentation.FrozenPartial.Current.Should().Be(1);
        presentation.Materialize.Visible.Should().BeFalse();
        presentation.Dematerialize.Visible.Should().BeFalse();
    }

    [Fact]
    public void Championship_terminal_exhausted_has_no_follow_up()
    {
        var situation = TestCompetition.Create("Champ", _clock)
            .WithTeams("A", "B", "C")
            .WithStructure(StructureIntent.Championship());
        var stage = situation.RequirePrimaryStage();
        situation.PreparePrimaryStageForMaterialization();
        MaterializeMatches.Execute(situation.Competition, stage, stage.DrawsOf(), [], _clock, situation.Stages);

        var presentation = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0]
            .MatchProductionPresentation;

        presentation.Should().NotBeNull();
        presentation.FollowUp.Should().BeNull();
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindSuccess);
    }

    [Fact]
    public void Partial_with_draw_applied_and_unmaterialized_start_gate_uses_danger()
    {
        var presentation = AssemblePartialPresentation(
            StructureDrawExecutionBadge.Applied,
            CreateStartBlockedLifecycle(StructureStageLifecycleAssembler.DisabledUnmaterializedConfrontations),
            0,
            8);

        presentation.PrimaryGauge.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.Partial);
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindDanger);
    }

    [Fact]
    public void Partial_with_draw_to_launch_uses_info_while_matches_remain()
    {
        var presentation = AssemblePartialPresentation(
            StructureDrawExecutionBadge.ToLaunch,
            null,
            0,
            8);

        presentation.PrimaryGauge.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.Partial);
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindInfo);
    }

    [Fact]
    public void No_determined_with_draw_to_launch_uses_info_severity()
    {
        var presentation = AssembleNoDeterminedPresentation(
            StructureDrawExecutionBadge.ToLaunch,
            true);

        presentation.PrimaryGauge.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.NoDeterminedConfrontations);
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindInfo);
    }

    [Fact]
    public void No_determined_with_draw_applied_uses_attention_severity()
    {
        var presentation = AssembleNoDeterminedPresentation(
            StructureDrawExecutionBadge.Applied,
            true);

        presentation.PrimaryGauge.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.NoDeterminedConfrontations);
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindAttention);
    }

    [Fact]
    public void Draw_obsolete_for_consumption_keeps_danger_severity()
    {
        var presentation = AssembleBlockedPresentation(
            StructureMaterializeDisabledReasons.DrawObsoleteForConsumption);

        presentation.PrimaryGauge.MessageCode.Should().Be(
            StructureMaterializeDisabledReasons.DrawObsoleteForConsumption);
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindDanger);
    }

    [Fact]
    public void Structure_get_json_includes_match_production_presentation_property()
    {
        var situation = TestCompetition.Create("Champ", _clock)
            .WithTeams("A", "B", "C")
            .WithStructure(StructureIntent.Championship());
        var stage = situation.PreparePrimaryStageForMaterialization();

        var hub = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0];
        var json = JsonSerializer.Serialize(
            hub,
            Options);

        json.Should().Contain("matchProductionPresentation");
        json.Should().Contain("productionVisible");
        json.Should().Contain("showPrimaryGauge");
        json.Should().Contain("frozenPartial");
    }

    [Fact]
    public void Shaped_cup_primary_gauge_targets_creatable_round_after_round_one_materialized()
    {
        var competition = CreateCompetition.Execute("Cup tree 4-3 PF", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(4, 3, true),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        for (var i = 0; i < 8; i++)
        {
            _ = competition.AddEntry(TeamId.New(), $"T{i + 1}", _clock);
        }

        stage.ReplaceAffectationAuthoring([.. competition.Entries.Select(entry => entry.Id)], _clock);
        for (var slot = 1; slot <= 8; slot++)
        {
            stage.ApplyResolvedEntry($"S{slot}", competition.Entries[slot - 1].Id, _clock, ResolutionProvenance.NonVerifiee());
        }

        stage.Prepare(_clock);
        _ = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            [],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0];
        var presentation = hub.MatchProductionPresentation!;

        presentation.PrimaryGauge.Capacity.Should().Be(8, "full tree includes every round and third place");
        presentation.PrimaryGauge.Current.Should().Be(4, "round 1 is fully materialized");
        hub.Materialize!.CreatableRoundRemainingMatchSlots.Should().Be(2);
        hub.Materialize.CreatableRoundCupTreeRoundNumber.Should().Be(2);
        presentation.PrimaryGauge.MessageCode.Should().Be(StructureMatchProductionMessageCodes.Partial);
        presentation.PrimaryGauge.MessageKind.Should().NotBe(
            StructureMatchProductionPresentationAssembler.MessageKindSuccess);
        presentation.FollowUp.Should().BeNull();
    }

    [Fact]
    public void Shaped_cup_mixed_legs_primary_gauge_capacity_matches_entry_round_legs()
    {
        var competition = CreateCompetition.Execute("Cup mixed legs", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(4, 3, true),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        for (var i = 0; i < 8; i++)
        {
            _ = competition.AddEntry(TeamId.New(), $"T{i + 1}", _clock);
        }

        stage.ReplaceAffectationAuthoring([.. competition.Entries.Select(entry => entry.Id)], _clock);
        stage.ReplaceRegulation(
            stage.Regulation.WithTieFormat(new TieFormat(TieFormat.TwoLegs, true)),
            _clock);
        var finale = stage.Rounds.Single(round => round.CupTreeRoundNumber == 3);
        ReplaceRoundTieFormat.Execute(
            stage,
            competition,
            finale.Id,
            SampleRegulations.KnockoutTieDecidable(),
            [],
            _clock);
        var thirdPlace = stage.Rounds.Single(round => round.CupTreeRoundNumber == CupShape.ThirdPlaceRoundNumber);
        ReplaceRoundTieFormat.Execute(
            stage,
            competition,
            thirdPlace.Id,
            SampleRegulations.KnockoutTieDecidable(),
            [],
            _clock);

        for (var slot = 1; slot <= 8; slot++)
        {
            stage.ApplyResolvedEntry($"S{slot}", competition.Entries[slot - 1].Id, _clock, ResolutionProvenance.NonVerifiee());
        }

        stage.Prepare(_clock);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0];
        hub.MatchProductionPresentation!.PrimaryGauge.Capacity.Should().Be(14, "full tree with mixed legs per round");
    }

    [Fact]
    public void Shaped_cup_12_6_3_primary_gauge_six_slots_after_round_one_materialized()
    {
        var competition = CreateCompetition.Execute("Cup 12-6-3", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(12, 3, false),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        for (var i = 0; i < 24; i++)
        {
            _ = competition.AddEntry(TeamId.New(), $"T{i + 1}", _clock);
        }

        stage.ReplaceAffectationAuthoring([.. competition.Entries.Select(entry => entry.Id)], _clock);
        for (var slot = 1; slot <= 24; slot++)
        {
            stage.ApplyResolvedEntry($"S{slot}", competition.Entries[slot - 1].Id, _clock, ResolutionProvenance.NonVerifiee());
        }

        stage.Prepare(_clock);
        _ = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            [],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);

        var presentation = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0]
            .MatchProductionPresentation!;

        presentation.PrimaryGauge.Capacity.Should().Be(21, "12 + 6 + 3 match slots on the full tree");
        presentation.PrimaryGauge.Current.Should().Be(12, "round 1 materialized");
        presentation.PrimaryGauge.MessageCode.Should().Be(StructureMatchProductionMessageCodes.Partial);
    }

    [Fact]
    public void Legacy_cup_without_shape_keeps_canonical_entry_capacity()
    {
        var situation = TestCompetition.Create("Cup legacy", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        for (var i = 0; i < 4; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i], _clock, ResolutionProvenance.NonVerifiee());
        }

        stage.Prepare(_clock);

        var presentation = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0]
            .MatchProductionPresentation!;

        presentation.PrimaryGauge.Capacity.Should().Be(2);
    }

    [Fact]
    public void Shaped_multi_round_primary_gauge_counts_materialized_slots_across_full_tree_with_third_place()
    {
        var competition = CreateCompetition.Execute("Cup tree PF gauge", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(4, 3, true),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        for (var i = 0; i < 8; i++)
        {
            _ = competition.AddEntry(TeamId.New(), $"T{i + 1}", _clock);
        }

        stage.ReplaceAffectationAuthoring([.. competition.Entries.Select(entry => entry.Id)], _clock);
        for (var slot = 1; slot <= 8; slot++)
        {
            stage.ApplyResolvedEntry($"S{slot}", competition.Entries[slot - 1].Id, _clock, ResolutionProvenance.NonVerifiee());
        }

        stage.Prepare(_clock);
        _ = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            [],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        _ = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            [],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0];
        var presentation = hub.MatchProductionPresentation!;
        presentation.PrimaryGauge.Capacity.Should().Be(8);
        presentation.PrimaryGauge.Current.Should().Be(6);
        hub.Materialize!.CreatableRoundRemainingMatchSlots.Should().Be(2);
        (presentation.PrimaryGauge.Capacity - presentation.PrimaryGauge.Current).Should().Be(2);
    }

    [Fact]
    public void Shaped_multi_round_two_legs_entry_round_only_with_start_enabled_uses_attention_partial()
    {
        var competition = CreateCompetition.Execute("Cup 8 partial tree", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(4, 3, true),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        for (var i = 0; i < 8; i++)
        {
            _ = competition.AddEntry(TeamId.New(), $"T{i + 1}", _clock);
        }

        stage.ReplaceAffectationAuthoring([.. competition.Entries.Select(entry => entry.Id)], _clock);
        stage.ReplaceRegulation(
            stage.Regulation.WithTieFormat(new TieFormat(TieFormat.TwoLegs, true)),
            _clock);
        for (var slot = 1; slot <= 8; slot++)
        {
            stage.ApplyResolvedEntry($"S{slot}", competition.Entries[slot - 1].Id, _clock, ResolutionProvenance.NonVerifiee());
        }

        stage.Prepare(_clock);
        competition.Prepare(_clock);
        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            [],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        var summaries = new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
        {
            [stage.Id] = StageStartReadinessGuard.ToSummaryRows(materialized.CreatedMatches)
        };

        var hub = StructureViewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: summaries).Stages[0];
        var presentation = hub.MatchProductionPresentation!;

        hub.CupTreeRounds!.Single(row => row.CupTreeRoundNumber == 1).MaterializedMatchSlotCount
            .Should()
            .Be(8);
        hub.Lifecycle!.Transition.Enabled.Should().BeTrue();
        presentation.PrimaryGauge.Current.Should().Be(8);
        presentation.PrimaryGauge.Capacity.Should().Be(16);
        presentation.PrimaryGauge.MessageCode.Should().Be(StructureMatchProductionMessageCodes.Partial);
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindAttention);
    }

    [Fact]
    public void Cup_with_draw_applied_and_start_enabled_uses_attention_partial()
    {
        var competition = CreateCompetition.Execute("Cup draw applied tree", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(4, 3, true),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        for (var i = 0; i < 8; i++)
        {
            _ = competition.AddEntry(TeamId.New(), $"T{i + 1}", _clock);
        }

        stage.ReplaceAffectationAuthoring([.. competition.Entries.Select(entry => entry.Id)], _clock);
        for (var slot = 1; slot <= 8; slot++)
        {
            stage.ApplyResolvedEntry($"S{slot}", competition.Entries[slot - 1].Id, _clock, ResolutionProvenance.NonVerifiee());
        }

        stage.Prepare(_clock);
        competition.Prepare(_clock);
        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            [],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        var summaries = new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
        {
            [stage.Id] = StageStartReadinessGuard.ToSummaryRows(materialized.CreatedMatches)
        };

        var hub = StructureViewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: summaries).Stages[0];

        var presentation = StructureMatchProductionPresentationAssembler.Assemble(
            new StructureMatchProductionPresentationAssembler.Input(
                competition,
                stage,
                stage.DrawsOf(),
                [stage],
                StructureFormatKind.Cup,
                hub.Materialize,
                null,
                materialized.CreatedMatches.Count,
                1,
                null,
                null,
                0,
                null,
                hub.Lifecycle,
                true,
                StructureDrawExecutionBadge.Applied,
                null,
                new Dictionary<StageId, StageStandingPenalties>(),
                summaries))!;

        hub.Lifecycle!.Transition.Enabled.Should().BeTrue();
        presentation.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindAttention);
    }

    [Fact]
    public void Cup_with_draw_applied_and_start_blocked_uses_danger_partial()
    {
        var situation = TestCompetition.Create("Cup draw blocked", _clock)
            .WithTeams(16)
            .WithStructure(StructureIntent.Cup(16));
        var stage = situation.RequirePrimaryStage();
        ReplaceStageDrawRules.Execute(stage, stage.DrawsOf(), new DrawRules(DrawMode.Random), _clock);
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        var slotKeys = stage.Slots.OrderBy(slot => slot.SlotKey, StringComparer.Ordinal).Select(slot => slot.SlotKey)
            .ToArray();
        var drawId = situation.CreateResolvedSlotDraw(stage, entries, slotKeys);
        TestStageDraws.Use(stage, situation.DrawsByStage[stage.Id]);
        PublishDraw.Execute(stage, stage.DrawsOf(), drawId, _clock);
        ApplyDraw.Execute(stage, stage.DrawsOf(), drawId, _clock);
        situation.PreparePrimaryStage();
        var firstPair = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage)[0];
        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            [firstPair.PairKey],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        var summaries = new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
        {
            [stage.Id] = StageStartReadinessGuard.ToSummaryRows(materialized.CreatedMatches)
        };

        var hub = StructureViewAssembler.Assemble(
            situation.Competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: summaries).Stages[0];
        hub.Lifecycle!.Transition.Enabled.Should().BeFalse();
        hub.MatchProductionPresentation!.PrimaryGauge.MessageKind.Should().Be(
            StructureMatchProductionPresentationAssembler.MessageKindDanger);
    }

    [Fact]
    public void Shaped_multi_round_partial_entry_primary_gauge_decouples_tree_total_from_creatable_remaining()
    {
        var competition = CreateCompetition.Execute("Cup partial entry gauge", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(4, 3, true),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        for (var i = 0; i < 8; i++)
        {
            _ = competition.AddEntry(TeamId.New(), $"T{i + 1}", _clock);
        }

        stage.ReplaceAffectationAuthoring([.. competition.Entries.Select(entry => entry.Id)], _clock);
        stage.Prepare(_clock);
        var firstPair = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage)[0];
        MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            [firstPair.PairKey],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0];
        var presentation = hub.MatchProductionPresentation!;
        presentation.PrimaryGauge.Capacity.Should().Be(8);
        presentation.PrimaryGauge.Current.Should().Be(1);
        hub.Materialize!.CreatableRoundRemainingMatchSlots.Should().Be(3);
        (presentation.PrimaryGauge.Capacity - presentation.PrimaryGauge.Current)
            .Should()
            .NotBe(
                hub.Materialize.CreatableRoundRemainingMatchSlots,
                "full-tree gauge progress must stay decoupled from creatable-round remaining slots");
        CupShapedMultiTreeGaugeAssertions.AssertFullTreePrimaryAndCreatableRemaining(
            competition,
            stage,
            hub);
    }

    [Fact]
    public void Shaped_single_round_cup_primary_gauge_stays_on_entry_round_scope()
    {
        var competition = CreateCompetition.Execute("Mono tree gauge", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(4, 1, false),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        for (var i = 0; i < 8; i++)
        {
            _ = competition.AddEntry(TeamId.New(), $"T{i + 1}", _clock);
        }

        stage.ReplaceAffectationAuthoring([.. competition.Entries.Select(entry => entry.Id)], _clock);
        for (var slot = 1; slot <= 8; slot++)
        {
            stage.ApplyResolvedEntry($"S{slot}", competition.Entries[slot - 1].Id, _clock, ResolutionProvenance.NonVerifiee());
        }

        stage.Prepare(_clock);
        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0];
        var gaugeScope = CupCreatableRoundRead.TryResolveGaugeScope(stage)!.Value;
        hub.MatchProductionPresentation!.PrimaryGauge.Capacity.Should()
            .Be(CupCreatableRoundRead.CountCapacityMatchSlots(stage, gaugeScope));
        hub.MatchProductionPresentation.PrimaryGauge.Current.Should()
            .Be(CupCreatableRoundRead.CountMaterializedMatchSlots(stage, gaugeScope));
    }

    [Fact]
    public void Cup_tree_running_with_eligible_downstream_round_shows_actionable_materialize()
    {
        var competition = CreateCompetition.Execute("CupTree-Run-Matchs", _clock);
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

        var presentation = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0]
            .MatchProductionPresentation!;

        presentation.Materialize.Visible.Should().BeTrue();
        presentation.Materialize.Enabled.Should().BeTrue();
        presentation.FrozenPartial.Should().BeNull();
        presentation.Materialize.DisabledReason.Should().BeNull();
    }

    [Fact]
    public void Suspended_with_matches_keeps_dematerialize_visible_but_disabled()
    {
        var situation = TestCompetition.Create("Cup", _clock)
            .WithTeams("Alpha", "Bravo")
            .WithStructure(StructureIntent.Cup(2));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry(stage.Slots[0].SlotKey, entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry(stage.Slots[1].SlotKey, entries[1], _clock, ResolutionProvenance.NonVerifiee());
        stage.Prepare(_clock);
        var cupMaterialized = MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            [],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        StartStage.ExecuteForLoadedMatches(stage, _clock, cupMaterialized.CreatedMatches);
        stage.Suspend(_clock);

        var hub = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages[0];
        var presentation = hub.MatchProductionPresentation;

        presentation.Should().NotBeNull();
        presentation.ProductionVisible.Should().BeTrue();
        presentation.ShowPrimaryGauge.Should().BeFalse();
        presentation.FrozenPartial.Should().BeNull();
        presentation.Dematerialize.Visible.Should().BeFalse();
        presentation.Dematerialize.Enabled.Should().BeFalse();
    }

    [Fact]
    public void Swiss_running_round_one_keeps_disabled_dematerialize_visible()
    {
        var situation = TestCompetition.Create("Swiss", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Swiss(3, 4));
        var stage = situation.PreparePrimaryStageForMaterialization();
        SwissCaseRoundOne.PlaceComposition(stage, [stage], _clock);
        var matches = SwissCaseRoundOne.Materialize(situation.Competition, stage, stage.DrawsOf(), _clock, [stage]);
        StartStage.ExecuteForLoadedMatches(stage, _clock, matches);

        var presentation = StructureViewAssembler.Assemble(
            situation.Competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
            {
                [stage.Id] = [.. matches.Select(Summary)]
            }).Stages[0].MatchProductionPresentation;

        presentation.Should().NotBeNull();
        presentation.Dematerialize.Visible.Should().BeTrue();
        presentation.Dematerialize.Enabled.Should().BeFalse();
        presentation.Dematerialize.DisabledReason.Should().Be(
            ApplicationErrorCodes.SwissRoundOneRemovalBlockedRunning);
    }

    private static MatchSummaryRow Summary(Match match) =>
        new(match.Id, match.StageId, match.Status, match.HomeEntryId, match.AwayEntryId, match.Result);

    private static StructureStageLifecycleDto CreateStartBlockedLifecycle(string disabledReason) =>
        new(
            new StructureStageLifecycleTransitionDto(
                OverviewAssembler.ActionStartStage,
                false,
                disabledReason),
            null);

    private StructureMatchProductionPresentationDto AssemblePartialPresentation(
        StructureDrawExecutionBadge? drawBadge,
        StructureStageLifecycleDto? lifecycle,
        int current,
        int capacity)
    {
        var situation = TestCompetition.Create("Groups", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Groups(2, 2));
        var stage = situation.RequirePrimaryStage();
        ReplaceStageDrawRules.Execute(
            stage,
            stage.DrawsOf(),
            new DrawRules(DrawMode.Random, potRules: new PotRules(2)),
            _clock);
        stage.Prepare(_clock);

        var materialize = new StructureMaterializeDto(
            OverviewAssembler.ActionMaterializeMatches,
            OverviewAssembler.LabelVariantCreate,
            capacity,
            capacity - current,
            current,
            true,
            []);

        return StructureMatchProductionPresentationAssembler.Assemble(
            new StructureMatchProductionPresentationAssembler.Input(
                situation.Competition,
                stage,
                stage.DrawsOf(),
                [stage],
                StructureFormatKind.Groups,
                materialize,
                null,
                current,
                1,
                null,
                null,
                0,
                null,
                lifecycle,
                true,
                drawBadge,
                null,
                new Dictionary<StageId, StageStandingPenalties>()))!;
    }

    private StructureMatchProductionPresentationDto AssembleNoDeterminedPresentation(
        StructureDrawExecutionBadge? drawBadge,
        bool hasDrawRules)
    {
        var situation = TestCompetition.Create("Cup draw", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        ReplaceStageDrawRules.Execute(
            stage,
            stage.DrawsOf(),
            new DrawRules(DrawMode.Random, potRules: new PotRules(2)),
            _clock);
        stage.Prepare(_clock);

        var materialize = new StructureMaterializeDto(
            OverviewAssembler.ActionMaterializeFromOccupiedSlots,
            StructureMaterializeAssembler.LabelVariantIdle,
            0,
            0,
            0,
            false,
            [],
            StructureMaterializeDisabledReasons.NoDeterminedConfrontations);

        return StructureMatchProductionPresentationAssembler.Assemble(
            new StructureMatchProductionPresentationAssembler.Input(
                situation.Competition,
                stage,
                stage.DrawsOf(),
                [stage],
                StructureFormatKind.Cup,
                materialize,
                null,
                0,
                1,
                null,
                null,
                0,
                null,
                null,
                hasDrawRules,
                drawBadge,
                null,
                new Dictionary<StageId, StageStandingPenalties>()))!;
    }

    private StructureMatchProductionPresentationDto AssembleBlockedPresentation(string disabledReason)
    {
        var situation = TestCompetition.Create("Cup", _clock)
            .WithTeams("A", "B")
            .WithStructure(StructureIntent.Cup(2));
        var stage = situation.RequirePrimaryStage();
        stage.Prepare(_clock);

        var materialize = new StructureMaterializeDto(
            OverviewAssembler.ActionMaterializeFromOccupiedSlots,
            StructureMaterializeAssembler.LabelVariantIdle,
            0,
            0,
            0,
            false,
            [],
            disabledReason);

        return StructureMatchProductionPresentationAssembler.Assemble(
            new StructureMatchProductionPresentationAssembler.Input(
                situation.Competition,
                stage,
                stage.DrawsOf(),
                [stage],
                StructureFormatKind.Cup,
                materialize,
                null,
                0,
                1,
                null,
                null,
                0,
                null,
                null,
                false,
                null,
                null,
                new Dictionary<StageId, StageStandingPenalties>()))!;
    }
}
