// -----------------------------------------------------------------------
// <copyright file="StageCrossPhaseGuardTests.cs" company="Stéphane ANDRE">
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

public sealed class StageCrossPhaseGuardTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 29, 23, 0, 0, TimeSpan.Zero));

    [Fact]
    public void RemoveSlot_reports_inbound_reference_when_peer_in_context()
    {
        var competitionId = CompetitionId.New();
        var source = CreateSingleRoundCup(competitionId);
        var downstream = CreateSingleRoundCup(competitionId);
        downstream.AddSlot("SF1-A");
        source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [source, downstream]);

        var act = () => downstream.RemoveSlot("SF1-A", [source, downstream]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotReferenced);
    }

    [Fact]
    public void AssignEntryToSlot_blocks_when_inbound_progression_feeds_slot()
    {
        var competitionId = CompetitionId.New();
        var source = CreateSingleRoundCup(competitionId);
        var downstream = CreateSingleRoundCup(competitionId);
        downstream.AddSlot("SF1-A");
        source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [source, downstream]);
        var entry = EntryId.New();
        downstream.ReplaceAffectationAuthoring([entry], _clock);

        var act = () => downstream.AssignEntryToSlot("SF1-A", entry, [source, downstream]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotFeedConflict);
    }

    [Fact]
    public void ReplaceProgressionRules_rejects_missing_destination_stage_in_context()
    {
        var source = CreateSingleRoundCup(CompetitionId.New());
        var missing = StageId.New();
        source.AddSlot("SF1-A");

        var act = () => source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(missing, "SF1-A"))
            ]),
            _clock,
            [source]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DestinationStageNotFound);
    }

    [Fact]
    public void AssignEntryToSlot_throws_when_inbound_source_peer_missing_from_context()
    {
        var competitionId = CompetitionId.New();
        var source = CreateSingleRoundCup(competitionId);
        var downstream = CreateSingleRoundCup(competitionId);
        downstream.AddSlot("SF1-A");
        source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [source, downstream]);
        var entry = EntryId.New();
        downstream.ReplaceAffectationAuthoring([entry], _clock);

        var act = () => downstream.AssignEntryToSlot("SF1-A", entry, [downstream]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.CompetitionContextIncomplete);
    }

    [Fact]
    public void RemoveSlot_throws_when_inbound_source_peer_missing_from_context_after_registry_cleared()
    {
        var competitionId = CompetitionId.New();
        var source = CreateSingleRoundCup(competitionId);
        var downstream = CreateSingleRoundCup(competitionId);
        downstream.AddSlot("SF1-A");
        source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [source, downstream]);
        downstream.ClearInboundProgressionRegistry();
        Stage.SyncInboundProgressionRegistries([source, downstream]);

        var act = () => downstream.RemoveSlot("SF1-A", [downstream]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.CompetitionContextIncomplete);
    }

    [Fact]
    public void RemoveSlot_throws_when_inbound_source_peer_missing_from_context()
    {
        var competitionId = CompetitionId.New();
        var source = CreateSingleRoundCup(competitionId);
        var downstream = CreateSingleRoundCup(competitionId);
        downstream.AddSlot("SF1-A");
        source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [source, downstream]);

        var act = () => downstream.RemoveSlot("SF1-A", [downstream]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.CompetitionContextIncomplete);
    }

    [Fact]
    public void ReplaceProgressionRules_rejects_missing_destination_slot_in_context()
    {
        var source = CreateSingleRoundCup(CompetitionId.New());
        var downstream = CreateSingleRoundCup(source.CompetitionId);

        var act = () => source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [source, downstream]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotNotFound);
    }

    private Stage CreateSingleRoundCup(CompetitionId competitionId)
    {
        var stage = Stage.Create(competitionId, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        var round = stage.AddRound("QF", _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        stage.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");
        return stage;
    }
}
