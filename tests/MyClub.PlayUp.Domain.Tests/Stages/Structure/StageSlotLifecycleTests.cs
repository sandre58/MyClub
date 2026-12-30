// -----------------------------------------------------------------------
// <copyright file="StageSlotLifecycleTests.cs" company="Stéphane ANDRE">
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

public sealed class StageSlotLifecycleTests
{
    [Fact]
    public void Prepare_rejects_a_stored_progression_to_a_missing_slot_of_the_same_stage()
    {
        var stage = CreateStageProgressingToItself(id => new PathDestination(id, "MISSING"));

        var act = () => stage.Prepare(_clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotNotFound);
    }

    [Fact]
    public void Prepare_accepts_a_stored_progression_to_an_existing_slot_of_the_same_stage()
    {
        var stage = CreateStageProgressingToItself(id => new PathDestination(id, "QF1-A"));

        var act = () => stage.Prepare(_clock);

        act.Should().NotThrow();
    }

    [Fact]
    public void Prepare_rejects_a_stored_progression_to_a_missing_group_of_the_same_stage()
    {
        var stage = CreateStageProgressingToItself(id => PathDestination.ForGroup(id, GroupId.New()));

        var act = () => stage.Prepare(_clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.GroupNotFound);
    }

    [Fact]
    public void Start_rejects_a_fixture_with_a_single_team()
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        var round = stage.AddRound("QF", _clock);
        stage.AddSlot("QF1-A");
        stage.AddSlot("QF1-B");
        stage.AddFixture(round.Id, _clock, "QF1-A", "QF1-B");
        var a = EntryId.New();
        stage.ReplaceManualEntries([a], _clock);
        stage.AssignEntryToSlot("QF1-A", a, CompetitionStructureFixture.For(stage, stage), _clock);
        stage.Prepare(_clock);

        var act = () => stage.Start(_clock, []);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.NotReady);
    }

    // ReplaceProgressionRules refuses a destination on the source stage; only stored regulation can carry one.
    private Stage CreateStageProgressingToItself(Func<StageId, PathDestination> destination)
    {
        var id = StageId.New();
        var regulation = StageRegulation.MaterializeFrom(SampleRegulations.Standard())
            .WithProgressionRules(
                new ProgressionRules([new ProgressionPath("P1", ProgressionOutcome.Winner, destination(id))]));
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), regulation, id, _clock);
        var round = stage.AddRound("QF", _clock);
        stage.AddSlot("QF1-A");
        stage.AddSlot("QF1-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "QF1-A", "QF1-B")]);
        stage.AddFixture(round.Id, _clock, "QF1-A", "QF1-B", "P1");
        return stage;
    }

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 9, 18, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Prepare_allows_slot_with_progression_feed_and_null_entry()
    {
        var competitionId = CompetitionId.New();
        var stage = CreatePositionalKnockout(competitionId);
        var downstream = Stage.Create(competitionId, new StageName("SF"), SampleRegulations.Standard(), _clock);
        var qf = stage.Rounds[0];
        stage.AddFixture(qf.Id, _clock, "QF1-A", "QF1-B", "P1");
        downstream.AddRound("SF", _clock);
        downstream.AddSlot("SF1-A");
        CompetitionStructureFixture.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [stage, downstream]);

        stage.Prepare(_clock);

        stage.Status.Should().Be(StageStatus.Ready);
        downstream.FindSlot("SF1-A")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Prepare_allows_slot_without_local_feed_visibility_gap()
    {
        var stage = CreatePositionalKnockout();
        stage.AddFixture(stage.Rounds[0].Id, _clock, "QF1-A", "QF1-B", "P1");

        var act = () => stage.Prepare(_clock);

        act.Should().NotThrow();
        stage.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void Start_positional_requires_playable_fixture_in_initial_round()
    {
        var stage = CreatePositionalKnockout();
        stage.AddFixture(stage.Rounds[0].Id, _clock, "QF1-A", "QF1-B", "P1");
        stage.Prepare(_clock);

        var act = () => stage.Start(_clock, []);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.NotReady);
    }

    [Fact]
    public void Start_positional_succeeds_when_initial_round_fixture_resolved()
    {
        var stage = CreatePositionalKnockout();
        stage.AddFixture(stage.Rounds[0].Id, _clock, "QF1-A", "QF1-B", "P1");
        var a = EntryId.New();
        var b = EntryId.New();
        stage.ReplaceManualEntries([a, b], _clock);
        stage.AssignEntryToSlot("QF1-A", a, CompetitionStructureFixture.For(stage, stage), _clock);
        stage.AssignEntryToSlot("QF1-B", b, CompetitionStructureFixture.For(stage, stage), _clock);
        stage.Prepare(_clock);

        stage.Start(_clock, []);

        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void Start_rejects_when_only_later_round_is_resolved()
    {
        var stage = CreatePositionalKnockout();
        stage.AddFixture(stage.Rounds[0].Id, _clock, "QF1-A", "QF1-B", "P1");
        var sf = stage.AddRound("SF", _clock);
        stage.AddSlot("SF1-A");
        stage.AddSlot("SF1-B");
        stage.ReplaceBracketPairs(
        [
            new BracketPair("P1", "QF1-A", "QF1-B"),
            new BracketPair("P2", "SF1-A", "SF1-B")
        ]);
        stage.AddFixture(sf.Id, _clock, "SF1-A", "SF1-B", "P2");
        var a = EntryId.New();
        var b = EntryId.New();
        stage.ReplaceManualEntries([a, b], _clock);
        stage.AssignEntryToSlot("SF1-A", a, CompetitionStructureFixture.For(stage, stage), _clock);
        stage.AssignEntryToSlot("SF1-B", b, CompetitionStructureFixture.For(stage, stage), _clock);
        stage.Prepare(_clock);

        var act = () => stage.Start(_clock, []);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.NotReady);
    }

    [Fact]
    public void Cup_without_slot_keys_can_start_when_ready()
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        stage.AddRound("QF", _clock);
        stage.Prepare(_clock);

        stage.Start(_clock, []);

        stage.Status.Should().Be(StageStatus.Running);
    }

    private Stage CreatePositionalKnockout(CompetitionId? competitionId = null)
    {
        var stage = Stage.Create(
            competitionId ?? CompetitionId.New(),
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        stage.AddRound("QF", _clock);
        stage.AddSlot("QF1-A");
        stage.AddSlot("QF1-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "QF1-A", "QF1-B")]);
        return stage;
    }
}
