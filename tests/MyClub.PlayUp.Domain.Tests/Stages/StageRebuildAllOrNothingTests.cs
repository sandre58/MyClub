// -----------------------------------------------------------------------
// <copyright file="StageRebuildAllOrNothingTests.cs" company="Stéphane ANDRE">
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

public sealed class StageRebuildAllOrNothingTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void MaterializeCupTree_refusal_leaves_in_memory_topology_unchanged_when_slot_is_still_referenced_by_fixture()
    {
        var stage = CreateCup();
        var round = stage.AddRound("QF", _clock);
        stage.AddSlot("Legacy-A");
        stage.AddSlot("Legacy-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "Legacy-A", "Legacy-B")]);
        stage.AddFixture(round.Id, _clock, "Legacy-A", "Legacy-B", "P1");
        var before = StageStructuralFingerprint.Capture(stage);

        var act = () => stage.MaterializeCupTree(CupShape.Create(4, 2, false), _clock, [stage]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotReferenced);
        StageStructuralFingerprint.Capture(stage).Should().BeEquivalentTo(before);
    }

    [Fact]
    public void MaterializeCupTree_refusal_leaves_aggregate_unchanged_when_inbound_context_is_incomplete()
    {
        var competitionId = CompetitionId.New();
        var source = CreateSingleRoundCup(competitionId);
        var downstream = CreateCup(competitionId);
        downstream.MaterializeCupTree(CupShape.Create(4, 2, false), _clock, [source, downstream]);
        source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, "S1"))
            ]),
            _clock,
            [source, downstream]);
        downstream.ClearInboundProgressionRegistry();
        Stage.SyncInboundProgressionRegistries([source, downstream]);
        var before = StageStructuralFingerprint.Capture(downstream);
        var sourceBefore = StageStructuralFingerprint.Capture(source);

        var act = () => downstream.MaterializeCupTree(CupShape.Create(4, 3, false), _clock, [downstream]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.CompetitionContextIncomplete);
        StageStructuralFingerprint.Capture(downstream).Should().BeEquivalentTo(before);
        StageStructuralFingerprint.Capture(source).Should().BeEquivalentTo(sourceBefore);
    }

    [Fact]
    public void InstallSwissEntryRound_refusal_leaves_swiss_topology_unchanged_on_occupant_mismatch()
    {
        var stage = CreateSwiss();
        var incumbent = EntryId.New();
        stage.InstallSwissEntryRound(2, new Dictionary<string, EntryId> { ["S1"] = incumbent }, null);
        var before = StageStructuralFingerprint.Capture(stage);

        var act = () => stage.InstallSwissEntryRound(
            2,
            new Dictionary<string, EntryId> { ["S1"] = EntryId.New() },
            null);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotFeedConflict);
        StageStructuralFingerprint.Capture(stage).Should().BeEquivalentTo(before);
    }

    [Fact]
    public void InstallSwissEntryRound_refusal_leaves_topology_unchanged_when_team_count_is_invalid()
    {
        var stage = CreateSwiss();
        stage.SetSwissSettings(new SwissSettings(3, 4));
        var before = StageStructuralFingerprint.Capture(stage);

        var act = () => stage.InstallSwissEntryRound(257, null, null);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SwissSettingsInvalid);
        StageStructuralFingerprint.Capture(stage).Should().BeEquivalentTo(before);
    }

    [Fact]
    public void ReplaceCupTreeShape_refusal_leaves_topology_unchanged_when_preserved_assignment_targets_unknown_entry()
    {
        var stage = CreateCup();
        stage.MaterializeCupTree(CupShape.Create(4, 2, false), _clock, [stage]);
        var entry = EntryId.New();
        stage.ReplaceAffectationAuthoring([entry], _clock);
        stage.AssignEntryToSlot("S1", entry, [stage]);
        stage.ReplaceAffectationAuthoring([], _clock);
        var before = StageStructuralFingerprint.Capture(stage);

        var act = () => stage.ReplaceCupTreeShape(CupShape.Create(4, 3, false), _clock, [stage]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.EntryNotInPopulation);
        StageStructuralFingerprint.Capture(stage).Should().BeEquivalentTo(before);
    }

    private Stage CreateCup(CompetitionId? competitionId = null) =>
        Stage.Create(
            competitionId ?? CompetitionId.New(),
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);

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

    private Stage CreateSwiss()
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Swiss"),
            SampleRegulations.Standard(),
            _clock);
        stage.SetSwissSettings(new SwissSettings(3));
        return stage;
    }

    private sealed record StageStructuralFingerprint(
        CupShape? CupShape,
        SwissSettings? SwissSettings,
        int[] RoundNumbers,
        string[] PairKeys,
        (string SlotKey, EntryId? EntryId)[] Slots,
        DirectAssignment[] DirectAssignments)
    {
        public static StageStructuralFingerprint Capture(Stage stage) =>
            new(
                stage.CupShape,
                stage.SwissSettings,
                stage.Rounds.Select(round => round.CupTreeRoundNumber ?? 0).ToArray(),
                stage.BracketPairs.Select(pair => pair.PairKey).ToArray(),
                stage.Slots.Select(slot => (slot.SlotKey, slot.EntryId)).ToArray(),
                stage.DirectAssignments.ToArray());
    }
}
