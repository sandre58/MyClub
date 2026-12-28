// -----------------------------------------------------------------------
// <copyright file="StructureUseCaseTests.cs" company="Stéphane ANDRE">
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

namespace MyClub.PlayUp.Application.Tests.Competitions;

public sealed class StructureUseCaseTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 16, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void AddEntry_then_rename_and_delete_work_in_draft()
    {
        var competition = CreateCompetition.Execute("Org Cup", _clock);
        var entry = AddEntry.Execute(competition, "Alpha", _clock);
        entry.DisplayName.Should().Be("Alpha");

        RenameEntry.Execute(competition, entry.Id, "Alpha FC", _clock);
        competition.GetEntry(entry.Id).DisplayName.Should().Be("Alpha FC");

        var other = AddEntry.Execute(competition, "Beta", _clock);
        DeleteEntry.Execute(competition, other.Id, [], [], new Dictionary<StageId, StageSchedule>(), new NoOpMatchRepository(), _clock);
        competition.Entries.Should().ContainSingle(e => e.Id.Equals(entry.Id));
    }

    [Fact]
    public void WithdrawEntry_marks_forfait_while_running()
    {
        var competition = CreateCompetition.Execute("Org Cup", _clock);
        var entry = AddEntry.Execute(competition, "Alpha", _clock);
        AddEntry.Execute(competition, "Beta", _clock);
        competition.AddStage(StageId.New(), _clock);
        competition.Prepare(_clock);
        competition.Start(_clock);

        WithdrawEntry.Execute(competition, entry.Id, [], [], _clock);

        competition.GetEntry(entry.Id).Status.Should().Be(EntryStatus.Withdrawn);
    }

    [Fact]
    public void AddEntry_respects_maximum_teams()
    {
        var regulation = new Regulation(
            new EntryRules(1, 1),
            SampleRegulations.Standard().MatchRules,
            SampleRegulations.Standard().StandingRules);
        var competition = CreateCompetition.Execute("Tiny", regulation, _clock);
        AddEntry.Execute(competition, "Only", _clock);

        var act = () => AddEntry.Execute(competition, "TooMany", _clock);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.EntryCapacityExceeded);
    }

    [Fact]
    public void ReplaceRegulation_updates_entry_rules()
    {
        var competition = CreateCompetition.Execute("Reg", _clock);
        var replacement = new Regulation(
            new EntryRules(4, 16),
            SampleRegulations.Standard().MatchRules,
            SampleRegulations.Standard().StandingRules);

        ReplaceRegulation.Execute(competition, [], replacement, _clock);

        competition.Regulation.EntryRules.MinimumTeams.Should().Be(4);
        competition.Regulation.EntryRules.MaximumTeams.Should().Be(16);
    }

    [Fact]
    public void ReplaceRegulation_allows_maximum_equal_to_occupying_count()
    {
        var competition = CreateCompetition.Execute("Reg", _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        AddEntry.Execute(competition, "C", _clock);

        var replacement = new Regulation(
            new EntryRules(2, 3),
            SampleRegulations.Standard().MatchRules,
            SampleRegulations.Standard().StandingRules);

        ReplaceRegulation.Execute(competition, [], replacement, _clock);

        competition.Regulation.EntryRules.MaximumTeams.Should().Be(3);
        competition.Entries.Should().HaveCount(3);
    }

    [Fact]
    public void ReplaceRegulation_rejects_maximum_below_occupying_count()
    {
        var competition = CreateCompetition.Execute("Reg", _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        AddEntry.Execute(competition, "C", _clock);

        var replacement = new Regulation(
            new EntryRules(2, 2),
            SampleRegulations.Standard().MatchRules,
            SampleRegulations.Standard().StandingRules);

        var act = () => ReplaceRegulation.Execute(competition, [], replacement, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.EntryMaxBelowOccupying);
        competition.Regulation.EntryRules.MaximumTeams.Should().Be(
            EntryRules.DefaultMaximumTeams);
    }

    [Fact]
    public void ReplaceRegulation_rejects_maximum_below_cup_tree_entry_slots()
    {
        var competition = CreateCompetition.Execute("Tree", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(16, 2, false),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        var replacement = new Regulation(
            new EntryRules(2, 16),
            SampleRegulations.Standard().MatchRules,
            SampleRegulations.Standard().StandingRules);

        var act = () => ReplaceRegulation.Execute(competition, [stage], replacement, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(RulesErrorCodes.EntryRulesInvalid);
    }

    [Fact]
    public void ReplaceRegulation_allows_maximum_equal_to_cup_tree_entry_slots()
    {
        var competition = CreateCompetition.Execute("Tree", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(16, 2, false),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        var replacement = new Regulation(
            new EntryRules(2, 32),
            SampleRegulations.Standard().MatchRules,
            SampleRegulations.Standard().StandingRules);

        ReplaceRegulation.Execute(competition, [stage], replacement, _clock);

        competition.Regulation.EntryRules.MaximumTeams.Should().Be(32);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ready_stage_takes_new_defaults_only_when_it_returns_to_Draft(bool knockout)
    {
        var situation = TestCompetition.Create("Catch up", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(knockout ? StructureIntent.Cup(4) : StructureIntent.Championship())
            .PreparePrimaryStage();
        var competition = situation.Competition;
        var stage = situation.RequirePrimaryStage();
        var before = stage.Regulation;
        var replacement = new Regulation(
            competition.Regulation.EntryRules,
            new MatchRules(
                new MatchDuration(40, 2, 10),
                competition.Regulation.MatchRules.AdministrativeResultPolicy),
            competition.Regulation.StandingRules);

        ReplaceRegulation.Execute(competition, [stage], replacement, _clock);

        stage.Regulation.Should().Be(before);

        RevertToDraft.Execute(competition, stage, [], _clock);

        stage.Regulation.MatchRules.Duration.Should().Be(new MatchDuration(40, 2, 10));
        (stage.Regulation.StandingRules is null).Should().Be(knockout);
    }

    [Fact]
    public void ConfigureStructure_championship_builds_matchdays()
    {
        var situation = TestCompetition.Create("Champ", _clock)
            .WithStructure(StructureIntent.Championship());
        var stage = situation.RequirePrimaryStage();

        // Pre-Materialize: skeleton seed only (not calendar J).
        stage.Matchdays.Should().HaveCount(1);
        stage.Groups.Should().BeEmpty();
        stage.Rounds.Should().BeEmpty();
        situation.Competition.StageIds.Should().ContainSingle().Which.Should().Be(stage.Id);
    }

    [Fact]
    public void ConfigureStructure_groups_builds_groups_matchday_and_places()
    {
        var stage = TestCompetition.Create("Groups", _clock)
            .WithStructure(StructureIntent.Groups(4, 4))
            .RequirePrimaryStage();

        stage.Groups.Should().HaveCount(4);
        stage.Matchdays.Should().HaveCount(1);
        stage.UniformGroupCapacity.Should().Be(4);
        stage.Regulation.DrawRules.Should().BeNull();
    }

    [Fact]
    public void ConfigureStructure_cup_builds_round_and_power_of_two_slots()
    {
        var stage = TestCompetition.Create("Cup", _clock)
            .WithStructure(StructureIntent.Cup(8))
            .RequirePrimaryStage();

        stage.Rounds.Should().ContainSingle();
        stage.Slots.Should().HaveCount(8);
        stage.BracketPairs.Should().HaveCount(4);
        stage.FindBracketPair("P1")!.SlotAKey.Should().Be("S1");
        stage.FindBracketPair("P4")!.SlotBKey.Should().Be("S8");
    }

    [Fact]
    public void StructureSkeleton_Clear_removes_fixtures_before_bracket_pairs()
    {
        var competition = CreateCompetition.Execute("Cup-Clear", _clock);
        var result = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(4), _clock, [], TestStageDraws.Empty);
        var stage = result.Stage;
        var pair = stage.BracketPairs.First(p => p.PairKey == "P1");
        stage.AddFixture(stage.Rounds[0].Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);

        var impact = StructureSkeleton.Clear(competition, stage, stage.DrawsOf(), _clock, [stage]);

        impact.ClearedRounds.Should().Be(1);
        stage.Rounds.Should().BeEmpty();
        stage.BracketPairs.Should().BeEmpty();
        stage.Slots.Should().BeEmpty();
    }

    [Fact]
    public void AddCompetitionStage_materializes_a_cup_tree_after_an_existing_stage()
    {
        var competition = CreateCompetition.Execute("Cup-Tree-Birth", _clock);
        var groups = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 2, "Groups"),
            _clock,
            [],
            TestStageDraws.Empty).Stage;

        var knockout = AddCompetitionStage.Execute(
            competition,
            StructureIntent.CupTree(4, 3, false, "Knockout"),
            _clock,
            [groups]);

        knockout.CupShape.Should().NotBeNull();
        knockout.Slots.Should().NotBeEmpty();
        competition.StageIds.Should().HaveCount(2);
    }

    [Fact]
    public void ConfigureStructure_cup_rejects_non_power_of_two()
    {
        var act = () => StructureIntent.Cup(6);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CupBracketNotPowerOfTwo);
    }

    [Fact]
    public void ConfigureStructure_swiss_sets_settings_without_matchdays()
    {
        var competition = CreateCompetition.Execute("Swiss", _clock);
        var result = ConfigureStructure.Execute(competition, null, StructureIntent.Swiss(3, 4), _clock, [], TestStageDraws.Empty);

        result.Stage.IsSwiss.Should().BeTrue();
        result.Stage.SwissSettings!.RoundCount.Should().Be(3);
        result.Stage.Matchdays.Should().BeEmpty();
        result.Stage.Groups.Should().BeEmpty();
        result.Stage.Rounds.Should().BeEmpty();
        result.Stage.SwissSettings!.TeamCount.Should().Be(4);
        result.Stage.Slots.Should().HaveCount(4);
        result.Stage.BracketPairs.Should().HaveCount(2);
    }

    [Fact]
    public void StructureView_swiss_ready_for_schedule_path_not_materialization()
    {
        var competition = CreateCompetition.Execute("Swiss Ready", _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Swiss(4, 2), _clock, [], TestStageDraws.Empty);
        var view = StructureViewAssembler.Assemble(competition, [configured.Stage], new[] { configured.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());

        view.Format.Kind.Should().Be(StructureFormatKind.Swiss);
        view.Structure.SwissRoundCount.Should().Be(4);
        view.Structure.MatchdayCount.Should().Be(0);
        view.Readiness.ReadyForSchedulePath.Should().BeTrue();
        view.Readiness.ReadyForMaterialization.Should().BeFalse();
        view.Readiness.ReadyForDraw.Should().BeFalse();
        view.Readiness.ReadyForNextSlice.Should().BeTrue();
        view.Readiness.NextConstructionStepHint.Should().Be(StructureViewAssembler.NextStepRunSwissRounds);
        view.Readiness.Blockers.Should().BeEmpty();
    }

    [Fact]
    public void StructureView_readiness_requires_participants_and_structure()
    {
        var competition = CreateCompetition.Execute("Ready", _clock);
        var empty = StructureViewAssembler.Assemble(competition, [], TestStageDraws.Empty, new Dictionary<StageId, StageStandingPenalties>());
        empty.Readiness.ReadyForNextSlice.Should().BeFalse();
        empty.Readiness.NextConstructionStepHint.Should().Be(StructureViewAssembler.NextStepNone);
        empty.Readiness.Blockers.Should().Contain(StructureViewAssembler.BlockerInsufficientParticipants);
        empty.Readiness.Blockers.Should().Contain(StructureViewAssembler.BlockerMissingStage);

        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty);
        var view = StructureViewAssembler.Assemble(competition, [configured.Stage], new[] { configured.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());

        view.Format.Kind.Should().Be(StructureFormatKind.Championship);
        view.Readiness.ReadyForNextSlice.Should().BeTrue();
        view.Readiness.NextConstructionStepHint.Should().Be(StructureViewAssembler.NextStepBuildSchedule);
        view.Readiness.ReadyForSchedulePath.Should().BeTrue();
        view.Readiness.ReadyForDraw.Should().BeFalse();
        view.Readiness.Blockers.Should().BeEmpty();
    }

    [Fact]
    public void StructureView_groups_ready_for_draw()
    {
        var competition = CreateCompetition.Execute("G", _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        var configured = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 2),
            _clock,
            [],
            TestStageDraws.Empty);
        ReplaceStageDrawRules.Execute(
            configured.Stage,
            configured.Stage.DrawsOf(),
            new DrawRules(DrawMode.Random, potRules: new PotRules(2)),
            _clock);
        var view = StructureViewAssembler.Assemble(competition, [configured.Stage], new[] { configured.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());

        view.Readiness.ReadyForDraw.Should().BeTrue();
        view.Readiness.ReadyForNextSlice.Should().BeTrue();
        view.Readiness.NextConstructionStepHint.Should().Be(StructureViewAssembler.NextStepRunDraw);
    }

    [Fact]
    public void StructureView_groups_applied_draw_does_not_prompt_run_draw()
    {
        var competition = CreateCompetition.Execute("G Applied", _clock);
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
        stage.ReplaceManualEntries([.. competition.Entries.Select(e => e.Id)], _clock);

        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Group, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Group),
            [stage]);
        GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            groupTargets: [.. stage.Groups.Select(group => group.Id)]);
        PublishDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        var view = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Single();

        hub.DrawExecutionBadge.Should().Be(StructureDrawExecutionBadge.Applied);
        view.Readiness.ReadyForNextSlice.Should().BeFalse();
        view.Readiness.NextConstructionStepHint.Should().Be(StructureViewAssembler.NextStepNone);
    }

    [Fact]
    public void StructureView_orders_entries_and_declared_members_by_display_name()
    {
        var competition = CreateCompetition.Execute("Sort Cup", _clock);
        AddEntry.Execute(competition, "Zebra", _clock);
        var middle = AddEntry.Execute(competition, "Lyon", _clock);
        AddEntry.Execute(competition, "Alpha", _clock);

        AddDeclaredMember.Execute(competition, middle.Id, "Martin", DeclaredMemberRole.Player, _clock);
        AddDeclaredMember.Execute(competition, middle.Id, "Bernard", DeclaredMemberRole.Player, _clock);
        AddDeclaredMember.Execute(competition, middle.Id, "Dupont", DeclaredMemberRole.Staff, _clock);
        AddDeclaredMember.Execute(competition, middle.Id, "Alain", DeclaredMemberRole.Staff, _clock);

        var view = StructureViewAssembler.Assemble(competition, [], TestStageDraws.Empty, new Dictionary<StageId, StageStandingPenalties>());

        view.Participants.Entries.Select(entry => entry.DisplayName)
            .Should()
            .Equal("Alpha", "Lyon", "Zebra");

        var roster = view.Participants.Entries.Single(entry => entry.EntryId == middle.Id.Value)
            .DeclaredMembers!
            .Select(member => member.DisplayName);
        roster.Should().Equal("Alain", "Bernard", "Dupont", "Martin");
    }

    [Fact]
    public void StructureView_places_by_format_and_clear_draw_preserves_groups_places()
    {
        var cupCompetition = CreateCompetition.Execute("Cup N", _clock);
        AddEntry.Execute(cupCompetition, "A", _clock);
        AddEntry.Execute(cupCompetition, "B", _clock);
        var cup = ConfigureStructure.Execute(cupCompetition, null, StructureIntent.Cup(8), _clock, [], TestStageDraws.Empty);
        var cupHub = StructureViewAssembler.Assemble(cupCompetition, [cup.Stage], new[] { cup.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        cupHub.CompositionCapacity.Should().Be(8);

        // Multi-round Coupe: 14 form units (QF+SF+F) ⇒ Places N = 8 entry places.
        var multiCompetition = CreateCompetition.Execute("Cup multi N", _clock);
        var multi = ConfigureStructure.Execute(multiCompetition, null, StructureIntent.Cup(8), _clock, [], TestStageDraws.Empty);
        multi.Stage.AddRound("Demis", _clock);
        multi.Stage.AddRound("Finale", _clock);
        foreach (var key in new[] { "SF-1-A", "SF-1-B", "SF-2-A", "SF-2-B", "F-A", "F-B" })
        {
            multi.Stage.AddSlot(key);
        }

        multi.Stage.Slots.Count.Should().Be(14);
        multi.Stage.Rounds.Count.Should().Be(3);
        StructureViewAssembler.Assemble(multiCompetition, [multi.Stage], new[] { multi.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>())
            .Stages.Single()
            .CompositionCapacity.Should()
            .Be(8);

        var championshipCompetition = CreateCompetition.Execute("Champ N", _clock);
        AddEntry.Execute(championshipCompetition, "A", _clock);
        AddEntry.Execute(championshipCompetition, "B", _clock);
        AddEntry.Execute(championshipCompetition, "C", _clock);
        var championship =
            ConfigureStructure.Execute(championshipCompetition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty);
        var championshipHub = StructureViewAssembler
            .Assemble(championshipCompetition, [championship.Stage], new[] { championship.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>())
            .Stages.Single();
        championshipHub.CompositionCapacity.Should().Be(3);

        AddEntry.Execute(championshipCompetition, "D", _clock);
        StructureViewAssembler
            .Assemble(championshipCompetition, [championship.Stage], new[] { championship.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>())
            .Stages.Single()
            .CompositionCapacity.Should()
            .Be(4);

        var swissCompetition = CreateCompetition.Execute("Swiss N", _clock);
        AddEntry.Execute(swissCompetition, "A", _clock);
        AddEntry.Execute(swissCompetition, "B", _clock);
        var swiss = ConfigureStructure.Execute(swissCompetition, null, StructureIntent.Swiss(3, 2), _clock, [], TestStageDraws.Empty);
        StructureViewAssembler.Assemble(swissCompetition, [swiss.Stage], new[] { swiss.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>())
            .Stages.Single()
            .CompositionCapacity.Should()
            .Be(2);

        var groupsCompetition = CreateCompetition.Execute("Groups N", _clock);
        AddEntry.Execute(groupsCompetition, "A", _clock);
        AddEntry.Execute(groupsCompetition, "B", _clock);
        AddEntry.Execute(groupsCompetition, "C", _clock);
        AddEntry.Execute(groupsCompetition, "D", _clock);
        var groups = ConfigureStructure.Execute(
            groupsCompetition,
            null,
            StructureIntent.Groups(2, 4),
            _clock,
            [],
            TestStageDraws.Empty);
        groups.Stage.UniformGroupCapacity.Should().Be(4);
        var groupsHub = StructureViewAssembler.Assemble(groupsCompetition, [groups.Stage], new[] { groups.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        groupsHub.CompositionCapacity.Should().Be(8);
        groupsHub.GroupCapacities.Should().Equal(4, 4);

        groups.Stage.ReplaceDrawRules(null, _clock);
        groups.Stage.UniformGroupCapacity.Should().Be(4);
        StructureViewAssembler.Assemble(groupsCompetition, [groups.Stage], new[] { groups.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>())
            .Stages.Single()
            .CompositionCapacity.Should()
            .Be(8);
    }

    [Fact]
    public void StructureView_groups_places_ignore_draw_number_of_pots()
    {
        var competition = CreateCompetition.Execute("Places≠Pots", _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        AddEntry.Execute(competition, "C", _clock);
        AddEntry.Execute(competition, "D", _clock);
        var groups = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 4),
            _clock,
            [],
            TestStageDraws.Empty);
        ReplaceStageDrawRules.Execute(
            groups.Stage,
            groups.Stage.DrawsOf(),
            new DrawRules(DrawMode.Random, potRules: new PotRules(2)),
            _clock);

        var hub = StructureViewAssembler.Assemble(competition, [groups.Stage], new[] { groups.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();

        hub.GroupCapacities.Should().Equal(4, 4);
        hub.NumberOfPots.Should().Be(2);
        hub.CompositionCapacity.Should().Be(8);
    }

    [Fact]
    public void StructureView_includes_rename_when_stage_is_Draft_C18()
    {
        var competition = CreateCompetition.Execute("C18 Draft", _clock);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty);

        var hub = StructureViewAssembler.Assemble(competition, [configured.Stage], new[] { configured.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();

        hub.Status.Should().Be(StageStatus.Draft);
        hub.Actions.Should().Contain(StructureViewAssembler.ActionRenameStage);
    }

    [Fact]
    public void StructureView_includes_rename_when_stage_is_Suspended_C18()
    {
        var competition = CreateCompetition.Execute("C18 Suspended", _clock);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty);
        configured.Stage.Prepare(_clock);
        configured.Stage.Start(_clock, []);
        configured.Stage.Suspend(_clock);

        var hub = StructureViewAssembler.Assemble(competition, [configured.Stage], new[] { configured.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();

        hub.Status.Should().Be(StageStatus.Suspended);
        hub.Actions.Should().Contain(StructureViewAssembler.ActionRenameStage);
    }

    [Fact]
    public void StructureView_omits_rename_when_stage_is_Completed_C18()
    {
        var competition = CreateCompetition.Execute("C18 Completed", _clock);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty);
        configured.Stage.Prepare(_clock);
        configured.Stage.Start(_clock, []);
        configured.Stage.Complete(_clock);

        var hub = StructureViewAssembler.Assemble(competition, [configured.Stage], new[] { configured.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();

        hub.Status.Should().Be(StageStatus.Completed);
        hub.Actions.Should().NotContain(StructureViewAssembler.ActionRenameStage);
    }

    [Fact]
    public void StructureView_includes_rename_when_competition_Completed_but_stage_still_Running_C18_R2()
    {
        var competition = CreateCompetition.Execute("C18 R2", _clock);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty);
        var e1 = AddEntry.Execute(competition, "A", _clock).Id;
        var e2 = AddEntry.Execute(competition, "B", _clock).Id;
        ReplaceStageManualEntries.Execute(
            configured.Stage,
            configured.Stage.DrawsOf(),
            competition,
            [e1, e2],
            _clock,
            [configured.Stage]);
        configured.Stage.Prepare(_clock);
        configured.Stage.Start(_clock, []);
        competition.Prepare(_clock);
        StartCompetition.Execute(competition, _clock);
        competition.Complete(CompletionMode.Administrative, _clock);

        var hub = StructureViewAssembler.Assemble(competition, [configured.Stage], new[] { configured.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();

        competition.Status.Should().Be(CompetitionStatus.Completed);
        hub.Status.Should().Be(StageStatus.Running);
        hub.Actions.Should().Contain(StructureViewAssembler.ActionRenameStage);
    }

    [Fact]
    public void StructureView_exposes_rename_and_standing_when_stage_is_Running_classifying()
    {
        var competition = CreateCompetition.Execute("RenameActions", _clock);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty);
        configured.Stage.Prepare(_clock);
        configured.Stage.Start(_clock, []);

        var hub = StructureViewAssembler.Assemble(competition, [configured.Stage], new[] { configured.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();

        hub.Actions.Should().Contain(StructureViewAssembler.ActionRenameStage);
        hub.Actions.Should().Contain(StructureViewAssembler.ActionReplaceStandingRules);
        hub.Actions.Should().NotContain(StructureViewAssembler.ActionRemoveStage);
        hub.Actions.Should().NotContain(StructureViewAssembler.ActionRebuildStructure);
    }

    [Fact]
    public void StructureView_exposes_operational_actions_when_stage_is_Ready_without_production()
    {
        var competition = CreateCompetition.Execute("ReadyOps", _clock);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty);
        var e1 = AddEntry.Execute(competition, "A", _clock).Id;
        var e2 = AddEntry.Execute(competition, "B", _clock).Id;
        ReplaceStageManualEntries.Execute(
            configured.Stage,
            configured.Stage.DrawsOf(),
            competition,
            [e1, e2],
            _clock,
            [configured.Stage]);
        configured.Stage.Prepare(_clock);

        var hub = StructureViewAssembler.Assemble(competition, [configured.Stage], new[] { configured.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();

        hub.Status.Should().Be(StageStatus.Ready);
        hub.Actions.Should().Contain(StructureViewAssembler.ActionRenameStage);
        hub.Actions.Should().Contain(StructureViewAssembler.ActionReplaceManualEntries);
        hub.Actions.Should().NotContain(StructureViewAssembler.ActionReplaceMatchRules);
        hub.Actions.Should().NotContain(StructureViewAssembler.ActionReplaceStandingRules);
        hub.Actions.Should().NotContain(StructureViewAssembler.ActionReplaceDrawRules);
        hub.Actions.Should().NotContain(StructureViewAssembler.ActionReplaceDefaultTieFormat);
        hub.Actions.Should().NotContain(StructureViewAssembler.ActionReplaceRoundTieFormat);
        hub.Actions.Should().NotContain(StructureViewAssembler.ActionAddMatchday);
        hub.Actions.Should().NotContain(StructureViewAssembler.ActionRebuildStructure);
    }

    private sealed class NoOpMatchRepository : IMatchRepository
    {
        public Task<Match?> GetByIdForUpdateAsync(MatchId id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CompetitionId?> GetCompetitionIdReadOnlyAsync(MatchId id,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Match?> GetByIdReadOnlyAsync(MatchId id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Match>> ListByStageForUpdateAsync(
            StageId stageId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<Match>>> ListByStageIdsForUpdateAsync(
            IReadOnlyList<StageId> stageIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<Match>>> ListByStageIdsReadOnlyAsync(
            IReadOnlyList<StageId> stageIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<MatchSummaryRow>> ListSummaryRowsByStageReadOnlyAsync(
            StageId stageId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>>
            ListSummaryRowsByStageIdsReadOnlyAsync(
                IReadOnlyList<StageId> stageIds,
                CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<MatchAttentionSlice>>>
            ListAttentionSlicesByStageIdsReadOnlyAsync(
                IReadOnlyList<StageId> stageIds,
                CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<MatchSheetMemberRef>> ListSheetMemberRefsByCompetitionReadOnlyAsync(
            CompetitionId competitionId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public void Add(Match match)
        {
        }

        public void Remove(Match match)
        {
        }
    }
}
