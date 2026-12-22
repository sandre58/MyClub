// -----------------------------------------------------------------------
// <copyright file="StageSlotOccupancyTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class StageSlotOccupancyTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void ApplyResolvedEntry_refuses_duplicate_occupant_on_one_round_cup()
    {
        var stage = CreateOneRoundCup("S1", "S2");
        var entry = EntryId.New();
        stage.ApplyResolvedEntry("S1", entry, _clock, ResolutionProvenance.NonVerifiee());

        var act = () => stage.ApplyResolvedEntry("S2", entry, _clock, ResolutionProvenance.NonVerifiee());

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DuplicateEntry);
        stage.FindSlot("S1")!.EntryId.Should().Be(entry);
        stage.FindSlot("S2")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void ReplaceSlotOccupantKeepingPosition_allows_an_entry_that_occupies_another_cup_tree_round()
    {
        var stage = CreateMultiRoundCup();
        var entryOnFirstRound = EntryId.New();
        var laterRoundOccupant = EntryId.New();
        stage.ApplyResolvedEntry("S1", entryOnFirstRound, _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("T2-S1", laterRoundOccupant, _clock, ResolutionProvenance.NonVerifiee());

        stage.ReplaceSlotOccupantKeepingPosition(
            "T2-S1",
            entryOnFirstRound,
            _clock,
            ResolutionProvenance.NonVerifiee());

        stage.FindSlot("S1")!.EntryId.Should().Be(entryOnFirstRound);
        stage.FindSlot("T2-S1")!.EntryId.Should().Be(entryOnFirstRound);
    }

    [Fact]
    public void ReplaceSlotOccupantKeepingPosition_refuses_an_entry_already_on_the_same_cup_tree_round()
    {
        var stage = CreateMultiRoundCup();
        var first = EntryId.New();
        var second = EntryId.New();
        stage.ApplyResolvedEntry("S1", first, _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("S2", second, _clock, ResolutionProvenance.NonVerifiee());

        var act = () => stage.ReplaceSlotOccupantKeepingPosition(
            "S2",
            first,
            _clock,
            ResolutionProvenance.NonVerifiee());

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DuplicateEntry);
        stage.FindSlot("S1")!.EntryId.Should().Be(first);
        stage.FindSlot("S2")!.EntryId.Should().Be(second);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Manual_slot_assignment_stays_open_when_the_qualification_source_is_completed(bool swiss)
    {
        var destination = swiss ? CreateSwiss() : CreateOneRoundCup("S1", "S2");
        if (!swiss)
        {
            destination.SeedEntryRoundBracketPairs();
        }

        var entry = EntryId.New();
        destination.ReplaceAffectationAuthoring([entry], _clock);
        var source = FeedByQualification(destination, "S1");
        CompleteSource(source, [destination, source]);
        var feeds = CompetitionStructureFixture.For(destination, [destination, source]);

        destination.EvaluateSlotAssign("S1", entry, feeds).Should().BeNull();
        destination.AssignEntryToSlot("S1", entry, feeds, _clock);

        destination.FindSlot("S1")!.EntryId.Should().Be(entry);
    }

    private Stage CreateOneRoundCup(params string[] slotKeys)
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        foreach (var key in slotKeys)
        {
            stage.AddSlot(key);
        }

        return stage;
    }

    private Stage CreateMultiRoundCup()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        CompetitionStructureFixture.MaterializeCupTree(stage, CupShape.Create(2, 2, false), _clock, [stage]);
        return stage;
    }

    private Stage CreateSwiss()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, 4));
        return stage;
    }

    private Stage FeedByQualification(Stage destination, string slotKey)
    {
        var source = Stage.Create(
            destination.CompetitionId,
            new StageName("Groups"),
            SampleRegulations.Standard(),
            _clock);
        var group = source.AddGroup("A", _clock);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Top, 1),
                    PathDestination.ForSlot(destination.Id, slotKey))
            ]),
            _clock);
        return source;
    }

    private void CompleteSource(Stage source, IReadOnlyList<Stage> competitionStages)
    {
        source.AddMatchday(1, _clock);
        source.Prepare(_clock);
        source.Start(_clock, []);
        source.Complete(_clock);
        source.Status.Should().Be(StageStatus.Completed);
        _ = competitionStages;
    }
}
