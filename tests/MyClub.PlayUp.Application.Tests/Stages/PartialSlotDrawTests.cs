// -----------------------------------------------------------------------
// <copyright file="PartialSlotDrawTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class PartialSlotDrawTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 30, 11, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Default_on_vacant_grid_keeps_explicit_slot_targets_when_competition_stages_are_passed()
    {
        var (stage, entries) = Cup(4);
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage]);
        var inputs = DrawInputs.ForSlot([entries[2], entries[3]]);
        ConfigureDrawInputs.Execute(stage, stage.DrawsOf(), draw.Id, inputs, [stage]);
        stage.GetDraw(draw.Id).InputsIntent.Should().Be(DrawInputsIntent.Default);

        var explicitTargets = new[] { stage.Slots[2].SlotKey, stage.Slots[3].SlotKey };
        GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            explicitTargets,
            randomSource: new SeededRandomSource(7));

        stage.GetDraw(draw.Id).Resolution.SlotResults
            .Select(placement => placement.SlotKey)
            .Should().Equal(explicitTargets);
        stage.GetDraw(draw.Id).Resolution.SlotResults.Should().HaveCount(2);
    }

    [Fact]
    public void Partial_records_inputs_intent_and_narrows_targets_to_free_slots()
    {
        var (stage, entries) = Cup(4);
        var occupiedKey = stage.Slots[0].SlotKey;
        stage.AssignEntryToSlot(occupiedKey, entries[0], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage]);
        var inputs = DrawInputsFactory.CreatePartial(stage, stage.DrawsOf(), [stage], DrawResolutionKind.Slot);
        ConfigureDrawInputs.Execute(stage, stage.DrawsOf(), draw.Id, inputs, [stage], DrawInputsIntent.Partial);
        stage.GetDraw(draw.Id).InputsIntent.Should().Be(DrawInputsIntent.Partial);

        GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            [.. stage.Slots.Select(slot => slot.SlotKey)],
            randomSource: new SeededRandomSource(3));

        stage.GetDraw(draw.Id).Resolution.SlotResults
            .Select(placement => placement.SlotKey)
            .Should().BeEquivalentTo(stage.Slots.Skip(1).Select(slot => slot.SlotKey));
    }

    // C2-ter voie P: Refaire Coupe sur un Partial appliqué relance un aperçu Partial (plus un blocage DA global).
    [Fact]
    public void Redo_after_applied_partial_draw_previews_a_new_partial_resolution()
    {
        var stage = SimpleSlots(2);
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage]);
        var inputs = DrawInputsFactory.CreatePartial(stage, stage.DrawsOf(), [stage], DrawResolutionKind.Slot);
        ConfigureDrawInputs.Execute(stage, stage.DrawsOf(), draw.Id, inputs, [stage], DrawInputsIntent.Partial);
        GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            [.. stage.Slots.Select(slot => slot.SlotKey)],
            randomSource: new SeededRandomSource(4));
        PublishDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        var result = RedoDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock, [stage]);

        result.IsResolved.Should().BeTrue();
        stage.GetDraw(draw.Id).Status.Should().Be(DrawStatus.Cancelled);
        var preview = stage.GetDraw(result.DrawId);
        preview.InputsIntent.Should().Be(DrawInputsIntent.Partial);
        preview.Status.Should().Be(DrawStatus.Draft);
        stage.Slots.Should().OnlyContain(slot => slot.EntryId == null);
    }

    [Fact]
    public void Partial_draw_fills_only_free_slots_and_keeps_manual_and_previous_occupants()
    {
        var (stage, entries) = Cup(4);
        var manualKey = stage.Slots[0].SlotKey;
        var previousKey = stage.Slots[1].SlotKey;
        stage.AssignEntryToSlot(manualKey, entries[0], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        stage.ApplyResolvedEntry(previousKey, entries[1], _clock, ResolutionProvenance.NonVerifiee());

        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage]);
        var inputs = DrawInputsFactory.CreatePartial(stage, stage.DrawsOf(), [stage], DrawResolutionKind.Slot);
        ConfigureDrawInputs.Execute(stage, stage.DrawsOf(), draw.Id, inputs, [stage], DrawInputsIntent.Partial);
        GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            [.. stage.Slots.Select(slot => slot.SlotKey)],
            randomSource: new SeededRandomSource(1));

        stage.FindSlot(manualKey)!.EntryId.Should().Be(entries[0]);
        stage.FindSlot(previousKey)!.EntryId.Should().Be(entries[1]);
        stage.Slots.Skip(2).Should().OnlyContain(slot => slot.EntryId == null);
        var resolution = stage.GetDraw(draw.Id).Resolution.SlotResults;
        resolution.Select(placement => placement.SlotKey).Should().BeEquivalentTo(
            stage.Slots.Skip(2).Select(slot => slot.SlotKey));
        resolution.Select(placement => placement.EntryId).Should().BeEquivalentTo([entries[2], entries[3]]);

        PublishDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        stage.FindSlot(manualKey)!.EntryId.Should().Be(entries[0]);
        stage.DirectAssignments.Should().ContainSingle(assignment => assignment.SlotKey == manualKey);
        stage.FindSlot(previousKey)!.EntryId.Should().Be(entries[1]);
        stage.Slots.Select(slot => slot.EntryId).Should().BeEquivalentTo(entries);

        CancelDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        var released = ReleaseDrawAlignedPlacements.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        released.ReleasedCount.Should().Be(2);
        stage.FindSlot(manualKey)!.EntryId.Should().Be(entries[0]);
        stage.FindSlot(previousKey)!.EntryId.Should().Be(entries[1]);
        stage.Slots.Skip(2).Should().OnlyContain(slot => slot.EntryId == null);
    }

    [Fact]
    public void Generate_does_not_move_occupants_and_redo_of_an_unapplied_draw_is_refused()
    {
        var (stage, entries) = Cup(2);
        var occupiedKey = stage.Slots[0].SlotKey;
        stage.AssignEntryToSlot(occupiedKey, entries[0], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage]);
        var inputs = DrawInputsFactory.CreatePartial(stage, stage.DrawsOf(), [stage], DrawResolutionKind.Slot);
        ConfigureDrawInputs.Execute(stage, stage.DrawsOf(), draw.Id, inputs, [stage], DrawInputsIntent.Partial);
        GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            [.. stage.Slots.Select(slot => slot.SlotKey)],
            randomSource: new SeededRandomSource(2));

        stage.FindSlot(occupiedKey)!.EntryId.Should().Be(entries[0]);
        stage.FindSlot(stage.Slots[1].SlotKey)!.EntryId.Should().BeNull();
        stage.GetDraw(draw.Id).Status.Should().Be(DrawStatus.Draft);

        var act = () => RedoDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock, [stage]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawRedoRequiresApplied);
        stage.FindSlot(occupiedKey)!.EntryId.Should().Be(entries[0]);
        stage.FindSlot(stage.Slots[1].SlotKey)!.EntryId.Should().BeNull();
        stage.GetDraw(draw.Id).Status.Should().Be(DrawStatus.Draft);
    }

    [Fact]
    public void Partial_refuses_no_free_slot_not_enough_teams_and_too_many_teams()
    {
        var full = Cup(2);
        full.Stage.ApplyResolvedEntry(full.Stage.Slots[0].SlotKey, full.Entries[0], _clock, ResolutionProvenance.NonVerifiee());
        full.Stage.ApplyResolvedEntry(full.Stage.Slots[1].SlotKey, full.Entries[1], _clock, ResolutionProvenance.NonVerifiee());
        ActPartial(full.Stage).Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawNoFreeSlot);
        full.Stage.Slots.Should().OnlyContain(slot => slot.EntryId != null);

        var shortPool = Cup(4, 2);
        shortPool.Stage.ApplyResolvedEntry(
            shortPool.Stage.Slots[0].SlotKey,
            shortPool.Entries[0],
            _clock,
            ResolutionProvenance.NonVerifiee());
        ActPartial(shortPool.Stage).Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawNotEnoughTeams);

        var extra = Cup(2, 3);
        extra.Stage.ApplyResolvedEntry(extra.Stage.Slots[0].SlotKey, extra.Entries[0], _clock, ResolutionProvenance.NonVerifiee());
        ActPartial(extra.Stage).Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawTooManyTeams);
        extra.Stage.FindSlot(extra.Stage.Slots[1].SlotKey)!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Apply_refuses_to_move_a_team_that_already_occupies_another_slot()
    {
        var (stage, entries) = Cup(2);
        var occupiedKey = stage.Slots[0].SlotKey;
        var freeKey = stage.Slots[1].SlotKey;
        stage.ApplyResolvedEntry(occupiedKey, entries[0], _clock, ResolutionProvenance.NonVerifiee());
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage]);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([entries[0]]));
        stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entries[0], freeKey)]),
            _clock);
        PublishDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        var act = () => ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawApplyFailure);
        stage.FindSlot(occupiedKey)!.EntryId.Should().Be(entries[0]);
        stage.FindSlot(freeKey)!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Reserved_qualification_slot_is_not_a_free_target()
    {
        var competition = CreateCompetition.Execute("Qual partial", _clock);
        var home = AddEntry.Execute(competition, "A", _clock).Id;
        var away = AddEntry.Execute(competition, "B", _clock).Id;
        var cup = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(2), _clock, [], TestStageDraws.Empty).Stage;
        ReplaceStageDrawRules.Execute(cup, cup.DrawsOf(), new DrawRules(DrawMode.Random), _clock);
        cup.ReplaceAffectationAuthoring([home, away], _clock);
        var league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(cup.Id, cup.Slots[0].SlotKey))
            ]),
            _clock);
        competition.AddStage(league.Id, _clock);

        var act = () => DrawInputsFactory.CreatePartial(cup, cup.DrawsOf(), [league, cup], DrawResolutionKind.Slot);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawTooManyTeams);
    }

    private Action ActPartial(Stage stage)
    {
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage]);
        return () =>
        {
            var inputs = DrawInputsFactory.CreatePartial(stage, stage.DrawsOf(), [stage], DrawResolutionKind.Slot);
            ConfigureDrawInputs.Execute(stage, stage.DrawsOf(), draw.Id, inputs, [stage], DrawInputsIntent.Partial);
        };
    }

    [Fact]
    public void Partial_redo_perimeter_after_releasing_both_slots_detects_too_many_unplaced_teams()
    {
        var (stage, entries) = Cup(2);
        stage.ApplyResolvedEntry(stage.Slots[0].SlotKey, entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry(stage.Slots[1].SlotKey, entries[1], _clock, ResolutionProvenance.NonVerifiee());
        stage.AddResolvedPopulationEntry(EntryId.New(), _clock, ResolutionProvenance.NonVerifiee());

        var aligned = new HashSet<string>(
            [stage.Slots[0].SlotKey, stage.Slots[1].SlotKey],
            StringComparer.Ordinal);

        SlotPartialDrawPlanner.TryGetPartialRedoBlockCode(stage, stage.DrawsOf(), [stage], aligned, DrawId.New())
            .Should().Be(ApplicationErrorCodes.DrawTooManyTeams);
    }

    private Stage SimpleSlots(int slots, int? teams = null)
    {
        var competition = CreateCompetition.Execute($"Slots {slots}", _clock);
        var teamCount = teams ?? slots;
        var entries = new EntryId[teamCount];
        for (var index = 0; index < teamCount; index++)
        {
            entries[index] = AddEntry.Execute(competition, $"T{index}", _clock).Id;
        }

        var stage = Stage.Create(
            competition.Id,
            new StageName("Phase"),
            SampleRegulations.Standard(),
            _clock);
        for (var index = 0; index < slots; index++)
        {
            stage.AddSlot($"S{index + 1}");
        }

        ReplaceStageDrawRules.Execute(stage, stage.DrawsOf(), new DrawRules(DrawMode.Random), _clock);
        stage.ReplaceAffectationAuthoring(entries, _clock);
        return stage;
    }

    private (Stage Stage, EntryId[] Entries) Cup(int slots, int? teams = null) =>
        CupCore(slots, teams ?? slots);

    private (Stage Stage, EntryId[] Entries) CupCore(int slots, int teams)
    {
        var competition = CreateCompetition.Execute($"Cup {slots}", _clock);
        var entries = new EntryId[teams];
        for (var index = 0; index < teams; index++)
        {
            entries[index] = AddEntry.Execute(competition, $"T{index}", _clock).Id;
        }

        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(slots), _clock, [], TestStageDraws.Empty).Stage;
        ReplaceStageDrawRules.Execute(stage, stage.DrawsOf(), new DrawRules(DrawMode.Random), _clock);
        stage.ReplaceAffectationAuthoring(entries, _clock);
        return (stage, entries);
    }
}
