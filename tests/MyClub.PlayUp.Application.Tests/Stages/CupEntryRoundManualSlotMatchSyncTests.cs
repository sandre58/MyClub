// -----------------------------------------------------------------------
// <copyright file="CupEntryRoundManualSlotMatchSyncTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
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
/// PR1 — manual entry-round placement/clear propagates to deferred materialized matches (parity with draw).
/// </summary>
public sealed class CupEntryRoundManualSlotMatchSyncTests
{
    public enum CupShapeKind
    {
        BracketSize,
        TreeSingleRound,
        TreeMultiRoundEntry,
    }

    private static string[] DeferredPairSlotsForMatch(Stage stage, Match match)
    {
        foreach (var round in stage.Rounds)
        {
            foreach (var fixture in round.Fixtures)
            {
                if (fixture.Attachments.Any(a => a.MatchId.Equals(match.Id)))
                {
                    return [fixture.SlotAKey!, fixture.SlotBKey!];
                }
            }
        }

        throw new InvalidOperationException($"No fixture found for match '{match.Id}'.");
    }

    private static PartialMaterializeSeed BuildSeed(
        Stage stage,
        Match deferred,
        IReadOnlyList<Match> matches,
        IReadOnlyList<string> vacantSlots,
        IReadOnlyList<EntryId> vacantEntries) =>
        new(stage, deferred, matches, vacantSlots, vacantEntries);

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(CupShapeKind.BracketSize)]
    [InlineData(CupShapeKind.TreeSingleRound)]
    [InlineData(CupShapeKind.TreeMultiRoundEntry)]
    public void Assign_after_partial_materialize_fills_deferred_match(CupShapeKind shape)
    {
        var seed = SeedPartiallyMaterializedEntryRound(shape);
        var matches = seed.AllMatches;
        FillDeferredPairSlots(seed, matches);

        seed.DeferredMatch.ParticipantsResolved.Should().BeTrue();
        seed.DeferredMatch.HomeEntryId.Should().NotBeNull();
        seed.DeferredMatch.AwayEntryId.Should().NotBeNull();
    }

    [Theory]
    [InlineData(CupShapeKind.BracketSize)]
    [InlineData(CupShapeKind.TreeSingleRound)]
    [InlineData(CupShapeKind.TreeMultiRoundEntry)]
    public void Clear_after_assign_unresolves_match_side_without_deleting_match(CupShapeKind shape)
    {
        var seed = SeedPartiallyMaterializedEntryRound(shape);
        var matches = seed.AllMatches;
        FillDeferredPairSlots(seed, matches);

        var vacant = seed.DeferredPairSlotKeys[0];
        var entry = seed.DeferredPairEntries[0];
        ClearSlotAssignment.Execute(seed.Stage, vacant, entry, _clock, matches).Should().BeTrue();

        seed.Stage.FindSlot(vacant)!.EntryId.Should().BeNull();
        seed.DeferredMatch.ParticipantsResolved.Should().BeFalse();
        matches.Should().Contain(m => m.Id.Equals(seed.DeferredMatch.Id));
    }

    [Fact]
    public void Clear_between_preview_and_confirm_invalidates_cascade_version_token()
    {
        var seed = SeedPartiallyMaterializedEntryRound(CupShapeKind.BracketSize);
        var matches = seed.AllMatches;
        var vacant = seed.DeferredPairSlotKeys[0];
        var entry = seed.DeferredPairEntries[0];
        AssignEntryToSlot.Execute(seed.Stage, vacant, entry, null, [seed.Stage], _clock, matches);

        var token = CascadeReplaceVersion.Compute([seed.Stage], matches);
        ClearSlotAssignment.Execute(seed.Stage, vacant, entry, _clock, matches).Should().BeTrue();

        CascadeReplaceVersion.Compute([seed.Stage], matches).Should().NotBe(token);
    }

    [Fact]
    public void Clear_refuses_when_match_is_live()
    {
        var (stage, entryA, _, match) = SeedMaterializedCupPairWithDirectAssignment();
        match.Start(_clock);

        var act = () => ClearSlotAssignment.Execute(stage, "S1", entryA, _clock, [match]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.ParticipantImmutable);
        stage.FindSlot("S1")!.EntryId.Should().Be(entryA);
    }

    [Fact]
    public void Clear_refuses_when_match_is_cancelled()
    {
        var (stage, entryA, _, match) = SeedMaterializedCupPairWithDirectAssignment();
        match.Cancel(_clock);

        var act = () => ClearSlotAssignment.Execute(stage, "S1", entryA, _clock, [match]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseBlockedByCancelledMatch);
    }

    [Fact]
    public void Assign_refuses_slot_beyond_entry_round_on_cup_tree()
    {
        var seed = SeedPartiallyMaterializedEntryRound(CupShapeKind.TreeMultiRoundEntry);
        var roundTwoSlot = seed.Stage.BracketPairs.First(p => p.RoundNumber > 1).SlotAKey;
        var entry = seed.DeferredPairEntries[0];
        var act = () => AssignEntryToSlot.Execute(
            seed.Stage,
            roundTwoSlot,
            entry,
            null,
            [seed.Stage],
            _clock,
            seed.AllMatches);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    private sealed record PartialMaterializeSeed(
        Stage Stage,
        Match DeferredMatch,
        IReadOnlyList<Match> AllMatches,
        IReadOnlyList<string> DeferredPairSlotKeys,
        IReadOnlyList<EntryId> DeferredPairEntries);

    private PartialMaterializeSeed SeedPartiallyMaterializedEntryRound(CupShapeKind shape)
    {
        return shape switch
        {
            CupShapeKind.BracketSize => SeedBracketSizeDeferred(),
            CupShapeKind.TreeSingleRound => SeedTreeDeferred(roundCount: 1),
            CupShapeKind.TreeMultiRoundEntry => SeedTreeDeferred(roundCount: 2),
            _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null),
        };
    }

    private PartialMaterializeSeed SeedBracketSizeDeferred()
    {
        var situation = TestCompetition.Create("Cup-sync-bracket", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Cup(8));
        var competition = situation.Competition;
        var stage = situation.RequirePrimaryStage();
        var entries = competition.Entries.Select(entry => entry.Id).ToArray();
        ReplaceStageAffectationAuthoring.Execute(stage, competition, entries, _clock, [stage]);
        var firstPair = stage.BracketPairs[0];
        stage.ApplyResolvedEntry(firstPair.SlotAKey, entries[0], _clock);
        stage.ApplyResolvedEntry(firstPair.SlotBKey, entries[1], _clock);
        situation.PreparePrimaryStage();

        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            null,
            [],
            _clock,
            [stage],
            planEntireRound: true);
        var deferred = materialized.CreatedMatches.First(m => !m.ParticipantsResolved);
        var deferredSlots = DeferredPairSlotsForMatch(stage, deferred);
        var occupied = stage.Slots
            .Where(slot => slot.EntryId is not null)
            .Select(slot => slot.EntryId!.Value)
            .ToHashSet();
        var deferredEntries = entries.Where(id => !occupied.Contains(id)).Take(2).ToArray();
        return BuildSeed(stage, deferred, materialized.CreatedMatches, deferredSlots, deferredEntries);
    }

    private PartialMaterializeSeed SeedTreeDeferred(int roundCount)
    {
        var teamCount = roundCount > 1 ? 8 : 4;
        var situation = TestCompetition.Create($"Cup-sync-tree-{roundCount}", _clock)
            .WithTeams(teamCount)
            .WithStructure(
                StructureIntent.CupTree(teamCount, roundCount: roundCount, thirdPlaceEnabled: false, "Finale"));
        var competition = situation.Competition;
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(e => e.Id).ToArray();
        ReplaceStageAffectationAuthoring.Execute(stage, competition, entries, _clock, [stage]);
        var entryPairs = stage.CupShape is not null
            ? CupTreeRoundPairs.EntryRoundPairs(stage)
            : stage.BracketPairs;
        var firstPair = entryPairs[0];
        stage.ApplyResolvedEntry(firstPair.SlotAKey, entries[0], _clock);
        stage.ApplyResolvedEntry(firstPair.SlotBKey, entries[1], _clock);
        situation.PreparePrimaryStage();

        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            null,
            [],
            _clock,
            [stage],
            planEntireRound: true);
        var deferred = materialized.CreatedMatches.First(m => !m.ParticipantsResolved);
        var deferredSlots = DeferredPairSlotsForMatch(stage, deferred);
        var occupied = stage.Slots
            .Where(slot => slot.EntryId is not null)
            .Select(slot => slot.EntryId!.Value)
            .ToHashSet();
        var deferredEntries = entries.Where(id => !occupied.Contains(id)).Take(2).ToArray();

        return BuildSeed(stage, deferred, materialized.CreatedMatches, deferredSlots, deferredEntries);
    }

    private void FillDeferredPairSlots(PartialMaterializeSeed seed, IReadOnlyList<Match> matches)
    {
        for (var index = 0; index < seed.DeferredPairSlotKeys.Count; index++)
        {
            AssignEntryToSlot.Execute(
                seed.Stage,
                seed.DeferredPairSlotKeys[index],
                seed.DeferredPairEntries[index],
                null,
                [seed.Stage],
                _clock,
                matches);
        }
    }

    private (Stage Stage, EntryId EntryA, EntryId EntryB, Match Match) SeedMaterializedCupPairWithDirectAssignment()
    {
        var competition = CreateCompetition.Execute("Cup-sync-live", _clock);
        var stage = AddCompetitionStage.Execute(competition, StructureIntent.Cup(4, "KO"), _clock);
        var entryA = competition.AddEntry(TeamId.New(), "Team A", _clock);
        var entryB = competition.AddEntry(TeamId.New(), "Team B", _clock);
        var entryC = competition.AddEntry(TeamId.New(), "Team C", _clock);
        ReplaceStageAffectationAuthoring.Execute(
            stage,
            competition,
            [entryA.Id, entryB.Id, entryC.Id],
            _clock,
            [stage]);
        stage.SeedEntryRoundBracketPairs();
        var round = stage.AddRound("Tour", _clock);
        stage.ApplyResolvedEntry("S1", entryA.Id, _clock);
        stage.ApplyResolvedEntry("S2", entryB.Id, _clock);
        var fixture = stage.AddFixture(round.Id, _clock, "S1", "S2", "P1");
        var match = Match.Create(competition.Id, stage.Id, entryA.Id, entryB.Id, _clock);
        stage.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);
        stage.Prepare(_clock);
        stage.AssignEntryToSlot(
            "S1",
            entryA.Id,
            [stage],
            MaterializedParticipantSnapshots.FromMatches([match]));
        return (stage, entryA.Id, entryB.Id, match);
    }
}
