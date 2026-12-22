// -----------------------------------------------------------------------
// <copyright file="AssignEntryToSlotTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Manual Cup placement — AssignEntryToSlot / ClearSlotAssignment Application wrappers.
/// </summary>
public sealed class AssignEntryToSlotTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 9, 24, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Assign_then_clear_round_trips_direct_assignment()
    {
        var (stage, entryId) = SeedCupWithPopulation();

        AssignEntryToSlot.Execute(stage, stage.DrawsOf(), "S1", entryId, null, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock)
            .Should().BeTrue();

        stage.DirectAssignments.Should().ContainSingle(a =>
            a.SlotKey == "S1" && a.EntryId.Equals(entryId));
        stage.FindSlot("S1")!.EntryId.Should().Be(entryId);

        ClearSlotAssignment.Execute(stage, stage.DrawsOf(), "S1", entryId, _clock).Should().BeTrue();

        stage.DirectAssignments.Should().BeEmpty();
        stage.FindSlot("S1")!.EntryId.Should().BeNull();
    }

    // Cup Start (Q1) requires a full entry round before Running; these cases seed both slots then Start.
    [Fact]
    public void Assign_rejects_when_stage_running()
    {
        var (competition, stage, first, second) = SeedCupWithTwoEntries();
        var slotA = stage.Slots[0].SlotKey;
        var slotB = stage.Slots[1].SlotKey;
        stage.ApplyResolvedEntry(slotA, first, _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry(slotB, second, _clock, ResolutionProvenance.NonVerifiee());
        StartCupFromOccupiedSlots(competition, stage);

        var act = () => AssignEntryToSlot.Execute(stage, stage.DrawsOf(), slotA, second, first, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void Clear_rejects_when_stage_running()
    {
        var (competition, stage, first, second) = SeedCupWithTwoEntries();
        var slotA = stage.Slots[0].SlotKey;
        var slotB = stage.Slots[1].SlotKey;
        AssignEntryToSlot.Execute(stage, stage.DrawsOf(), slotA, first, null, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock);
        stage.ApplyResolvedEntry(slotB, second, _clock, ResolutionProvenance.NonVerifiee());
        StartCupFromOccupiedSlots(competition, stage);

        var act = () => ClearSlotAssignment.Execute(stage, stage.DrawsOf(), slotA, first, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void Assign_rejects_empty_slot_key()
    {
        var (stage, entryId) = SeedCupWithPopulation();

        var act = () => AssignEntryToSlot.Execute(stage, stage.DrawsOf(), "  ", entryId, null, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.InvalidStructureIntent);
    }

    [Fact]
    public void Assign_propagates_entry_not_in_population()
    {
        var (stage, _) = SeedCupWithPopulation();
        var outsider = EntryId.New();

        var act = () => AssignEntryToSlot.Execute(stage, stage.DrawsOf(), "S1", outsider, null, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.EntryNotInPopulation);
    }

    [Fact]
    public void Clear_is_noop_when_no_direct_assignment()
    {
        var (stage, _) = SeedCupWithPopulation();
        stage.ApplyResolvedEntry("S1", stage.CompositionEntries[0].EntryId, _clock, ResolutionProvenance.NonVerifiee());

        var occupant = stage.FindSlot("S1")!.EntryId;
        ClearSlotAssignment.Execute(stage, stage.DrawsOf(), "S1", occupant, _clock).Should().BeFalse();

        stage.DirectAssignments.Should().BeEmpty();
        stage.FindSlot("S1")!.EntryId.Should().NotBeNull();
    }

    [Fact]
    public void Assign_refuses_when_materialized_pair_would_diverge()
    {
        var (stage, entryA, entryB, match) = SeedMaterializedCupPair();
        var other = stage.CompositionEntries.First(e => !e.EntryId.Equals(entryA) && !e.EntryId.Equals(entryB)).EntryId;

        var act = () => AssignEntryToSlot.Execute(stage, stage.DrawsOf(), "S1", other, entryA, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock, [match]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.MaterializedOpponentConflict);
        stage.FindSlot("S1")!.EntryId.Should().Be(entryA);
        stage.FindSlot("S2")!.EntryId.Should().Be(entryB);
    }

    [Fact]
    public void Clear_unresolves_materialized_side_then_frees_slot()
    {
        var (stage, entryA, entryB, match) = SeedMaterializedCupPair();
        stage.AssignEntryToSlot("S1", entryA, CompetitionInboundFeeds.For(stage, [stage]), _clock, MaterializedParticipantSnapshots.FromMatches([match]));

        ClearSlotAssignment.Execute(stage, stage.DrawsOf(), "S1", entryA, _clock, [match]).Should().BeTrue();

        stage.FindSlot("S1")!.EntryId.Should().BeNull();
        stage.FindSlot("S2")!.EntryId.Should().Be(entryB);
        match.HomeEntryId.Should().BeNull();
        match.AwayEntryId.Should().Be(entryB);
        match.ParticipantsResolved.Should().BeFalse();
    }

    [Fact]
    public void Assign_with_current_expected_mutates()
    {
        var (_, stage, entryId, other) = SeedCupWithTwoEntries();

        AssignEntryToSlot.Execute(stage, stage.DrawsOf(), "S1", entryId, null, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock).Should().BeTrue();
        AssignEntryToSlot.Execute(stage, stage.DrawsOf(), "S1", other, entryId, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock).Should().BeTrue();

        stage.FindSlot("S1")!.EntryId.Should().Be(other);
    }

    [Fact]
    public void Assign_with_stale_expected_refuses_and_keeps_occupant()
    {
        var (_, stage, entryId, other) = SeedCupWithTwoEntries();
        AssignEntryToSlot.Execute(stage, stage.DrawsOf(), "S1", entryId, null, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock);

        var act = () => AssignEntryToSlot.Execute(stage, stage.DrawsOf(), "S1", other, null, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SlotAssignmentStale);
        stage.FindSlot("S1")!.EntryId.Should().Be(entryId);
    }

    [Fact]
    public void Assign_null_expected_on_occupied_slot_is_stale()
    {
        var (stage, entryId) = SeedCupWithPopulation();
        AssignEntryToSlot.Execute(stage, stage.DrawsOf(), "S1", entryId, null, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock);

        var act = () => AssignEntryToSlot.Execute(stage, stage.DrawsOf(), "S1", entryId, null, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SlotAssignmentStale);
        stage.FindSlot("S1")!.EntryId.Should().Be(entryId);
    }

    [Fact]
    public void Assign_same_occupant_is_noop()
    {
        var (stage, entryId) = SeedCupWithPopulation();
        AssignEntryToSlot.Execute(stage, stage.DrawsOf(), "S1", entryId, null, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock);

        AssignEntryToSlot.Execute(stage, stage.DrawsOf(), "S1", entryId, entryId, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock).Should().BeFalse();

        stage.DirectAssignments.Should().ContainSingle();
        stage.FindSlot("S1")!.EntryId.Should().Be(entryId);
    }

    [Fact]
    public void Clear_free_slot_with_null_expected_is_noop()
    {
        var (stage, _) = SeedCupWithPopulation();

        ClearSlotAssignment.Execute(stage, stage.DrawsOf(), "S1", null, _clock).Should().BeFalse();

        stage.FindSlot("S1")!.EntryId.Should().BeNull();
        stage.DirectAssignments.Should().BeEmpty();
    }

    [Fact]
    public void Stale_expected_on_applied_draw_slot_is_refused_before_the_draw_gate()
    {
        var (stage, protectedSlot, occupant, other) = SeedAppliedDrawSlot();

        var assign = () => AssignEntryToSlot.Execute(stage, stage.DrawsOf(), protectedSlot, other, null, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock);
        var clear = () => ClearSlotAssignment.Execute(stage, stage.DrawsOf(), protectedSlot, null, _clock);

        assign.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SlotAssignmentStale);
        clear.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SlotAssignmentStale);
        stage.FindSlot(protectedSlot)!.EntryId.Should().Be(occupant);
    }

    private (Stage Stage, EntryId EntryId) SeedCupWithPopulation()
    {
        var competition = CreateCompetition.Execute("Cup-Manual", _clock);
        var stage = AddCompetitionStage.Execute(
            competition,
            StructureIntent.Cup(2, "KO"),
            _clock);
        var entry = competition.AddEntry(TeamId.New(), "Team A", _clock);
        ReplaceStageAffectationAuthoring.Execute(stage, stage.DrawsOf(), competition, [entry.Id], _clock, [stage]);
        return (stage, entry.Id);
    }

    private (Competition Competition, Stage Stage, EntryId First, EntryId Second) SeedCupWithTwoEntries()
    {
        var competition = CreateCompetition.Execute("Cup-Manual-2", _clock);
        var stage = AddCompetitionStage.Execute(
            competition,
            StructureIntent.Cup(2, "KO"),
            _clock);
        var first = competition.AddEntry(TeamId.New(), "Team A", _clock);
        var second = competition.AddEntry(TeamId.New(), "Team B", _clock);
        ReplaceStageAffectationAuthoring.Execute(
            stage,
            stage.DrawsOf(),
            competition,
            [first.Id, second.Id],
            _clock,
            [stage]);
        return (competition, stage, first.Id, second.Id);
    }

    private void StartCupFromOccupiedSlots(Competition competition, Stage stage)
    {
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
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
        StartStage.ExecuteForLoadedMatches(stage, _clock, materialized.CreatedMatches);
    }

    private (Stage Stage, string ProtectedSlot, EntryId Occupant, EntryId Other) SeedAppliedDrawSlot()
    {
        var competition = CreateCompetition.Execute("Cup-Stale-Gate", _clock);
        for (var i = 0; i < 4; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(4), _clock, [], TestStageDraws.Empty).Stage;
        var entryIds = competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ReplaceAffectationAuthoring(entryIds, _clock);
        ReplaceStageDrawRules.Execute(stage, stage.DrawsOf(), new DrawRules(DrawMode.Random), _clock);
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Slot),
            [stage]);
        var slotTargets = stage.Slots.Select(slot => slot.SlotKey).ToArray();
        GenerateDrawResolution.Execute(stage, stage.DrawsOf(), draw.Id, _clock, [stage], slotTargets).IsResolved.Should().BeTrue();
        PublishDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        var protectedSlot = draw.Resolution.SlotResults[0].SlotKey;
        var occupant = draw.Resolution.SlotResults[0].EntryId;
        var other = entryIds.First(id => !id.Equals(occupant));
        return (stage, protectedSlot, occupant, other);
    }

    private (Stage Stage, EntryId EntryA, EntryId EntryB, Match Match) SeedMaterializedCupPair()
    {
        var competition = CreateCompetition.Execute("Cup-F1", _clock);
        var stage = AddCompetitionStage.Execute(
            competition,
            StructureIntent.Cup(4, "KO"),
            _clock);
        var entryA = competition.AddEntry(TeamId.New(), "Team A", _clock);
        var entryB = competition.AddEntry(TeamId.New(), "Team B", _clock);
        var entryC = competition.AddEntry(TeamId.New(), "Team C", _clock);
        ReplaceStageAffectationAuthoring.Execute(
            stage,
            stage.DrawsOf(),
            competition,
            [entryA.Id, entryB.Id, entryC.Id],
            _clock,
            [stage]);

        stage.SeedEntryRoundBracketPairs();
        var round = stage.AddRound("Tour", _clock);
        stage.ApplyResolvedEntry("S1", entryA.Id, _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("S2", entryB.Id, _clock, ResolutionProvenance.NonVerifiee());

        var fixture = stage.AddFixture(round.Id, _clock, "S1", "S2", "P1");
        var match = Match.Create(competition.Id, stage.Id, entryA.Id, entryB.Id, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);

        return (stage, entryA.Id, entryB.Id, match);
    }
}
