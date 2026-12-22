// -----------------------------------------------------------------------
// <copyright file="StageSlotsTests.cs" company="Stéphane ANDRE">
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

public sealed class StageSlotsTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 9, 17, 0, 0, TimeSpan.Zero));

    [Fact]
    public void AddSlot_creates_slot_with_null_entry()
    {
        var stage = CreateCup();

        var slot = stage.AddSlot("QF1-A");

        slot.SlotKey.Should().Be("QF1-A");
        slot.EntryId.Should().BeNull();
        stage.Slots.Should().ContainSingle();
    }

    [Fact]
    public void AddSlot_rejects_empty_key()
    {
        var stage = CreateCup();

        var act = () => stage.AddSlot("  ");

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotKeyInvalid);
    }

    [Fact]
    public void AddSlot_rejects_duplicate_key()
    {
        var stage = CreateCup();
        stage.AddSlot("QF1-A");

        var act = () => stage.AddSlot("QF1-A");

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DuplicateSlotKey);
    }

    [Fact]
    public void AddSlot_rejects_key_longer_than_max()
    {
        var stage = CreateCup();
        var tooLong = new string('X', Slot.SlotKeyMaxLength + 1);

        var act = () => stage.AddSlot(tooLong);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotKeyInvalid);
    }

    [Fact]
    public void AssignEntryToSlot_writes_direct_and_entry()
    {
        var stage = CreateCup();
        stage.AddSlot("QF1-A");
        var entryId = Admit(stage, EntryId.New());

        stage.ClearDomainEvents();
        stage.AssignEntryToSlot("QF1-A", entryId, CompetitionStructureFixture.For(stage, [stage]), _clock);

        stage.DirectAssignments.Should().ContainSingle()
            .Which.Should().Be(new DirectAssignment("QF1-A", entryId));
        stage.FindSlot("QF1-A")!.EntryId.Should().Be(entryId);
        var changed = stage.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<StageSlotOccupantChanged>()
            .Subject;
        changed.SlotKey.Should().Be("QF1-A");
        changed.PreviousEntryId.Should().BeNull();
        changed.EntryId.Should().Be(entryId);
    }

    [Fact]
    public void AssignEntryToSlot_same_occupant_raises_no_occupant_changed_event()
    {
        var stage = CreateCup();
        stage.AddSlot("QF1-A");
        var entryId = Admit(stage, EntryId.New());
        stage.AssignEntryToSlot("QF1-A", entryId, CompetitionStructureFixture.For(stage, [stage]), _clock);
        stage.ClearDomainEvents();

        stage.AssignEntryToSlot("QF1-A", entryId, CompetitionStructureFixture.For(stage, [stage]), _clock);

        stage.FindSlot("QF1-A")!.EntryId.Should().Be(entryId);
        stage.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void AssignEntryToSlot_replacing_occupant_raises_one_occupant_changed_event()
    {
        var stage = CreateCup();
        stage.AddSlot("QF1-A");
        var first = Admit(stage, EntryId.New());
        var second = Admit(stage, EntryId.New());
        stage.AssignEntryToSlot("QF1-A", first, CompetitionStructureFixture.For(stage, [stage]), _clock);
        stage.ClearDomainEvents();

        stage.AssignEntryToSlot("QF1-A", second, CompetitionStructureFixture.For(stage, [stage]), _clock);

        var changed = stage.DomainEvents.OfType<StageSlotOccupantChanged>().Should().ContainSingle().Subject;
        changed.PreviousEntryId.Should().Be(first);
        changed.EntryId.Should().Be(second);
        stage.DomainEvents.Should().ContainSingle();
    }

    [Fact]
    public void AssignEntryToSlot_replaces_existing_direct()
    {
        var stage = CreateCup();
        stage.AddSlot("QF1-A");
        var first = Admit(stage, EntryId.New());
        var second = Admit(stage, EntryId.New());
        stage.AssignEntryToSlot("QF1-A", first, CompetitionStructureFixture.For(stage, [stage]), _clock);

        stage.AssignEntryToSlot("QF1-A", second, CompetitionStructureFixture.For(stage, [stage]), _clock);

        stage.DirectAssignments.Should().ContainSingle().Which.EntryId.Should().Be(second);
        stage.FindSlot("QF1-A")!.EntryId.Should().Be(second);
    }

    [Fact]
    public void AssignEntryToSlot_rejects_entry_not_in_population()
    {
        var stage = CreateCup();
        stage.AddSlot("QF1-A");

        var act = () => stage.AssignEntryToSlot("QF1-A", EntryId.New(), CompetitionStructureFixture.For(stage, [stage]), _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.EntryNotInPopulation);
    }

    [Fact]
    public void AssignEntryToSlot_rejects_duplicate_entry_on_another_slot()
    {
        var stage = CreateCup();
        stage.AddSlot("A");
        stage.AddSlot("B");
        var entryId = Admit(stage, EntryId.New());
        stage.AssignEntryToSlot("A", entryId, CompetitionStructureFixture.For(stage, [stage]), _clock);
        var act = () => stage.AssignEntryToSlot("B", entryId, CompetitionStructureFixture.For(stage, [stage]), _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DuplicateEntry);
    }

    [Fact]
    public void ReplaceProgressionRules_rejects_when_progression_targets_same_stage_slot()
    {
        var stage = CreateCup();
        var round = stage.AddRound("QF", _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.AddSlot("SF1-A");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        stage.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");

        var act = () => CompetitionStructureFixture.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(stage.Id, "SF1-A"))
            ]),
            _clock,
            [stage]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(RulesErrorCodes.ProgressionSameStageDestination);
    }

    [Fact]
    public void AssignEntryToSlot_rejects_when_progression_feeds_slot()
    {
        var stage = CreateCup();
        var round = stage.AddRound("QF", _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.AddSlot("SF1-A");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        stage.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");

        var act = () => CompetitionStructureFixture.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(stage.Id, "SF1-A"))
            ]),
            _clock,
            [stage]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(RulesErrorCodes.ProgressionSameStageDestination);
    }

    [Fact]
    public void AssignEntryToSlot_rejects_when_cross_stage_progression_feeds_slot()
    {
        var competitionId = CompetitionId.New();
        var source = CreateCup(competitionId);
        var downstream = CreateCup(competitionId);
        var round = source.AddRound("QF", _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        downstream.AddSlot("SF1-A");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        source.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");
        CompetitionStructureFixture.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [source, downstream]);
        var entryId = Admit(downstream, EntryId.New());

        var act = () => downstream.AssignEntryToSlot("SF1-A", entryId, CompetitionStructureFixture.For(downstream, [source, downstream]), _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotFeedConflict);
    }

    [Fact]
    public void AssignEntryToSlot_rejects_when_cross_stage_progression_destination_key_differs_only_by_normalization()
    {
        var competitionId = CompetitionId.New();
        var source = CreateCup(competitionId);
        var downstream = CreateCup(competitionId);
        var round = source.AddRound("QF", _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        downstream.AddSlot("SF1-A");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        source.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");
        CompetitionStructureFixture.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, " SF1-A "))
            ]),
            _clock,
            [source, downstream]);
        var entryId = Admit(downstream, EntryId.New());

        var act = () => downstream.AssignEntryToSlot("SF1-A", entryId, CompetitionStructureFixture.For(downstream, [source, downstream]), _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotFeedConflict);
    }

    [Fact]
    public void RemoveSlot_blocked_when_referenced_by_cross_stage_progression()
    {
        var competitionId = CompetitionId.New();
        var source = CreateCup(competitionId);
        var downstream = CreateCup(competitionId);
        var round = source.AddRound("QF", _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        downstream.AddSlot("SF1-A");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        source.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");
        CompetitionStructureFixture.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [source, downstream]);

        var act = () => downstream.RemoveSlot("SF1-A", CompetitionStructureFixture.For(downstream, [source, downstream]));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotReferenced);
    }

    [Fact]
    public void ClearSlotAssignment_clears_direct_and_entry()
    {
        var stage = CreateCup();
        stage.AddSlot("QF1-A");
        var entryId = Admit(stage, EntryId.New());
        stage.AssignEntryToSlot("QF1-A", entryId, CompetitionStructureFixture.For(stage, [stage]), _clock);

        stage.ClearDomainEvents();
        stage.ClearSlotAssignment("QF1-A", _clock);

        stage.DirectAssignments.Should().BeEmpty();
        stage.FindSlot("QF1-A")!.EntryId.Should().BeNull();
        var changed = stage.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<StageSlotOccupantChanged>()
            .Subject;
        changed.PreviousEntryId.Should().Be(entryId);
        changed.EntryId.Should().BeNull();
    }

    [Fact]
    public void ClearSlotAssignment_is_noop_when_no_direct_assignment()
    {
        var stage = CreateCup();
        stage.AddSlot("QF1-A");
        stage.ClearDomainEvents();

        stage.ClearSlotAssignment("QF1-A", _clock);

        stage.DirectAssignments.Should().BeEmpty();
        stage.FindSlot("QF1-A")!.EntryId.Should().BeNull();
        stage.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void RemoveSlot_blocked_when_direct_assignment_exists()
    {
        var stage = CreateCup();
        stage.AddSlot("QF1-A");
        var entryId = Admit(stage, EntryId.New());
        stage.AssignEntryToSlot("QF1-A", entryId, CompetitionStructureFixture.For(stage, [stage]), _clock);
        var act = () => stage.RemoveSlot("QF1-A", CompetitionStructureFixture.For(stage, [stage]));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotReferenced);
    }

    [Fact]
    public void AddSlot_in_Ready_is_rejected()
    {
        var stage = CreateCup();
        stage.AddRound("QF", _clock);
        stage.Prepare(_clock);
        stage.Status.Should().Be(StageStatus.Ready);

        var act = () => stage.AddSlot("QF1-A");

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);
        stage.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void Slot_mutations_locked_when_running()
    {
        var stage = CreateCup();
        stage.AddRound("QF", _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);

        var act = () => stage.AddSlot("QF1-A");

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);
    }

    private EntryId Admit(Stage stage, EntryId entryId)
    {
        var existing = stage.CompositionEntries.Select(e => e.EntryId).ToList();
        existing.Add(entryId);
        stage.ReplaceAffectationAuthoring(existing, _clock);
        return entryId;
    }

    private Stage CreateCup() => CreateCup(CompetitionId.New());

    private Stage CreateCup(CompetitionId competitionId) =>
        Stage.Create(
            competitionId,
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
}
