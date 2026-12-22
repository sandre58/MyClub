// -----------------------------------------------------------------------
// <copyright file="ApplyDrawTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Stages.Events;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class ApplyDrawTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 11, 14, 0, 0, TimeSpan.Zero));
    private readonly CompetitionId _competitionId = CompetitionId.New();

    [Fact]
    public void Execute_R_Inv_1_denies_apply_when_draw_obsolete_after_allowed_pool_shrink()
    {
        var (stage, drawId, ids) = CreateGroupStageWithPublishedDraw();
        stage.ReplaceAffectationAuthoring([ids[0], ids[1], ids[2]], _clock);

        var draw = stage.GetDraw(drawId);
        DrawConsumptionConformance.IsObsoleteForConsumption(draw, stage).Should().BeTrue();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), drawId, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
        stage.Groups.Should().OnlyContain(g => g.EntryIds.Count == 0);
        draw.Status.Should().Be(DrawStatus.Published);
    }

    [Fact]
    public void Execute_rejects_missing_draw()
    {
        var stage = CreateStage();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), DrawId.New(), _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DrawNotFound);
    }

    [Fact]
    public void Execute_rejects_draft_draw()
    {
        var stage = CreateStage();
        var draw = stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        var entry = EntryId.New();
        stage.AddSlot("A");
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([entry]));
        stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entry, "A")]),
            _clock);
        stage.ClearDomainEvents();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawApplyFailure);
        stage.FindSlot("A")!.EntryId.Should().BeNull();
        stage.DomainEvents.Should().BeEmpty();
        draw.Status.Should().Be(DrawStatus.Draft);
    }

    [Fact]
    public void Execute_rejects_cancelled_draw()
    {
        var stage = CreateStage();
        var (draw, _) = PublishSlotDraw(stage, "A");
        stage.CancelDraw(draw.Id, _clock);
        stage.ClearDomainEvents();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawApplyFailure);
        stage.FindSlot("A")!.EntryId.Should().BeNull();
        stage.DomainEvents.Should().BeEmpty();
        draw.Status.Should().Be(DrawStatus.Cancelled);
    }

    [Fact]
    public void Execute_rejects_not_resolved_draw()
    {
        var stage = CreateStage();
        stage.AddSlot("A");
        var draw = stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([EntryId.New()]));
        stage.ClearDomainEvents();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawApplyFailure);
        stage.FindSlot("A")!.EntryId.Should().BeNull();
        stage.DomainEvents.Should().BeEmpty();
        draw.Resolution.State.Should().Be(DrawResolutionState.NotResolved);
    }

    [Fact]
    public void Execute_rejects_no_solution_draw()
    {
        var stage = CreateStage();
        stage.AddSlot("A");
        var draw = stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([EntryId.New()]));
        stage.MarkDrawNoSolution(draw.Id, _clock);
        stage.ClearDomainEvents();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawApplyFailure);
        stage.FindSlot("A")!.EntryId.Should().BeNull();
        stage.DomainEvents.Should().BeEmpty();
        draw.Resolution.State.Should().Be(DrawResolutionState.NoSolution);
        draw.Status.Should().Be(DrawStatus.Draft);
    }

    [Fact]
    public void Execute_slot_applies_resolution()
    {
        var stage = CreateStage();
        var (draw, entry) = PublishSlotDraw(stage, "A");

        var result = ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        result.SlotInstructions.Should().ContainSingle();
        result.SlotInstructions[0].EntryId.Should().Be(entry);
        result.CreatedMatches.Should().BeEmpty();
        stage.FindSlot("A")!.EntryId.Should().Be(entry);
        draw.Status.Should().Be(DrawStatus.Published);
        draw.Resolution.State.Should().Be(DrawResolutionState.Resolved);
    }

    [Fact]
    public void Execute_slot_idempotent_when_already_conform()
    {
        var stage = CreateStage();
        var (draw, entry) = PublishSlotDraw(stage, "A");
        ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        stage.ClearDomainEvents();

        var result = ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        result.SlotInstructions.Should().ContainSingle();
        stage.FindSlot("A")!.EntryId.Should().Be(entry);
        stage.DomainEvents.Should().NotContain(e => e is StageSlotOccupantChanged);
    }

    [Fact]
    public void Execute_slot_rejects_when_stage_running()
    {
        var stage = CreateStage();
        stage.AddRound("R1", _clock);
        var (draw, _) = PublishSlotDraw(stage, "A");
        stage.Prepare(_clock);
        stage.Start(_clock, []);
        stage.ClearDomainEvents();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
        stage.FindSlot("A")!.EntryId.Should().BeNull();
        draw.Status.Should().Be(DrawStatus.Published);
    }

    [Fact]
    public void Execute_slot_rejects_when_stage_suspended()
    {
        var stage = CreateStage();
        stage.AddRound("R1", _clock);
        var (draw, _) = PublishSlotDraw(stage, "A");
        stage.Prepare(_clock);
        stage.Start(_clock, []);
        stage.Suspend(_clock);
        stage.ClearDomainEvents();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
        stage.FindSlot("A")!.EntryId.Should().BeNull();
        draw.Status.Should().Be(DrawStatus.Published);
    }

    [Fact]
    public void Execute_slot_rejects_when_stage_completed()
    {
        var stage = CreateStage();
        stage.AddRound("R1", _clock);
        var (draw, _) = PublishSlotDraw(stage, "A");
        stage.Prepare(_clock);
        stage.Start(_clock, []);
        stage.Complete(_clock);
        stage.ClearDomainEvents();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
        stage.FindSlot("A")!.EntryId.Should().BeNull();
        stage.DomainEvents.Should().BeEmpty();
        draw.Status.Should().Be(DrawStatus.Published);
        stage.Status.Should().Be(StageStatus.Completed);
    }

    [Fact]
    public void Execute_slot_rejects_divergent_occupant()
    {
        var stage = CreateStage();
        var (draw, entry) = PublishSlotDraw(stage, "A");
        var other = EntryId.New();
        stage.ApplyResolvedEntry("A", other, _clock, ResolutionProvenance.NonVerifiee());
        stage.ClearDomainEvents();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawApplyFailure);
        stage.FindSlot("A")!.EntryId.Should().Be(other);
        stage.DomainEvents.Should().BeEmpty();
        _ = entry;
    }

    [Fact]
    public void Execute_slot_rejects_missing_slot_without_mutation()
    {
        var stage = CreateStage();
        var entry = EntryId.New();
        var draw = stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([entry]));
        stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entry, "Missing")]),
            _clock);
        stage.PublishDraw(draw.Id, _clock);
        stage.AddSlot("A");
        stage.ClearDomainEvents();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawApplyFailure);
        stage.FindSlot("A")!.EntryId.Should().BeNull();
        stage.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Execute_slot_rejects_direct_assignment_conflict()
    {
        var stage = CreateStage();
        var (draw, entry) = PublishSlotDraw(stage, "A");
        var direct = EntryId.New();
        stage.ReplaceAffectationAuthoring([direct], _clock);
        stage.AssignEntryToSlot("A", direct, CompetitionInboundFeeds.For(stage, [stage]), _clock);
        stage.ClearDomainEvents();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawApplyFailure);
        stage.FindSlot("A")!.EntryId.Should().Be(direct);
        stage.DomainEvents.Should().BeEmpty();
        _ = entry;
    }

    [Fact]
    public void Execute_slot_preflight_failure_mutates_nothing_on_second_slot()
    {
        var stage = CreateStage();
        stage.AddSlot("A");
        stage.AddSlot("B");
        var e1 = EntryId.New();
        var e2 = EntryId.New();
        var draw = stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([e1, e2]));
        stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots(
            [
                new SlotDrawPlacement(e1, "A"),
                new SlotDrawPlacement(e2, "B")
            ]),
            _clock);
        stage.PublishDraw(draw.Id, _clock);
        stage.ApplyResolvedEntry("B", EntryId.New(), _clock, ResolutionProvenance.NonVerifiee());
        stage.ClearDomainEvents();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawApplyFailure);
        stage.FindSlot("A")!.EntryId.Should().BeNull();
        stage.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Execute_group_applies_resolution()
    {
        var stage = CreateStage();
        var group = stage.AddGroup("A", _clock);
        var entry = EntryId.New();
        var draw = PublishGroupDraw(stage, entry, group.Id);

        var result = ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        result.SlotInstructions.Should().BeEmpty();
        result.CreatedMatches.Should().BeEmpty();
        group.EntryIds.Should().ContainSingle().Which.Should().Be(entry);
        draw.Status.Should().Be(DrawStatus.Published);
        draw.Resolution.State.Should().Be(DrawResolutionState.Resolved);
    }

    [Fact]
    public void Execute_group_idempotent_when_already_conform()
    {
        var stage = CreateStage();
        var group = stage.AddGroup("A", _clock);
        var entry = EntryId.New();
        var draw = PublishGroupDraw(stage, entry, group.Id);
        ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        var result = ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        result.SlotInstructions.Should().BeEmpty();
        group.EntryIds.Should().ContainSingle().Which.Should().Be(entry);
    }

    [Fact]
    public void Execute_group_entry_in_another_group_is_obsolete_and_is_not_moved()
    {
        var stage = CreateStage();
        var groupA = stage.AddGroup("A", _clock);
        var groupB = stage.AddGroup("B", _clock);
        var entry = EntryId.New();
        var draw = PublishGroupDraw(stage, entry, groupA.Id);
        stage.AssignEntryToGroup(groupB.Id, entry);

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
        groupA.EntryIds.Should().BeEmpty();
        groupB.EntryIds.Should().ContainSingle().Which.Should().Be(entry);
    }

    [Fact]
    public void Execute_group_move_refused_when_entry_on_attached_match()
    {
        var stage = CreateStage();
        var groupA = stage.AddGroup("A", _clock);
        var groupB = stage.AddGroup("B", _clock);
        var matchday = stage.AddMatchday(1, _clock);
        var entryA = EntryId.New();
        var entryB = EntryId.New();
        stage.AssignEntryToGroup(groupB.Id, entryA);
        stage.AssignEntryToGroup(groupB.Id, entryB);

        var fixture = stage.AddFixture(matchday.Id, _clock);
        var match = Match.Create(_competitionId, stage.Id, entryA, entryB, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);

        var draw = PublishGroupDraw(stage, entryA, groupA.Id);

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock, [match]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
        groupB.EntryIds.Should().Contain(entryA);
        groupA.EntryIds.Should().BeEmpty();
    }

    [Fact]
    public void Execute_group_add_allowed_after_partial_materialize()
    {
        var stage = CreateStage();
        var group = stage.AddGroup("A", _clock);
        var matchday = stage.AddMatchday(1, _clock);
        var entryA = EntryId.New();
        var entryB = EntryId.New();
        var entryC = EntryId.New();
        stage.AssignEntryToGroup(group.Id, entryA);
        stage.AssignEntryToGroup(group.Id, entryB);

        var fixture = stage.AddFixture(matchday.Id, _clock);
        var match = Match.Create(_competitionId, stage.Id, entryA, entryB, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);

        var draw = PublishGroupDraw(stage, entryC, group.Id);

        var result = ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock, [match]);

        result.SlotInstructions.Should().BeEmpty();
        group.EntryIds.Should().Contain(entryA);
        group.EntryIds.Should().Contain(entryB);
        group.EntryIds.Should().Contain(entryC);
    }

    [Fact]
    public void Execute_group_rematerialize_leaves_unrelated_entries()
    {
        var stage = CreateStage();
        var groupA = stage.AddGroup("A", _clock);
        var groupB = stage.AddGroup("B", _clock);
        var drawn = EntryId.New();
        var outsider = EntryId.New();
        stage.AssignEntryToGroup(groupB.Id, outsider);
        var draw = PublishGroupDraw(stage, drawn, groupA.Id);
        stage.AssignEntryToGroup(groupB.Id, drawn);

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
        groupA.EntryIds.Should().BeEmpty();
        groupB.EntryIds.Should().Contain(drawn);
        groupB.EntryIds.Should().Contain(outsider);
    }

    [Fact]
    public void Execute_group_rejects_missing_group_without_mutation()
    {
        var stage = CreateStage();
        var existing = stage.AddGroup("A", _clock);
        var entry = EntryId.New();
        var missingGroupId = GroupId.New();
        var draw = stage.CreateDraw(DrawResolutionKind.Group, _clock);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForGroup([entry]));
        stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedGroups([new GroupDrawPlacement(entry, missingGroupId)]),
            _clock);
        stage.PublishDraw(draw.Id, _clock);
        stage.ClearDomainEvents();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawApplyFailure);
        existing.EntryIds.Should().BeEmpty();
        stage.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Execute_group_rejects_when_structure_locked()
    {
        var stage = CreateStage();
        var group = stage.AddGroup("A", _clock);
        var prepareEntry = EntryId.New();
        stage.AssignEntryToGroup(group.Id, prepareEntry);
        stage.AddMatchday(1, _clock);

        var entry = EntryId.New();
        var draw = PublishGroupDraw(stage, entry, group.Id);

        stage.Prepare(_clock);
        stage.Start(_clock, []);
        stage.ClearDomainEvents();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
        group.EntryIds.Should().Equal(prepareEntry);
        stage.DomainEvents.Should().BeEmpty();
        draw.Status.Should().Be(DrawStatus.Published);
    }

    [Fact]
    public void Execute_group_rejects_when_stage_suspended()
    {
        var stage = CreateStage();
        var group = stage.AddGroup("A", _clock);
        var prepareEntry = EntryId.New();
        stage.AssignEntryToGroup(group.Id, prepareEntry);
        stage.AddMatchday(1, _clock);

        var entry = EntryId.New();
        var draw = PublishGroupDraw(stage, entry, group.Id);

        stage.Prepare(_clock);
        stage.Start(_clock, []);
        stage.Suspend(_clock);
        stage.ClearDomainEvents();

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
        group.EntryIds.Should().Equal(prepareEntry);
        stage.DomainEvents.Should().BeEmpty();
        draw.Status.Should().Be(DrawStatus.Published);
        stage.Status.Should().Be(StageStatus.Suspended);
    }

    [Fact]
    public void Execute_group_move_in_Ready_without_attached_matches_succeeds()
    {
        var stage = CreateStage();
        var groupA = stage.AddGroup("A", _clock);
        var groupB = stage.AddGroup("B", _clock);
        var entry = EntryId.New();
        var draw = PublishGroupDraw(stage, entry, groupA.Id);
        stage.AssignEntryToGroup(groupB.Id, entry);
        stage.AddMatchday(1, _clock);
        stage.Prepare(_clock);

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
        groupA.EntryIds.Should().BeEmpty();
        groupB.EntryIds.Should().ContainSingle().Which.Should().Be(entry);
        stage.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void Execute_group_move_in_Ready_with_attached_matches_is_refused()
    {
        var stage = CreateStage();
        var groupA = stage.AddGroup("A", _clock);
        var groupB = stage.AddGroup("B", _clock);
        var matchday = stage.AddMatchday(1, _clock);
        var entry = EntryId.New();
        var other = EntryId.New();
        var draw = PublishGroupDraw(stage, entry, groupA.Id);
        stage.AssignEntryToGroup(groupB.Id, entry);
        stage.AssignEntryToGroup(groupB.Id, other);
        var fixture = stage.AddFixture(matchday.Id, _clock);
        var match = Match.Create(_competitionId, stage.Id, entry, other, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        stage.Prepare(_clock);

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock, [match]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
        groupB.EntryIds.Should().Contain(entry);
        groupA.EntryIds.Should().BeEmpty();
        stage.Status.Should().Be(StageStatus.Ready);
    }

    private (Stage Stage, DrawId DrawId, EntryId[] EntryIds) CreateGroupStageWithPublishedDraw()
    {
        var competition = CreateCompetition.Execute("apply-c-enf", _clock);
        var ids = Enumerable.Range(0, 4)
            .Select(i => AddEntry.Execute(competition, $"T{i}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 2),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        ReplaceStageDrawRules.Execute(
            stage,
            stage.DrawsOf(),
            new DrawRules(DrawMode.Random, potRules: new PotRules(2)),
            _clock);
        stage.ReplaceAffectationAuthoring(ids, _clock);
        var draw = PublishGroupDrawOnStage(stage);
        return (stage, draw.Id, ids);
    }

    private Draw PublishGroupDrawOnStage(Stage stage)
    {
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
            groupTargets: [.. stage.Groups.Select(g => g.Id)]).IsResolved.Should().BeTrue();
        PublishDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        return draw;
    }

    private Stage CreateStage() =>
        Stage.Create(_competitionId, new StageName("Phase"), SampleRegulations.Standard(), _clock);

    private (Draw Draw, EntryId Entry) PublishSlotDraw(Stage stage, string slotKey)
    {
        stage.AddSlot(slotKey);
        var entry = EntryId.New();
        stage.ReplaceAffectationAuthoring([entry], _clock);
        var draw = stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([entry]));
        stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entry, slotKey)]),
            _clock);
        stage.PublishDraw(draw.Id, _clock);
        return (draw, entry);
    }

    private Draw PublishGroupDraw(Stage stage, EntryId entry, GroupId groupId)
    {
        stage.ReplaceAffectationAuthoring([entry], _clock);
        var draw = stage.CreateDraw(DrawResolutionKind.Group, _clock);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForGroup([entry]));
        stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedGroups([new GroupDrawPlacement(entry, groupId)]),
            _clock);
        stage.PublishDraw(draw.Id, _clock);
        return draw;
    }

    [Fact]
    public void Execute_applies_entry_round_draw_when_team_already_occupies_round_two_slot()
    {
        var stage = Stage.Create(_competitionId, new StageName("Tree"), SampleRegulations.Standard(), _clock);
        CompetitionInboundFeeds.MaterializeCupTree(stage, CupShape.Create(4, 3, false), _clock, [stage]);
        var entries = Enumerable.Range(0, 8).Select(_ => EntryId.New()).ToArray();
        stage.ReplaceAffectationAuthoring(entries, _clock);
        stage.ApplyResolvedEntry("T2-S1", entries[0], _clock, ResolutionProvenance.NonVerifiee());
        var draw = stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot(entries));
        var slotTargets = stage.PlaceableSlotKeys;
        GenerateDrawResolution.Execute(stage, stage.DrawsOf(), draw.Id, _clock, [stage], slotTargets).IsResolved.Should().BeTrue();
        PublishDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().NotThrow();
        stage.FindSlot("T2-S1")!.EntryId.Should().Be(entries[0]);
        foreach (var key in stage.PlaceableSlotKeys)
        {
            stage.FindSlot(key)!.EntryId.Should().NotBeNull();
        }
    }
}
