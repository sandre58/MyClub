// -----------------------------------------------------------------------
// <copyright file="StageReleaseDeletedEntryPlacesTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class StageReleaseDeletedEntryPlacesTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero));
    private readonly CompetitionId _competitionId = CompetitionId.New();

    [Fact]
    public void ReleasePlacesHeldByDeletedEntry_clears_direct_assignment_slot_and_provenance()
    {
        var stage = CreateCupWithSlots("S1", "S2");
        var occupant = EntryId.New();
        var other = EntryId.New();
        stage.ReplaceManualEntries([occupant, other], _clock);
        stage.AssignEntryToSlot("S1", occupant, CompetitionStructureFixture.For(stage, stage), _clock);
        stage.AssignEntryToSlot("S2", other, CompetitionStructureFixture.For(stage, stage), _clock);

        stage.ReleasePlacesHeldByDeletedEntry(occupant, _clock);

        stage.FindSlot("S1")!.EntryId.Should().BeNull();
        stage.FindSlot("S1")!.ResolutionProvenance.Should().BeNull();
        stage.DirectAssignments.Should().ContainSingle().Which.EntryId.Should().Be(other);
        stage.FindSlot("S2")!.EntryId.Should().Be(other);
    }

    [Fact]
    public void ReleasePlacesHeldByDeletedEntry_clears_draw_occupant_without_direct_assignment()
    {
        var stage = CreateCupWithSlots("S1", "S2");
        var occupant = EntryId.New();
        var other = EntryId.New();
        var drawId = DrawId.New();
        stage.ApplyResolvedEntry("S1", occupant, _clock, ResolutionProvenance.Draw(drawId, "S1", occupant));
        stage.ApplyResolvedEntry("S2", other, _clock, ResolutionProvenance.Draw(drawId, "S2", other));

        stage.ReleasePlacesHeldByDeletedEntry(occupant, _clock);

        stage.FindSlot("S1")!.EntryId.Should().BeNull();
        stage.FindSlot("S1")!.ResolutionProvenance.Should().BeNull();
        stage.DirectAssignments.Should().BeEmpty();
        stage.FindSlot("S2")!.EntryId.Should().Be(other);
        stage.FindSlot("S2")!.ResolutionProvenance.Should().NotBeNull();
    }

    [Fact]
    public void ReleasePlacesHeldByDeletedEntry_clears_later_cup_round_slot()
    {
        var stage = CreateTwoRoundKnockout();
        var occupant = EntryId.New();
        var other = EntryId.New();
        stage.ApplyResolvedEntry("QF-A", other, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF-A", occupant, _clock, ResolutionProvenance.Unverified());

        stage.ReleasePlacesHeldByDeletedEntry(occupant, _clock);

        stage.FindSlot("SF-A")!.EntryId.Should().BeNull();
        stage.FindSlot("SF-A")!.ResolutionProvenance.Should().BeNull();
        stage.FindSlot("QF-A")!.EntryId.Should().Be(other);
        stage.Slots.Should().HaveCount(4);
    }

    [Fact]
    public void ReleasePlacesHeldByDeletedEntry_removes_recorded_swiss_bye()
    {
        var stage = Stage.Create(_competitionId, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, 5));
        var bye = EntryId.New();
        stage.RecordSwissBye(1, bye);

        stage.ReleasePlacesHeldByDeletedEntry(bye, _clock);

        stage.SwissByeHistory.Should().BeEmpty();
    }

    [Fact]
    public void ReleasePlacesHeldByDeletedEntry_leaves_other_occupants_and_empty_slots()
    {
        var stage = CreateCupWithSlots("S1", "S2", "S3", "S4");
        var occupant = EntryId.New();
        var other = EntryId.New();
        stage.ApplyResolvedEntry("S1", occupant, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("S2", other, _clock, ResolutionProvenance.Unverified());

        stage.ReleasePlacesHeldByDeletedEntry(occupant, _clock);
        stage.ReleasePlacesHeldByDeletedEntry(EntryId.New(), _clock);

        stage.FindSlot("S1")!.EntryId.Should().BeNull();
        stage.FindSlot("S2")!.EntryId.Should().Be(other);
        stage.FindSlot("S3")!.EntryId.Should().BeNull();
        stage.FindSlot("S4")!.EntryId.Should().BeNull();
        stage.Slots.Should().HaveCount(4);
    }

    [Fact]
    public void RemoveCompositionEntryIfPresent_leaves_the_slot_occupied()
    {
        var stage = CreateCupWithSlots("S1", "S2");
        var occupant = EntryId.New();
        var other = EntryId.New();
        stage.ReplaceManualEntries([occupant, other], _clock);
        stage.AssignEntryToSlot("S1", occupant, CompetitionStructureFixture.For(stage, stage), _clock);
        stage.AssignEntryToSlot("S2", other, CompetitionStructureFixture.For(stage, stage), _clock);

        stage.RemoveCompositionEntryIfPresent(occupant, _clock);

        stage.CompositionEntries.Should().NotContain(entry => entry.EntryId.Equals(occupant));
        stage.FindSlot("S1")!.EntryId.Should().Be(occupant);
        stage.DirectAssignments.Should().Contain(assignment => assignment.EntryId.Equals(occupant));
    }

    private Stage CreateCupWithSlots(params string[] slotKeys)
    {
        var stage = Stage.Create(_competitionId, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        stage.AddRound("Tour 1", _clock);
        foreach (var slotKey in slotKeys)
        {
            stage.AddSlot(slotKey);
        }

        stage.SeedEntryRoundBracketPairs();
        return stage;
    }

    private Stage CreateTwoRoundKnockout()
    {
        var stage = Stage.Create(_competitionId, new StageName("KO"), SampleRegulations.Standard(), _clock);
        stage.AddRound("QF", null, _clock);
        stage.AddRound("SF", null, _clock);
        stage.AddSlot("QF-A");
        stage.AddSlot("QF-B");
        stage.AddSlot("SF-A");
        stage.AddSlot("SF-B");
        stage.ReplaceBracketPairs(
        [
            new BracketPair("Q1", "QF-A", "QF-B"),
            new BracketPair("S1", "SF-A", "SF-B", 2)
        ]);
        return stage;
    }
}
