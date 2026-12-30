// -----------------------------------------------------------------------
// <copyright file="SlotDrawObsolescenceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// A published slot draw that hand placements made impossible to apply is obsolete.
/// </summary>
public sealed class SlotDrawObsolescenceTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 30, 11, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Drawn_team_placed_by_hand_in_another_slot_makes_the_draw_obsolete()
    {
        var fixture = Cup();
        var draw = PublishDrawOnFirstTwoSlots(fixture);
        fixture.Stage.Prepare(_clock);

        Place(fixture, 2, fixture.Entries[0]);

        var read = Read(fixture);
        read.IsObsoleteForConsumption.Should().BeTrue();
        read.Actions!.Apply.State.Should().Be(StageDrawActionState.Blocked);
        read.Actions!.Apply.BlockCode.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
        var apply = () => ApplyDraw.Execute(fixture.Stage, fixture.Stage.DrawsOf(), draw, _clock);
        apply.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
        AssertMaterializeBlocked(fixture);
    }

    [Fact]
    public void Draft_draw_citing_a_team_placed_elsewhere_refuses_publish_and_apply()
    {
        var fixture = Cup();
        RecordDrawOnFirstTwoSlots(fixture);

        Place(fixture, 2, fixture.Entries[0]);

        var action = Read(fixture).Actions!.PublishAndApply;
        action.State.Should().Be(StageDrawActionState.Blocked);
        action.BlockCode.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
    }

    [Fact]
    public void Drawn_slot_taken_by_another_team_makes_the_draw_obsolete()
    {
        var fixture = Cup();
        var draw = PublishDrawOnFirstTwoSlots(fixture);

        Place(fixture, 0, fixture.Entries[2]);
        fixture.Stage.Prepare(_clock);

        var read = Read(fixture);
        read.IsObsoleteForConsumption.Should().BeTrue();
        read.Actions!.Apply.BlockCode.Should().Be(ApplicationErrorCodes.DrawApplyFailure);
        var apply = () => ApplyDraw.Execute(fixture.Stage, fixture.Stage.DrawsOf(), draw, _clock);
        apply.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawApplyFailure);
        AssertMaterializeBlocked(fixture);
    }

    [Fact]
    public void Swiss_materialization_is_blocked_when_hand_placements_override_the_published_draw()
    {
        var competition = CreateCompetition.Execute("Swiss obsolete", _clock);
        var entries = AddTeams(competition);
        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, entries.Length), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        var fixture = Configure(competition, stage, entries);
        PublishDrawOnFirstTwoSlots(fixture);

        Place(fixture, 0, entries[2]);
        Place(fixture, 1, entries[1]);
        Place(fixture, 2, entries[0]);
        Place(fixture, 3, entries[3]);

        stage.Prepare(_clock);

        Read(fixture).IsObsoleteForConsumption.Should().BeTrue();
        var materialize = () => SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]);
        materialize.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
    }

    [Fact]
    public void Removing_the_hand_placement_makes_the_draw_applicable_again()
    {
        var fixture = Cup();
        var draw = PublishDrawOnFirstTwoSlots(fixture);
        Place(fixture, 2, fixture.Entries[0]);

        ClearSlotAssignment.Execute(
            fixture.Stage,
            fixture.Stage.DrawsOf(),
            fixture.Stage.Slots[2].SlotKey,
            fixture.Entries[0],
            _clock);

        var read = Read(fixture);
        read.IsObsoleteForConsumption.Should().BeFalse();
        read.Actions!.Apply.State.Should().Be(StageDrawActionState.Available);
        ApplyDraw.Execute(fixture.Stage, fixture.Stage.DrawsOf(), draw, _clock);
        fixture.Stage.FindSlot(fixture.Stage.Slots[0].SlotKey)!.EntryId.Should().Be(fixture.Entries[0]);
    }

    [Fact]
    public void Drawn_team_placed_by_hand_in_its_own_slot_does_not_make_the_draw_obsolete()
    {
        var fixture = Cup();
        PublishDrawOnFirstTwoSlots(fixture);

        Place(fixture, 0, fixture.Entries[0]);

        Read(fixture).IsObsoleteForConsumption.Should().BeFalse();
    }

    private static StageDrawDto Read(Fixture fixture) =>
        StageOverviewAssembler
            .Assemble(fixture.Stage, fixture.Stage.DrawsOf(), fixture.Competition, [fixture.Stage])
            .Draws!.Single();

    private Fixture Cup()
    {
        var competition = CreateCompetition.Execute("Cup obsolete", _clock);
        var entries = AddTeams(competition);
        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(4), _clock, [], TestStageDraws.Empty).Stage;
        return Configure(competition, stage, entries);
    }

    private Fixture Configure(Competition competition, Stage stage, EntryId[] entries)
    {
        ReplaceStageDrawRules.Execute(stage, stage.DrawsOf(), new DrawRules(DrawMode.Random), _clock);
        stage.ReplaceManualEntries(entries, _clock);
        return new Fixture(competition, stage, entries);
    }

    private EntryId[] AddTeams(Competition competition) =>
        [.. Enumerable.Range(0, 4).Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)];

    private DrawId RecordDrawOnFirstTwoSlots(Fixture fixture)
    {
        var stage = fixture.Stage;
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            DrawInputs.ForSlot([fixture.Entries[0], fixture.Entries[1]]),
            [stage]);
        stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots(
            [
                new SlotDrawPlacement(fixture.Entries[0], stage.Slots[0].SlotKey),
                new SlotDrawPlacement(fixture.Entries[1], stage.Slots[1].SlotKey)
            ]),
            _clock);
        return draw.Id;
    }

    private DrawId PublishDrawOnFirstTwoSlots(Fixture fixture)
    {
        var draw = RecordDrawOnFirstTwoSlots(fixture);
        PublishDraw.Execute(fixture.Stage, fixture.Stage.DrawsOf(), draw, _clock);
        return draw;
    }

    private void Place(Fixture fixture, int slotIndex, EntryId entry) =>
        AssignEntryToSlot.Execute(
            fixture.Stage,
            fixture.Stage.DrawsOf(),
            fixture.Stage.Slots[slotIndex].SlotKey,
            entry,
            null,
            fixture.Competition,
            [fixture.Stage],
            _clock);

    private void AssertMaterializeBlocked(Fixture fixture)
    {
        var materialize = () => MaterializeCupFromOccupiedSlots.Execute(
            fixture.Competition,
            fixture.Stage,
            fixture.Stage.DrawsOf(),
            null,
            [],
            _clock,
            [fixture.Stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        materialize.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
    }

    private sealed record Fixture(Competition Competition, Stage Stage, EntryId[] Entries);
}
