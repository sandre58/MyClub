// -----------------------------------------------------------------------
// <copyright file="CupEntryRoundManualSlotMatchSyncTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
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
        TreeMultiRoundEntry
    }

    private static string[] DeferredPairSlotsForMatch(Stage stage, Match match) =>
        [DeferredFixtureForMatch(stage, match).SlotAKey!, DeferredFixtureForMatch(stage, match).SlotBKey!];

    private static Fixture DeferredFixtureForMatch(Stage stage, Match match)
    {
        foreach (var round in stage.Rounds)
        {
            foreach (var fixture in round.Fixtures)
            {
                if (fixture.Attachments.Any(a => a.MatchId.Equals(match.Id)))
                {
                    return fixture;
                }
            }
        }

        throw new InvalidOperationException($"No fixture found for match '{match.Id}'.");
    }

    private static void AssertLegOneSides(
        Match match,
        Fixture fixture,
        EntryId? slotAEntry,
        EntryId? slotBEntry,
        string expectedSlotAKey,
        string expectedSlotBKey)
    {
        match.HomeEntryId.Should().Be(slotAEntry);
        match.AwayEntryId.Should().Be(slotBEntry);
        fixture.SlotAKey.Should().Be(expectedSlotAKey);
        fixture.SlotBKey.Should().Be(expectedSlotBKey);
    }

    private static Dictionary<MatchId, (EntryId? Home, EntryId? Away)> RoundTwoAndLaterMatchParticipants(
        Stage stage,
        IReadOnlyList<Match> matches)
    {
        var byId = matches.ToDictionary(match => match.Id);
        var snapshot = new Dictionary<MatchId, (EntryId? Home, EntryId? Away)>();

        foreach (var round in stage.Rounds)
        {
            if (round.CupTreeRoundNumber is not > 1)
            {
                continue;
            }

            foreach (var fixture in round.Fixtures)
            {
                foreach (var attachment in fixture.Attachments)
                {
                    if (!byId.TryGetValue(attachment.MatchId, out var match))
                    {
                        continue;
                    }

                    snapshot[match.Id] = (match.HomeEntryId, match.AwayEntryId);
                }
            }
        }

        return snapshot;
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

        var fixture = DeferredFixtureForMatch(seed.Stage, seed.DeferredMatch);
        AssertLegOneSides(
            seed.DeferredMatch,
            fixture,
            seed.DeferredPairEntries[0],
            seed.DeferredPairEntries[1],
            seed.DeferredPairSlotKeys[0],
            seed.DeferredPairSlotKeys[1]);
        seed.DeferredMatch.ParticipantsResolved.Should().BeTrue();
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
        ClearSlotAssignment.Execute(seed.Stage, seed.Stage.DrawsOf(), vacant, entry, _clock, matches).Should().BeTrue();

        seed.Stage.FindSlot(vacant)!.EntryId.Should().BeNull();
        var fixture = DeferredFixtureForMatch(seed.Stage, seed.DeferredMatch);
        AssertLegOneSides(
            seed.DeferredMatch,
            fixture,
            seed.Stage.FindSlot(fixture.SlotAKey)!.EntryId,
            seed.Stage.FindSlot(fixture.SlotBKey)!.EntryId,
            seed.DeferredPairSlotKeys[0],
            seed.DeferredPairSlotKeys[1]);
        seed.DeferredMatch.ParticipantsResolved.Should().BeFalse();
        matches.Should().Contain(m => m.Id.Equals(seed.DeferredMatch.Id));
    }

    [Fact]
    public void Clear_between_preview_and_confirm_invalidates_cascade_version_token()
    {
        var (stage, _, allMatches, deferredPairSlotKeys, iReadOnlyList) = SeedPartiallyMaterializedEntryRound(CupShapeKind.BracketSize);
        var vacant = deferredPairSlotKeys[0];
        var entry = iReadOnlyList[0];
        AssignEntryToSlot.Execute(stage, stage.DrawsOf(), vacant, entry, null, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock, allMatches);

        var stages = new List<Stage> { stage };
        var token = CascadeReplaceVersion.Compute(stages, allMatches, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        ClearSlotAssignment.Execute(stage, stage.DrawsOf(), vacant, entry, _clock, allMatches).Should().BeTrue();

        CascadeReplaceVersion.Compute(stages, allMatches, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Should().NotBe(token);
    }

    [Fact]
    public void Clear_refuses_when_match_is_live()
    {
        var (stage, entryA, match) = SeedMaterializedCupPairWithDirectAssignment();
        match.Start(_clock);

        var act = () => ClearSlotAssignment.Execute(stage, stage.DrawsOf(), "S1", entryA, _clock, [match]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.ParticipantImmutable);
        stage.FindSlot("S1")!.EntryId.Should().Be(entryA);
    }

    [Fact]
    public void Clear_refuses_when_match_is_cancelled()
    {
        var (stage, entryA, match) = SeedMaterializedCupPairWithDirectAssignment();
        match.Cancel(_clock);

        var act = () => ClearSlotAssignment.Execute(stage, stage.DrawsOf(), "S1", entryA, _clock, [match]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseBlockedByCancelledMatch);
    }

    [Fact]
    public void Clear_returns_false_without_direct_assignment_and_leaves_matches_unchanged()
    {
        var seed = SeedPartiallyMaterializedEntryRound(CupShapeKind.BracketSize);
        var slot = seed.Stage.BracketPairs[0].SlotAKey;
        var entry = seed.Stage.FindSlot(slot)!.EntryId;
        entry.Should().NotBeNull();
        var matchSnapshots = seed.AllMatches.ToDictionary(
            match => match.Id,
            match => (match.HomeEntryId, match.AwayEntryId));

        ClearSlotAssignment.Execute(seed.Stage, seed.Stage.DrawsOf(), slot, entry, _clock, seed.AllMatches).Should().BeFalse();

        foreach (var match in seed.AllMatches)
        {
            var before = matchSnapshots[match.Id];
            match.HomeEntryId.Should().Be(before.HomeEntryId);
            match.AwayEntryId.Should().Be(before.AwayEntryId);
        }

        seed.Stage.FindSlot(slot)!.EntryId.Should().Be(entry);
        seed.Stage.DirectAssignments.Should().NotContain(
            assignment => string.Equals(assignment.SlotKey, slot, StringComparison.Ordinal));
    }

    [Fact]
    public void Assign_refuses_slot_beyond_entry_round_on_cup_tree()
    {
        var seed = SeedPartiallyMaterializedEntryRound(CupShapeKind.TreeMultiRoundEntry);
        var roundTwoSlot = seed.Stage.BracketPairs.First(p => p.RoundNumber > 1).SlotAKey;
        var entry = seed.DeferredPairEntries[0];
        var act = () => AssignEntryToSlot.Execute(
            seed.Stage,
            seed.Stage.DrawsOf(),
            roundTwoSlot,
            entry,
            null,
            CompetitionInboundFeeds.CompetitionOwning(_clock, seed.Stage),
            [seed.Stage],
            _clock,
            seed.AllMatches);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    [Theory]
    [InlineData(CupShapeKind.BracketSize)]
    [InlineData(CupShapeKind.TreeSingleRound)]
    [InlineData(CupShapeKind.TreeMultiRoundEntry)]
    public void Clear_refuses_when_entry_round_match_is_live(CupShapeKind shape)
    {
        var seed = SeedPartiallyMaterializedEntryRound(shape);
        var matches = seed.AllMatches;
        FillDeferredPairSlots(seed, matches);
        seed.DeferredMatch.Start(_clock);

        var slot = seed.DeferredPairSlotKeys[0];
        var entry = seed.DeferredPairEntries[0];
        var act = () => ClearSlotAssignment.Execute(seed.Stage, seed.Stage.DrawsOf(), slot, entry, _clock, matches);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.ParticipantImmutable);
        seed.Stage.FindSlot(slot)!.EntryId.Should().Be(entry);
    }

    [Theory]
    [InlineData(CupShapeKind.BracketSize)]
    [InlineData(CupShapeKind.TreeSingleRound)]
    [InlineData(CupShapeKind.TreeMultiRoundEntry)]
    public void Clear_refuses_when_entry_round_match_is_cancelled(CupShapeKind shape)
    {
        var seed = SeedPartiallyMaterializedEntryRound(shape);
        var matches = seed.AllMatches;
        FillDeferredPairSlots(seed, matches);
        seed.DeferredMatch.Cancel(_clock);

        var slot = seed.DeferredPairSlotKeys[0];
        var entry = seed.DeferredPairEntries[0];
        var act = () => ClearSlotAssignment.Execute(seed.Stage, seed.Stage.DrawsOf(), slot, entry, _clock, matches);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseBlockedByCancelledMatch);
        seed.Stage.FindSlot(slot)!.EntryId.Should().Be(entry);
    }

    [Theory]
    [InlineData(CupShapeKind.BracketSize)]
    [InlineData(CupShapeKind.TreeSingleRound)]
    [InlineData(CupShapeKind.TreeMultiRoundEntry)]
    public void Assign_refuses_when_deferred_match_is_cancelled(CupShapeKind shape)
    {
        var (stage, deferredMatch, allMatches, deferredPairSlotKeys, iReadOnlyList) = SeedPartiallyMaterializedEntryRound(shape);
        deferredMatch.Cancel(_clock);

        var slot = deferredPairSlotKeys[0];
        var entry = iReadOnlyList[0];
        var act = () => AssignEntryToSlot.Execute(
            stage,
            stage.DrawsOf(),
            slot,
            entry,
            null,
            CompetitionInboundFeeds.CompetitionOwning(_clock, stage),
            [stage],
            _clock,
            allMatches);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseBlockedByCancelledMatch);
        stage.FindSlot(slot)!.EntryId.Should().BeNull();
        deferredMatch.HomeEntryId.Should().BeNull();
        deferredMatch.AwayEntryId.Should().BeNull();
    }

    [Theory]
    [InlineData(CupShapeKind.BracketSize)]
    [InlineData(CupShapeKind.TreeSingleRound)]
    [InlineData(CupShapeKind.TreeMultiRoundEntry)]
    public void Clear_refuses_when_match_is_finished_and_preserves_result(CupShapeKind shape)
    {
        var seed = SeedPartiallyMaterializedEntryRound(shape);
        var matches = seed.AllMatches;
        FillDeferredPairSlots(seed, matches);
        seed.DeferredMatch.Start(_clock);
        var played = new MatchResult(ResultType.Played, new Score(2, 1));
        seed.DeferredMatch.Finish(played, _clock);

        var slot = seed.DeferredPairSlotKeys[0];
        var entry = seed.DeferredPairEntries[0];
        var act = () => ClearSlotAssignment.Execute(seed.Stage, seed.Stage.DrawsOf(), slot, entry, _clock, matches);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.ParticipantImmutable);
        seed.Stage.FindSlot(slot)!.EntryId.Should().Be(entry);
        seed.DeferredMatch.Result.Should().Be(played);
        seed.DeferredMatch.Status.Should().Be(MatchStatus.Finished);
    }

    [Fact]
    public void Two_leg_deferred_pair_manual_assign_and_clear_syncs_both_legs()
    {
        var competition = CreateCompetition.Execute("Cup-sync-2l", _clock);
        var stage = CreateTwoLegSemiStage(competition);
        var entries = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        ReplaceStageManualEntries.Execute(stage, stage.DrawsOf(), competition, entries, _clock, [stage]);
        stage.ApplyResolvedEntry("SF1-A", entries[0], _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", entries[1], _clock, ResolutionProvenance.Unverified());
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        var fixture = stage.FindFixtureByBracketPairKey("P2")
                     ?? throw new InvalidOperationException("Expected P2 fixture.");
        var matches = materialized.CreatedMatches;
        var leg1 = matches.Single(match =>
            fixture.Attachments.Any(a => a.LegIndex == 1 && a.MatchId.Equals(match.Id)));
        var leg2 = matches.Single(match =>
            fixture.Attachments.Any(a => a.LegIndex == 2 && a.MatchId.Equals(match.Id)));

        AssignEntryToSlot.Execute(stage, stage.DrawsOf(), "SF2-A", entries[2], null, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock, matches);

        leg1.HomeEntryId.Should().Be(entries[2]);
        leg1.AwayEntryId.Should().BeNull();
        leg2.HomeEntryId.Should().BeNull();
        leg2.AwayEntryId.Should().Be(entries[2]);

        ClearSlotAssignment.Execute(stage, stage.DrawsOf(), "SF2-A", entries[2], _clock, matches).Should().BeTrue();

        leg1.HomeEntryId.Should().BeNull();
        leg1.AwayEntryId.Should().BeNull();
        leg2.HomeEntryId.Should().BeNull();
        leg2.AwayEntryId.Should().BeNull();

        AssignEntryToSlot.Execute(stage, stage.DrawsOf(), "SF2-A", entries[2], null, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock, matches);
        AssignEntryToSlot.Execute(stage, stage.DrawsOf(), "SF2-B", entries[3], null, CompetitionInboundFeeds.CompetitionOwning(_clock, stage), [stage], _clock, matches);

        leg1.HomeEntryId.Should().Be(entries[2]);
        leg1.AwayEntryId.Should().Be(entries[3]);
        leg2.HomeEntryId.Should().Be(entries[3]);
        leg2.AwayEntryId.Should().Be(entries[2]);
    }

    [Fact]
    public void Manual_assign_matches_draw_apply_on_deferred_pair()
    {
        var manual = SeedDeferredSemiFinalPair();
        AssignEntryToSlot.Execute(
            manual.Stage,
            manual.Stage.DrawsOf(),
            manual.SlotA,
            manual.EntryA,
            null,
            CompetitionInboundFeeds.CompetitionOwning(_clock, manual.Stage),
            [manual.Stage],
            _clock,
            manual.Matches);
        AssignEntryToSlot.Execute(
            manual.Stage,
            manual.Stage.DrawsOf(),
            manual.SlotB,
            manual.EntryB,
            null,
            CompetitionInboundFeeds.CompetitionOwning(_clock, manual.Stage),
            [manual.Stage],
            _clock,
            manual.Matches);

        var draw = SeedDeferredSemiFinalPair();
        var drawEntity = CreateDraw.Execute(draw.Stage, draw.Stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [draw.Stage]);
        ConfigureDrawInputs.Execute(
            draw.Stage,
            draw.Stage.DrawsOf(),
            drawEntity.Id,
            DrawInputs.ForSlot([draw.EntryA, draw.EntryB]),
            [draw.Stage]);
        var placements = new[]
        {
            new SlotDrawPlacement(draw.EntryA, draw.SlotA),
            new SlotDrawPlacement(draw.EntryB, draw.SlotB)
        };
        draw.Stage.RecordDrawResolution(drawEntity.Id, DrawResolution.ResolvedSlots(placements), _clock);
        PublishDraw.Execute(draw.Stage, draw.Stage.DrawsOf(), drawEntity.Id, _clock);
        ApplyDraw.Execute(draw.Stage, draw.Stage.DrawsOf(), drawEntity.Id, _clock, draw.Matches);

        manual.DeferredMatch.HomeEntryId.Should().Be(manual.EntryA);
        manual.DeferredMatch.AwayEntryId.Should().Be(manual.EntryB);
        draw.DeferredMatch.HomeEntryId.Should().Be(draw.EntryA);
        draw.DeferredMatch.AwayEntryId.Should().Be(draw.EntryB);
        manual.DeferredMatch.ParticipantsResolved.Should().BeTrue();
        draw.DeferredMatch.ParticipantsResolved.Should().BeTrue();
    }

    [Fact]
    public void Entry_round_assign_does_not_touch_round_two_slots_on_multi_round_tree()
    {
        var seed = SeedPartiallyMaterializedEntryRound(CupShapeKind.TreeMultiRoundEntry);
        var roundTwoSlots = seed.Stage.BracketPairs
            .Where(pair => pair.RoundNumber > 1)
            .SelectMany(pair => new[] { pair.SlotAKey, pair.SlotBKey })
            .ToArray();
        roundTwoSlots.Should().NotBeEmpty();
        var roundTwoSnapshot = roundTwoSlots.ToDictionary(
            key => key,
            key => seed.Stage.FindSlot(key)!.EntryId);

        IReadOnlyList<Match> matches = [.. seed.AllMatches, .. AttachRoundTwoMatches(seed.Stage)];
        var roundTwoMatchSnapshot = RoundTwoAndLaterMatchParticipants(seed.Stage, matches);
        roundTwoMatchSnapshot.Should().NotBeEmpty();

        FillDeferredPairSlots(seed, matches);

        foreach (var key in roundTwoSlots)
        {
            seed.Stage.FindSlot(key)!.EntryId.Should().Be(roundTwoSnapshot[key]);
        }

        foreach (var (matchId, participants) in roundTwoMatchSnapshot)
        {
            var match = matches.Single(m => m.Id.Equals(matchId));
            match.HomeEntryId.Should().Be(participants.Home);
            match.AwayEntryId.Should().Be(participants.Away);
        }
    }

    [Fact]
    public void Assign_refuses_slot_beyond_entry_round_before_cancelled_entry_round_match_check()
    {
        var seed = SeedPartiallyMaterializedEntryRound(CupShapeKind.TreeMultiRoundEntry);
        seed.DeferredMatch.Cancel(_clock);
        var roundTwoSlot = seed.Stage.BracketPairs.First(p => p.RoundNumber > 1).SlotAKey;
        var entry = seed.DeferredPairEntries[0];

        var act = () => AssignEntryToSlot.Execute(
            seed.Stage,
            seed.Stage.DrawsOf(),
            roundTwoSlot,
            entry,
            null,
            CompetitionInboundFeeds.CompetitionOwning(_clock, seed.Stage),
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

    // Entry-round planning stops at round one, so later-round matches are attached here with both sides unknown.
    private IReadOnlyList<Match> AttachRoundTwoMatches(Stage stage) =>
    [
        .. stage.BracketPairs
            .Where(pair => pair.RoundNumber > 1)
            .ToArray()
            .SelectMany(pair =>
            {
                var round = CupTreeRoundPairs.ResolveRound(stage, pair)!;
                var fixture = stage.FindFixtureByBracketPairKey(pair.PairKey)
                              ?? stage.AddFixture(round.Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
                return CupConfrontationMaterializer.AttachLegs(
                    stage,
                    fixture.Id,
                    home: null,
                    away: null,
                    CupConfrontationMaterializer.ExpectedLegsForRound(stage, round),
                    _clock);
            })
    ];

    private PartialMaterializeSeed SeedPartiallyMaterializedEntryRound(CupShapeKind shape) =>
        shape switch
        {
            CupShapeKind.BracketSize => SeedBracketSizeDeferred(),
            CupShapeKind.TreeSingleRound => SeedTreeDeferred(roundCount: 1),
            CupShapeKind.TreeMultiRoundEntry => SeedTreeDeferred(roundCount: 2),
            _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null)
        };

    private PartialMaterializeSeed SeedBracketSizeDeferred()
    {
        var situation = TestCompetition.Create("Cup-sync-bracket", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Cup(8));
        var competition = situation.Competition;
        var stage = situation.RequirePrimaryStage();
        var entries = competition.Entries.Select(entry => entry.Id).ToArray();
        ReplaceStageManualEntries.Execute(stage, stage.DrawsOf(), competition, entries, _clock, [stage]);
        var firstPair = stage.BracketPairs[0];
        stage.ApplyResolvedEntry(firstPair.SlotAKey, entries[0], _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry(firstPair.SlotBKey, entries[1], _clock, ResolutionProvenance.Unverified());
        situation.PreparePrimaryStage();

        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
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
        ReplaceStageManualEntries.Execute(stage, stage.DrawsOf(), competition, entries, _clock, [stage]);
        var entryPairs = stage.CupShape is not null
            ? CupTreeRoundPairs.EntryRoundPairs(stage)
            : stage.BracketPairs;
        var firstPair = entryPairs[0];
        stage.ApplyResolvedEntry(firstPair.SlotAKey, entries[0], _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry(firstPair.SlotBKey, entries[1], _clock, ResolutionProvenance.Unverified());
        situation.PreparePrimaryStage();

        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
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
                seed.Stage.DrawsOf(),
                seed.DeferredPairSlotKeys[index],
                seed.DeferredPairEntries[index],
                null,
                CompetitionInboundFeeds.CompetitionOwning(_clock, seed.Stage),
                [seed.Stage],
                _clock,
                matches);
        }
    }

    private (Stage Stage, EntryId EntryA, Match Match) SeedMaterializedCupPairWithDirectAssignment()
    {
        var competition = CreateCompetition.Execute("Cup-sync-live", _clock);
        var stage = AddCompetitionStage.Execute(competition, StructureIntent.Cup(4, "KO"), _clock);
        var entryA = competition.AddEntry(TeamId.New(), "Team A", _clock);
        var entryB = competition.AddEntry(TeamId.New(), "Team B", _clock);
        var entryC = competition.AddEntry(TeamId.New(), "Team C", _clock);
        ReplaceStageManualEntries.Execute(
            stage,
            stage.DrawsOf(),
            competition,
            [entryA.Id, entryB.Id, entryC.Id],
            _clock,
            [stage]);
        stage.SeedEntryRoundBracketPairs();
        var round = stage.AddRound("Tour", _clock);
        stage.ApplyResolvedEntry("S1", entryA.Id, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("S2", entryB.Id, _clock, ResolutionProvenance.Unverified());
        var fixture = stage.AddFixture(round.Id, _clock, "S1", "S2", "P1");
        var match = Match.Create(competition.Id, stage.Id, entryA.Id, entryB.Id, _clock);
        stage.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);
        stage.Prepare(_clock);
        stage.AssignEntryToSlot("S1", entryA.Id, CompetitionInboundFeeds.For(stage, stage), _clock, MaterializedParticipantSnapshots.FromMatches([match]));
        return (stage, entryA.Id, match);
    }

    private sealed record DeferredSemiSeed(
        Stage Stage,
        IReadOnlyList<Match> Matches,
        Match DeferredMatch,
        string SlotA,
        string SlotB,
        EntryId EntryA,
        EntryId EntryB);

    private DeferredSemiSeed SeedDeferredSemiFinalPair()
    {
        var competition = CreateCompetition.Execute("Cup-sync-parity", _clock);
        var stage = CreateDeferredSemiFinalStage(competition);
        var entries = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        ReplaceStageManualEntries.Execute(stage, stage.DrawsOf(), competition, entries, _clock, [stage]);
        ReplaceStageDrawRules.Execute(stage, stage.DrawsOf(), new DrawRules(DrawMode.Random), _clock);
        stage.ApplyResolvedEntry("SF1-A", entries[0], _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", entries[1], _clock, ResolutionProvenance.Unverified());
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        var deferred = materialized.CreatedMatches.Should().ContainSingle(match => !match.ParticipantsResolved).Subject;
        return new DeferredSemiSeed(
            stage,
            materialized.CreatedMatches,
            deferred,
            "SF2-A",
            "SF2-B",
            entries[2],
            entries[3]);
    }

    private Stage CreateDeferredSemiFinalStage(Competition competition)
    {
        var stage = Stage.Create(competition.Id, new StageName("SF"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddRound("Semi-Finals", _clock);
        stage.AddSlot("SF1-A");
        stage.AddSlot("SF1-B");
        stage.AddSlot("SF2-A");
        stage.AddSlot("SF2-B");
        stage.SeedEntryRoundBracketPairs();
        return stage;
    }

    private Stage CreateTwoLegSemiStage(Competition competition)
    {
        var stage = Stage.Create(
            competition.Id,
            new StageName("SF"),
            SampleRegulations.Standard(),
            _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddRound(
            "Semi-Finals",
            new TieFormat(TieFormat.TwoLegs, aggregateScoring: true),
            _clock);
        stage.AddSlot("SF1-A");
        stage.AddSlot("SF1-B");
        stage.AddSlot("SF2-A");
        stage.AddSlot("SF2-B");
        stage.SeedEntryRoundBracketPairs();
        return stage;
    }
}
