// -----------------------------------------------------------------------
// <copyright file="InboundFeedsTests.cs" company="Stéphane ANDRE">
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

public sealed class InboundFeedsTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 22, 8, 0, 0, TimeSpan.Zero));

    [Fact]
    public void AssignEntryToSlot_throws_when_inbound_feeds_target_another_stage()
    {
        var stage = CreateCup();
        stage.AddSlot("S1");
        var other = CreateCup();
        other.AddSlot("S1");
        var entry = EntryId.New();
        stage.ReplaceAffectationAuthoring([entry], _clock);

        var act = () => stage.AssignEntryToSlot("S1", entry, CompetitionStructureFixture.For(other, [other]), _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.CompetitionContextIncomplete);
        stage.FindSlot("S1")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void RemoveSlot_throws_when_inbound_feeds_target_another_stage()
    {
        var stage = CreateCup();
        stage.AddSlot("S1");
        var other = CreateCup();
        other.AddSlot("S1");

        var act = () => stage.RemoveSlot("S1", CompetitionStructureFixture.For(other, [other]));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.CompetitionContextIncomplete);
        stage.FindSlot("S1").Should().NotBeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AssignEntryToSlot_refuses_inbound_qualification_when_source_is_not_completed(
        bool swiss)
    {
        var destination = swiss ? CreateSwiss() : CreateCupWithSlots();
        var entry = EntryId.New();
        destination.ReplaceAffectationAuthoring([entry], _clock);
        var source = FeedByQualification(destination, "S1");

        var act = () => destination.AssignEntryToSlot(
            "S1",
            entry,
            CompetitionStructureFixture.For(destination, [destination, source]),
            _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotFeedConflict);
        destination.FindSlot("S1")!.EntryId.Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AssignEntryToSlot_allows_inbound_qualification_when_source_is_completed(
        bool swiss)
    {
        var destination = swiss ? CreateSwiss() : CreateCupWithSlots();
        var entry = EntryId.New();
        destination.ReplaceAffectationAuthoring([entry], _clock);
        var source = FeedByQualification(destination, "S1");
        CompleteRunningSource(source, [destination, source]);

        destination.AssignEntryToSlot(
            "S1",
            entry,
            CompetitionStructureFixture.For(destination, [destination, source]),
            _clock);

        destination.FindSlot("S1")!.EntryId.Should().Be(entry);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AssignEntryToSlot_refuses_inbound_progression_even_when_source_is_completed(
        bool swiss)
    {
        var destination = swiss ? CreateSwiss() : CreateCupWithSlots();
        var entry = EntryId.New();
        destination.ReplaceAffectationAuthoring([entry], _clock);
        var source = FeedByProgression(destination, "S1");
        CompleteRunningSource(source, [destination, source]);

        var act = () => destination.AssignEntryToSlot(
            "S1",
            entry,
            CompetitionStructureFixture.For(destination, [destination, source]),
            _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotFeedConflict);
        destination.FindSlot("S1")!.EntryId.Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemoveSlot_refuses_when_inbound_progression_feeds_the_slot(bool swiss)
    {
        var destination = swiss ? CreateSwiss() : CreateCupWithSlots();
        var source = FeedByProgression(destination, "S1");

        var act = () => destination.RemoveSlot(
            "S1",
            CompetitionStructureFixture.For(destination, [destination, source]));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotReferenced);
        destination.FindSlot("S1").Should().NotBeNull();
    }

    private Stage CreateCup() =>
        Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);

    private Stage CreateCupWithSlots()
    {
        var stage = CreateCup();
        stage.AddSlot("S1");
        stage.AddSlot("S2");
        stage.SeedEntryRoundBracketPairs();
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

    private Stage FeedByProgression(Stage destination, string slotKey)
    {
        var source = Stage.Create(
            destination.CompetitionId,
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        source.AddSlot("A");
        source.AddSlot("B");
        source.AddRound("Final", _clock);
        source.SeedEntryRoundBracketPairs();
        var pair = source.BracketPairs.Single();
        CompetitionStructureFixture.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    pair.PairKey,
                    ProgressionOutcome.Winner,
                    PathDestination.ForSlot(destination.Id, slotKey))
            ]),
            _clock,
            [source, destination]);
        return source;
    }

    private void CompleteRunningSource(Stage source, IReadOnlyList<Stage> competitionStages)
    {
        if (source.Groups.Count > 0)
        {
            source.AddMatchday(1, _clock);
        }
        else if (source.BracketPairs.Count > 0)
        {
            var entryA = EntryId.New();
            var entryB = EntryId.New();
            source.ReplaceAffectationAuthoring([entryA, entryB], _clock);
            var feeds = CompetitionStructureFixture.For(source, competitionStages);
            source.AssignEntryToSlot("A", entryA, feeds, _clock);
            source.AssignEntryToSlot("B", entryB, feeds, _clock);
        }

        source.Prepare(_clock);
        source.Start(_clock, []);
        source.Complete(_clock);
        source.Status.Should().Be(StageStatus.Completed);
    }
}
