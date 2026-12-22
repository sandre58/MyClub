// -----------------------------------------------------------------------
// <copyright file="StageDrawTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Stages.Events;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class StageDrawTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 11, 12, 0, 0, TimeSpan.Zero));
    private readonly CompetitionId _competitionId = CompetitionId.New();

    [Fact]
    public void EnsureSameStage_rejects_draws_from_another_stage()
    {
        var stage = CreateStage();
        var otherStage = CreateStage();
        var draws = new StageDraws(otherStage.Id);
        var draw = StageDrawService.CreateDraw(otherStage, draws, DrawResolutionKind.Slot, _clock);

        var act = () => StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, DrawInputs.ForSlot([EntryId.New()]));

        act.Should().Throw<ArgumentException>()
            .WithParameterName("draws")
            .WithMessage($"*{otherStage.Id}*")
            .WithMessage($"*{stage.Id}*");
    }

    [Fact]
    public void ApplySlotPlacement_on_non_published_draw_is_rejected()
    {
        var stage = CreateStage();
        stage.AddSlot("A");
        var entry = EntryId.New();
        var draws = new StageDraws(stage.Id);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, DrawInputs.ForSlot([entry]));
        StageDrawService.RecordDrawResolution(
            stage,
            draws,
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entry, "A")]),
            _clock);

        var act = () => StageDrawService.ApplySlotPlacement(
            stage,
            draws,
            draw.Id,
            new SlotAssignmentInstruction(stage.Id, "A", entry),
            _clock,
            []);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DrawInvalidTransition);
    }

    [Fact]
    public void ApplyGroupPlacement_on_non_published_draw_is_rejected()
    {
        var stage = CreateStage();
        var group = stage.AddGroup("A", _clock);
        var entry = EntryId.New();
        var draws = new StageDraws(stage.Id);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Group, _clock);
        StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, DrawInputs.ForGroup([entry]));
        StageDrawService.RecordDrawResolution(
            stage,
            draws,
            draw.Id,
            DrawResolution.ResolvedGroups([new GroupDrawPlacement(entry, group.Id)]),
            _clock);

        var act = () => StageDrawService.ApplyGroupPlacement(
            stage,
            draws,
            draw.Id,
            new GroupDrawPlacement(entry, group.Id));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DrawInvalidTransition);
    }

    [Fact]
    public void CreateDraw_rejects_second_non_cancelled_draw()
    {
        var stage = CreateStage();
        var draws = new StageDraws(stage.Id);
        StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);

        var act = () => StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.NonCancelledDrawAlreadyExists);
        draws.Draws.Should().HaveCount(1);
    }

    [Fact]
    public void CreateDraw_allows_new_draw_after_cancel()
    {
        var stage = CreateStage();
        var draws = new StageDraws(stage.Id);
        var first = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        StageDrawService.CancelDraw(stage, draws, first.Id, _clock);

        var second = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);

        second.Id.Should().NotBe(first.Id);
        draws.Draws.Should().HaveCount(2);
    }

    [Fact]
    public void CreateDraw_is_draft_not_resolved()
    {
        var stage = CreateStage();
        stage.ClearDomainEvents();

        var draws = new StageDraws(stage.Id);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);

        draw.Status.Should().Be(DrawStatus.Draft);
        draw.Kind.Should().Be(DrawResolutionKind.Slot);
        draw.Resolution.State.Should().Be(DrawResolutionState.NotResolved);
        draw.Inputs.Should().BeNull();
        draws.DomainEvents.Should().ContainSingle(e => e is StageDrawCreated);
    }

    [Fact]
    public void CreateDraw_rejects_when_stage_running()
    {
        var stage = CreateStage();
        stage.AddRound("R1", _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);

        var draws = new StageDraws(stage.Id);
        var act = () => StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.StructureLocked);
        draws.Draws.Should().BeEmpty();
        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void ConfigureDrawInputs_is_sole_entry_point_for_pool()
    {
        var stage = CreateStage();
        var draws = new StageDraws(stage.Id);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        var entries = new[] { EntryId.New(), EntryId.New() };

        StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, DrawInputs.ForSlot(entries));

        draw.Inputs!.Entries.Should().Equal(entries);
    }

    [Fact]
    public void RecordResolution_kind_mismatch_is_rejected()
    {
        var stage = CreateStage();
        var draws = new StageDraws(stage.Id);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        var entry = EntryId.New();
        StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, DrawInputs.ForSlot([entry]));
        var groupResolution = DrawResolution.ResolvedGroups(
            [new GroupDrawPlacement(entry, GroupId.New())]);

        var act = () => StageDrawService.RecordDrawResolution(stage, draws, draw.Id, groupResolution, _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DrawResolutionKindMismatch);
    }

    [Fact]
    public void MarkNoSolution_then_Publish_is_rejected()
    {
        var stage = CreateStage();
        var draws = new StageDraws(stage.Id);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, DrawInputs.ForSlot([EntryId.New()]));
        StageDrawService.MarkDrawNoSolution(stage, draws, draw.Id, _clock);

        draw.Resolution.State.Should().Be(DrawResolutionState.NoSolution);
        var act = () => StageDrawService.PublishDraw(stage, draws, draw.Id, _clock);
        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DrawInvalidTransition);
        draw.Status.Should().Be(DrawStatus.Draft);
    }

    [Fact]
    public void Published_draw_is_immutable()
    {
        var stage = CreateStage();
        var draws = new StageDraws(stage.Id);
        var (draw, _) = PublishSlotDraw(stage, draws);

        var actConfigure = () => StageDrawService.ConfigureDrawInputs(
            stage,
            draws,
            draw.Id,
            DrawInputs.ForSlot([EntryId.New()]));
        var actRecord = () => StageDrawService.RecordDrawResolution(
            stage,
            draws,
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(EntryId.New(), "A")]),
            _clock);

        actConfigure.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DrawImmutable);
        actRecord.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DrawImmutable);
    }

    [Fact]
    public void Cancel_then_Publish_is_rejected_and_rerun_uses_new_draw()
    {
        var stage = CreateStage();
        var draws = new StageDraws(stage.Id);
        var (draw1, _) = PublishSlotDraw(stage, draws);
        StageDrawService.CancelDraw(stage, draws, draw1.Id, _clock);

        draw1.Status.Should().Be(DrawStatus.Cancelled);
        var republish = () => StageDrawService.PublishDraw(stage, draws, draw1.Id, _clock);
        republish.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DrawInvalidTransition);

        var (draw2, _) = PublishSlotDraw(stage, draws);
        draw2.Id.Should().NotBe(draw1.Id);
        draw2.Status.Should().Be(DrawStatus.Published);
    }

    [Fact]
    public void ReplaceDrawRules_clear_rejected_while_non_cancelled_draw_exists()
    {
        var stage = CreateStage();
        var draws = new StageDraws(stage.Id);
        StageDrawService.ReplaceDrawRules(stage, draws, new DrawRules(DrawMode.Random), _clock);
        _ = PublishSlotDraw(stage, draws);

        var clear = () => StageDrawService.ReplaceDrawRules(stage, draws, null, _clock);

        clear.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.DrawRulesClearBlockedByActiveDraw);
        stage.Regulation.DrawRules.Should().NotBeNull();
    }

    [Fact]
    public void ReplaceDrawRules_clear_allowed_after_draw_cancelled()
    {
        var stage = CreateStage();
        var draws = new StageDraws(stage.Id);
        StageDrawService.ReplaceDrawRules(stage, draws, new DrawRules(DrawMode.Random), _clock);
        var (draw, _) = PublishSlotDraw(stage, draws);
        StageDrawService.CancelDraw(stage, draws, draw.Id, _clock);

        StageDrawService.ReplaceDrawRules(stage, draws, null, _clock);

        stage.Regulation.DrawRules.Should().BeNull();
    }

    [Fact]
    public void ReplaceDrawRules_clear_allowed_when_only_draft_draw_was_cancelled()
    {
        var stage = CreateStage();
        var draws = new StageDraws(stage.Id);
        StageDrawService.ReplaceDrawRules(stage, draws, new DrawRules(DrawMode.Random), _clock);
        var draft = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);

        var clearWhileDraft = () => StageDrawService.ReplaceDrawRules(stage, draws, null, _clock);
        clearWhileDraft.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.DrawRulesClearBlockedByActiveDraw);

        StageDrawService.CancelDraw(stage, draws, draft.Id, _clock);
        StageDrawService.ReplaceDrawRules(stage, draws, null, _clock);

        stage.Regulation.DrawRules.Should().BeNull();
    }

    [Fact]
    public void ReplaceDrawRules_allowed_while_draft_draw_not_yet_generated()
    {
        var stage = CreateStage();
        var draws = new StageDraws(stage.Id);
        StageDrawService.ReplaceDrawRules(stage, draws, new DrawRules(DrawMode.Random), _clock);
        _ = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);

        StageDrawService.ReplaceDrawRules(stage, draws, new DrawRules(DrawMode.Random, potRules: new PotRules(4)), _clock);

        stage.Regulation.DrawRules!.PotRules!.NumberOfPots.Should().Be(4);
    }

    [Fact]
    public void ReplaceDrawRules_rejected_after_generate_resolved()
    {
        var stage = CreateStage();
        var draws = new StageDraws(stage.Id);
        StageDrawService.ReplaceDrawRules(stage, draws, new DrawRules(DrawMode.Random), _clock);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        stage.AddSlot("A");
        var entry = EntryId.New();
        StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, DrawInputs.ForSlot([entry]));
        StageDrawService.RecordDrawResolution(
            stage,
            draws,
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entry, "A")]),
            _clock);

        var replace = () => StageDrawService.ReplaceDrawRules(
            stage,
            draws,
            new DrawRules(DrawMode.Random, potRules: new PotRules(6)),
            _clock);

        replace.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.DrawRulesReplaceBlockedAfterGenerate);
        stage.Regulation.DrawRules!.PotRules.Should().BeNull();
    }

    [Fact]
    public void ReplaceDrawRules_rejected_after_generate_no_solution()
    {
        var stage = CreateStage();
        var draws = new StageDraws(stage.Id);
        StageDrawService.ReplaceDrawRules(stage, draws, new DrawRules(DrawMode.Random), _clock);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, DrawInputs.ForSlot([EntryId.New()]));
        StageDrawService.MarkDrawNoSolution(stage, draws, draw.Id, _clock);

        var replace = () => StageDrawService.ReplaceDrawRules(
            stage,
            draws,
            new DrawRules(DrawMode.Random, potRules: new PotRules(3)),
            _clock);

        replace.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.DrawRulesReplaceBlockedAfterGenerate);
    }

    [Fact]
    public void ReplaceDrawRules_allowed_again_after_cancel_of_generated_draw()
    {
        var stage = CreateStage();
        var draws = new StageDraws(stage.Id);
        StageDrawService.ReplaceDrawRules(stage, draws, new DrawRules(DrawMode.Random), _clock);
        var (draw, _) = PublishSlotDraw(stage, draws);
        StageDrawService.CancelDraw(stage, draws, draw.Id, _clock);

        StageDrawService.ReplaceDrawRules(stage, draws, new DrawRules(DrawMode.Random, potRules: new PotRules(6)), _clock);

        stage.Regulation.DrawRules!.PotRules!.NumberOfPots.Should().Be(6);
    }

    [Fact]
    public void Fixed_slot_placements_do_not_create_DirectAssignment()
    {
        var stage = CreateStage();
        stage.AddSlot("A");
        var entry = EntryId.New();
        var draws = new StageDraws(stage.Id);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        StageDrawService.ConfigureDrawInputs(
            stage,
            draws,
            draw.Id,
            DrawInputs.ForSlot([entry], fixedPlacements: [new SlotDrawPlacement(entry, "A")]));

        stage.DirectAssignments.Should().BeEmpty();
        draw.Inputs!.FixedSlots.Should().ContainSingle();
    }

    [Fact]
    public void ToSlotAssignmentInstructions_from_published_slot_draw()
    {
        var stage = CreateStage();
        var draws = new StageDraws(stage.Id);
        var (draw, entry) = PublishSlotDraw(stage, draws);

        var instructions = draw.ToSlotAssignmentInstructions(stage.Id);

        instructions.Should().ContainSingle();
        instructions[0].StageId.Should().Be(stage.Id);
        instructions[0].SlotKey.Should().Be("SF1-A");
        instructions[0].EntryId.Should().Be(entry);
    }

    [Fact]
    public void SeedMap_and_PotMembership_are_draw_inputs_not_rules()
    {
        var entry = EntryId.New();
        var seeds = new SeedMap(new Dictionary<EntryId, int> { [entry] = 3 });
        var pots = new PotMembership(new Dictionary<EntryId, int> { [entry] = 1 });
        var inputs = DrawInputs.ForSlot([entry], seeds, pots);

        inputs.SeedMap!.Seeds[entry].Should().Be(3);
        inputs.PotMembership!.Pots[entry].Should().Be(1);
    }

    [Fact]
    public void RecordResolution_rejects_entry_outside_pool()
    {
        var stage = CreateStage();
        var inPool = EntryId.New();
        var outside = EntryId.New();
        var draws = new StageDraws(stage.Id);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, DrawInputs.ForSlot([inPool]));

        var act = () => StageDrawService.RecordDrawResolution(
            stage,
            draws,
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(outside, "A")]),
            _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DrawResolutionInvalid);
    }

    [Fact]
    public void RecordResolution_rejects_when_fixed_slot_placement_missing()
    {
        var stage = CreateStage();
        var fixedEntry = EntryId.New();
        var other = EntryId.New();
        var draws = new StageDraws(stage.Id);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        StageDrawService.ConfigureDrawInputs(
            stage,
            draws,
            draw.Id,
            DrawInputs.ForSlot(
                [fixedEntry, other],
                fixedPlacements: [new SlotDrawPlacement(fixedEntry, "A")]));

        var act = () => StageDrawService.RecordDrawResolution(
            stage,
            draws,
            draw.Id,
            DrawResolution.ResolvedSlots(
            [
                new SlotDrawPlacement(fixedEntry, "B"),
                new SlotDrawPlacement(other, "A")
            ]),
            _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DrawFixedPlacementViolation);
    }

    [Fact]
    public void RecordResolution_accepts_resolution_that_includes_fixed_slot()
    {
        var stage = CreateStage();
        var fixedEntry = EntryId.New();
        var other = EntryId.New();
        var draws = new StageDraws(stage.Id);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        StageDrawService.ConfigureDrawInputs(
            stage,
            draws,
            draw.Id,
            DrawInputs.ForSlot(
                [fixedEntry, other],
                fixedPlacements: [new SlotDrawPlacement(fixedEntry, "A")]));

        StageDrawService.RecordDrawResolution(
            stage,
            draws,
            draw.Id,
            DrawResolution.ResolvedSlots(
            [
                new SlotDrawPlacement(fixedEntry, "A"),
                new SlotDrawPlacement(other, "B")
            ]),
            _clock);

        draw.Resolution.State.Should().Be(DrawResolutionState.Resolved);
        draw.Resolution.SlotResults.Should().HaveCount(2);
    }

    [Fact]
    public void Group_draw_records_and_publishes_without_mutating_groups()
    {
        var stage = CreateStage();
        var group = stage.AddGroup("A", _clock);
        var entry = EntryId.New();
        var draws = new StageDraws(stage.Id);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Group, _clock);
        StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, DrawInputs.ForGroup([entry]));
        StageDrawService.RecordDrawResolution(
            stage,
            draws,
            draw.Id,
            DrawResolution.ResolvedGroups([new GroupDrawPlacement(entry, group.Id)]),
            _clock);
        StageDrawService.PublishDraw(stage, draws, draw.Id, _clock);

        draw.Status.Should().Be(DrawStatus.Published);
        group.EntryIds.Should().BeEmpty();
    }

    [Fact]
    public void Fixed_groups_on_slot_draw_inputs_are_rejected()
    {
        var entry = EntryId.New();
        var wrong = DrawInputs.ForGroup([entry], fixedPlacements: [new GroupDrawPlacement(entry, GroupId.New())]);

        var act = () => wrong.EnsureCompatibleWith(DrawResolutionKind.Slot);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DrawInputsInvalid);
    }

    [Fact]
    public void SeedMap_only_is_valid_without_PotMembership()
    {
        var a = EntryId.New();
        var b = EntryId.New();
        var seeds = new SeedMap(new Dictionary<EntryId, int> { [a] = 1, [b] = 2 });
        var inputs = DrawInputs.ForSlot([a, b], seeds);

        inputs.SeedMap.Should().NotBeNull();
        inputs.PotMembership.Should().BeNull();
        inputs.SeedMap.Seeds[a].Should().Be(1);
    }

    [Fact]
    public void PotMembership_only_is_valid_without_SeedMap()
    {
        var a = EntryId.New();
        var b = EntryId.New();
        var pots = new PotMembership(new Dictionary<EntryId, int> { [a] = 1, [b] = 1 });
        var inputs = DrawInputs.ForSlot([a, b], potMembership: pots);

        inputs.PotMembership.Should().NotBeNull();
        inputs.SeedMap.Should().BeNull();
        inputs.PotMembership.Pots[a].Should().Be(1);
    }

    [Fact]
    public void Single_slot_resolution_remains_a_valid_draw()
    {
        var stage = CreateStage();
        stage.AddSlot("Only");
        var entry = EntryId.New();
        var draws = new StageDraws(stage.Id);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, DrawInputs.ForSlot([entry]));
        StageDrawService.RecordDrawResolution(
            stage,
            draws,
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entry, "Only")]),
            _clock);
        StageDrawService.PublishDraw(stage, draws, draw.Id, _clock);

        draw.Status.Should().Be(DrawStatus.Published);
        draw.Resolution.State.Should().Be(DrawResolutionState.Resolved);
        draw.Resolution.SlotResults.Should().ContainSingle();
    }

    private Stage CreateStage() =>
        Stage.Create(_competitionId, new StageName("Knockout"), SampleRegulations.Standard(), _clock);

    private (Draw Draw, EntryId EntryId) PublishSlotDraw(Stage stage, StageDraws draws, string slotKey = "SF1-A")
    {
        if (stage.FindSlot(slotKey) is null)
        {
            stage.AddSlot(slotKey);
        }

        var entry = EntryId.New();
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, DrawInputs.ForSlot([entry]));
        StageDrawService.RecordDrawResolution(
            stage,
            draws,
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entry, slotKey)]),
            _clock);
        StageDrawService.PublishDraw(stage, draws, draw.Id, _clock);
        return (draw, entry);
    }
}
