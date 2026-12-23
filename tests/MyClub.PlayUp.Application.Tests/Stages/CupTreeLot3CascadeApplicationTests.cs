// -----------------------------------------------------------------------
// <copyright file="CupTreeLot3CascadeApplicationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
using MyClub.PlayUp.Application.Stages.ReleaseResolution;
using MyClub.PlayUp.Application.Tests;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;
using ReleaseDefinitiveResolutionsUseCase =
    MyClub.PlayUp.Application.Stages.ReleaseResolution.ReleaseDefinitiveResolutions;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Lot 3 — intra-phase cascade on cup-tree <c>C|</c> form feeds.
/// </summary>
public sealed class CupTreeLot3CascadeApplicationTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 30, 21, 0, 0, TimeSpan.Zero));
    private readonly List<Match> _matches = [];

    [Fact]
    public void Cup_form_feed_occupant_becomes_perime_when_source_fixture_outcome_changes()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P1", _clock, _matches, [stage], 2, 0);
        var semiSlot = stage.FindSlot("T2-S1")!;
        semiSlot.EntryId.Should().NotBeNull();
        semiSlot.ResolutionProvenance!.SourcePathId.Should().StartWith("C|");

        var fixture = stage.FindFixtureByBracketPairKey("P1")!;
        var quarterMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, fixture);
        quarterMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);

        var assessments = ResolutionFreshnessDetector.Inspect(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            CupTreeLot3TestScaffold.Summaries(_matches),
            new Dictionary<StageId, StageStandingPenalties>());
        assessments.Should().Contain(assessment =>
            assessment.SlotKey == "T2-S1"
            && assessment.State == StructureResolutionFreshness.Perime
            && assessment.ReplayEntryId != null);
    }

    [Fact]
    public void Quarter_corrected_after_semi_played_cascade_replaces_semi_releases_final_and_rotates_token()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureEightTeamThreeRoundCup(_clock);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.MaterializeEntireEntryRound(competition, stage, _clock, _matches, [stage]);
        CupTreeLot3TestScaffold.PlayAllBracketPairsThroughRound(competition, stage, 2, _clock, _matches, [stage]);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "T3-P1", _clock, _matches, [stage], 3, 1);

        var quarterFixture = stage.FindFixtureByBracketPairKey("P1")!;
        var quarterMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, quarterFixture);
        var semiFixture = stage.FindFixtureByBracketPairKey("T2-P1")!;
        var semiMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, semiFixture);
        var finalFixture = stage.FindFixtureByBracketPairKey("T3-P1")!;
        var finalMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, finalFixture);
        quarterMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);

        var origin = stage.FindSlot("T2-S1")!;
        var target = new CascadeReplaceTarget(
            StructureResolutionOccupantTarget.Slot,
            origin.EntryId!.Value.Value,
            "T2-S1",
            null);
        var stages = new List<Stage> { stage };
        var matches = _matches.ToList();
        var tokenBefore = CascadeReplaceVersion.Compute(stages, matches, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());

        var planned = CascadeReplace.Plan(competition, stage.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
        planned.PlayedMatches.Should().Contain(row => row.MatchId == semiMatch.Id.Value);
        planned.PlayedMatches.Should().Contain(row => row.MatchId == finalMatch.Id.Value);

        CascadeReplace.Execute(competition, stage.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());

        semiMatch.Status.Should().Be(MatchStatus.Scheduled);
        semiMatch.Result.Should().BeNull();
        finalMatch.Result.Should().BeNull();
        stage.FindSlot("T2-S1")!.EntryId.Should().Be(quarterMatch.AwayEntryId);
        stage.FindSlot("T3-S1")!.EntryId.Should().BeNull("invalidated final side released after cascade");
        CascadeReplaceVersion.Compute(stages, matches, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Should().NotBe(tokenBefore);
        planned.VersionToken.Should().Be(tokenBefore);

        var replay =
            ResolutionFreshnessDetector.Inspect(competition, stages, stages.DrawsByStage(), CupTreeLot3TestScaffold.Summaries(matches), new Dictionary<StageId, StageStandingPenalties>());
        replay.Should().Contain(assessment =>
            assessment.SlotKey == "T2-S1" && assessment.State == StructureResolutionFreshness.AJour);
    }

    [Fact]
    public void Manual_release_refuses_indeterminate_C_feed_while_entry_remains_on_finished_sheet()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureEightTeamThreeRoundCup(_clock);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.MaterializeEntireEntryRound(competition, stage, _clock, _matches, [stage]);
        CupTreeLot3TestScaffold.PlayAllBracketPairsThroughRound(competition, stage, 2, _clock, _matches, [stage]);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "T3-P1", _clock, _matches, [stage], 3, 1);

        var semiFixture = stage.FindFixtureByBracketPairKey("T2-P1")!;
        var semiMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, semiFixture);
        semiMatch.InvalidateFinishedResult(_clock);

        var assessments = ResolutionFreshnessDetector.Inspect(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            CupTreeLot3TestScaffold.Summaries(_matches),
            new Dictionary<StageId, StageStandingPenalties>());
        var indeterminateFinalSide = assessments.Single(assessment =>
            assessment is { SlotKey: "T3-S1", State: StructureResolutionFreshness.Indetermine, IndeterminacyCause: StructureResolutionIndeterminacyCause.MatchNonJoue });
        var releaseTarget = new ResolutionReleaseTarget(
            StructureResolutionOccupantTarget.Slot,
            indeterminateFinalSide.EntryId,
            "T3-S1",
            null);

        var act = () => ReleaseResolution.Plan(
            competition,
            stage.Id,
            releaseTarget,
            [stage],
            new[] { stage }.DrawsByStage(),
            _matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseBlockedByPlayedMatch);
        stage.FindSlot("T3-S1")!.EntryId.Should().NotBeNull();
    }

    [Fact]
    public void Round1_slot_occupancy_unchanged_after_intra_phase_cascade()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        var round1Before = stage.Slots
            .Where(slot => slot.SlotKey.StartsWith('S', StringComparison.Ordinal))
            .ToDictionary(slot => slot.SlotKey, slot => slot.EntryId);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P1", _clock, _matches, [stage], 2, 0);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P2", _clock, _matches, [stage], 0, 1);

        var quarterFixture = stage.FindFixtureByBracketPairKey("P1")!;
        var quarterMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, quarterFixture);
        quarterMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);
        var origin = stage.FindSlot("T2-S1")!;
        CascadeReplace.Execute(
            competition,
            stage.Id,
            new CascadeReplaceTarget(
                StructureResolutionOccupantTarget.Slot,
                origin.EntryId!.Value.Value,
                "T2-S1",
                null),
            [stage],
            new[] { stage }.DrawsByStage(),
            _matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        foreach (var (key, entry) in round1Before)
        {
            stage.FindSlot(key)!.EntryId.Should().Be(entry);
        }
    }

    [Fact]
    public void Semi_final_correction_with_third_place_updates_final_PF_and_removes_played_results()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 8, 4, true);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 8);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        foreach (var pairKey in new[] { "P1", "P2", "P3", "P4", "P5", "P6", "P7", "P8" })
        {
            CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
                competition, stage, pairKey, _clock, _matches, [stage], 2, 0);
        }

        foreach (var pairKey in new[] { "T2-P1", "T2-P2", "T2-P3", "T2-P4" })
        {
            CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
                competition, stage, pairKey, _clock, _matches, [stage], 3, 1);
        }

        foreach (var pairKey in new[] { "T3-P1", "T3-P2" })
        {
            CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
                competition, stage, pairKey, _clock, _matches, [stage], 1, 0);
        }

        CupTreeLot3TestScaffold.Track(
            _matches,
            MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), ["PF-P1", "T4-P1"], _matches, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>()));
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "PF-P1", _clock, _matches, [stage], 2, 1);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "T4-P1", _clock, _matches, [stage], 3, 2);

        var pfFixture = stage.FindFixtureByBracketPairKey("PF-P1")!;
        var finalFixture = stage.FindFixtureByBracketPairKey("T4-P1")!;
        var pfMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, pfFixture);
        var finalMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, finalFixture);
        var semiFixture = stage.FindFixtureByBracketPairKey("T3-P1")!;
        var semiMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, semiFixture);
        semiMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);

        var stages = new List<Stage> { stage };
        var matches = _matches.ToList();
        var summaries = CupTreeLot3TestScaffold.Summaries(matches);
        ResolutionFreshnessDetector.Inspect(competition, stages, stages.DrawsByStage(), summaries, new Dictionary<StageId, StageStandingPenalties>())
            .Should()
            .Contain(assessment =>
                assessment.SlotKey != null
                && assessment.SlotKey.StartsWith("PF-S", StringComparison.Ordinal)
                && assessment.State == StructureResolutionFreshness.Perime);
        ResolutionFreshnessDetector.Inspect(competition, stages, stages.DrawsByStage(), summaries, new Dictionary<StageId, StageStandingPenalties>())
            .Should()
            .Contain(assessment =>
                assessment.SlotKey != null
                && assessment.SlotKey.StartsWith("T4-S", StringComparison.Ordinal)
                && assessment.State == StructureResolutionFreshness.Perime);

        var staleFinal = CupTreeLot3TestScaffold.RequireStaleSlot(
            competition,
            stages,
            matches,
            assessment => assessment.SlotKey is { } key
                          && (key.StartsWith("PF-", StringComparison.Ordinal)
                              || key.StartsWith("T4-", StringComparison.Ordinal)));
        var target = CupTreeLot3TestScaffold.TargetForAssessment(staleFinal);
        var planned = CascadeReplace.Plan(competition, stage.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
        planned.PlayedMatches.Should().NotBeEmpty();
        planned.PlayedMatches.Should().Contain(row => row.MatchId == pfMatch.Id.Value);
        planned.PlayedMatches.Should().Contain(row => row.MatchId == finalMatch.Id.Value);

        CascadeReplace.Execute(competition, stage.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());

        semiMatch.Result.Should().NotBeNull("semi score was corrected before cascade");
        pfMatch.Result.Should().BeNull();
        finalMatch.Result.Should().BeNull();
        stage.FindSlot("T4-S1")!.EntryId.Should().Be(semiMatch.AwayEntryId);
        stage.FindSlot("PF-S1")!.EntryId.Should().Be(semiMatch.HomeEntryId);
    }

    [Fact]
    public void Tree_12_6_3_round1_correction_cascades_across_tree_and_peer_sortie_with_one_token()
    {
        var (competition, cup) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 12, 3, false);
        var peer = CupTreeLot3TestScaffold.CreatePeer(competition, _clock, 1);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, cup, _clock, 12);
        CupTreeLot3TestScaffold.WireTerminalSortiesToPeer(competition, cup, peer, _clock);
        PrepareStage.Execute(cup, new[] { cup, peer }.DrawsByStage(), [cup, peer], _clock);
        CupTreeLot3TestScaffold.MaterializeEntireEntryRound(competition, cup, _clock, _matches, [cup, peer]);
        CupTreeLot3TestScaffold.PlayAllBracketPairsThroughRound(competition, cup, 3, _clock, _matches, [cup, peer]);

        peer.FindSlot("S1")!.EntryId.Should().NotBeNull();
        peer.FindSlot("S2")!.EntryId.Should().NotBeNull();
        peer.FindSlot("S3")!.EntryId.Should().NotBeNull();
        var peerBefore = peer.Slots.Select(slot => slot.EntryId).ToArray();

        var p1Fixture = cup.FindFixtureByBracketPairKey("P1")!;
        var p1Match = CupTreeLot3TestScaffold.MatchForFixture(cup, _matches, p1Fixture);
        p1Match.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);

        var stages = new List<Stage> { cup, peer };
        var matches = _matches.ToList();
        var stale = cup.FindSlot("T2-S1")!;
        var target = new CascadeReplaceTarget(
            StructureResolutionOccupantTarget.Slot,
            stale.EntryId!.Value.Value,
            "T2-S1",
            null);
        var tokenBefore = CascadeReplaceVersion.Compute(stages, matches, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var planned = CascadeReplace.Plan(competition, cup.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
        planned.VersionToken.Should().Be(tokenBefore);

        var t2Before = cup.FindSlot("T2-S1")!.EntryId;
        var t3OccupantsBefore = cup.Slots
            .Where(slot => slot.SlotKey.StartsWith("T3-S", StringComparison.Ordinal))
            .Select(slot => slot.EntryId)
            .ToArray();

        CascadeReplace.Execute(competition, cup.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());

        cup.FindSlot("T2-S1")!.EntryId.Should().NotBe(t2Before);
        cup.Slots
            .Where(slot => slot.SlotKey.StartsWith("T3-S", StringComparison.Ordinal))
            .Select(slot => slot.EntryId)
            .Should()
            .NotBeEquivalentTo(t3OccupantsBefore);
        peer.Slots.Select(slot => slot.EntryId).Should().NotBeEquivalentTo(peerBefore);
        CascadeReplaceVersion.Compute(stages, matches, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Should().NotBe(tokenBefore);
    }

    [Fact]
    public void Tree_12_6_3_round3_correction_cascades_to_peer_exit()
    {
        var (competition, cup) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 12, 3, false);
        var peer = CupTreeLot3TestScaffold.CreatePeer(competition, _clock, 1);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, cup, _clock, 12);
        CupTreeLot3TestScaffold.WireTerminalSortiesToPeer(competition, cup, peer, _clock);
        PrepareStage.Execute(cup, new[] { cup, peer }.DrawsByStage(), [cup, peer], _clock);
        CupTreeLot3TestScaffold.MaterializeEntireEntryRound(competition, cup, _clock, _matches, [cup, peer]);
        CupTreeLot3TestScaffold.PlayAllBracketPairsThroughRound(competition, cup, 3, _clock, _matches, [cup, peer]);

        var terminalFixture = cup.FindFixtureByBracketPairKey("T3-P1")!;
        var terminalMatch = CupTreeLot3TestScaffold.MatchForFixture(cup, _matches, terminalFixture);
        var peerOccupantBefore = peer.FindSlot("S1")!.EntryId;
        peerOccupantBefore.Should().NotBeNull();
        terminalMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);

        var stale = CupTreeLot3TestScaffold.RequireStaleSlot(
            competition,
            [cup, peer],
            _matches,
            assessment => assessment.StageId == peer.Id.Value);
        var stages = new List<Stage> { cup, peer };
        var matches = _matches.ToList();
        var target = CupTreeLot3TestScaffold.TargetForAssessment(stale);
        var tokenBefore = CascadeReplaceVersion.Compute(stages, matches, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());

        CascadeReplace.Execute(competition, peer.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());

        peer.FindSlot(stale.SlotKey)!.EntryId.Should().NotBe(peerOccupantBefore);
        CascadeReplaceVersion.Compute(stages, matches, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Should().NotBe(tokenBefore);
    }

    [Fact]
    public void Cup_tree_two_leg_round_shootout_only_change_cascades_and_token_changes()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        stage.ReplaceRegulation(
            stage.Regulation.WithTieFormat(
                new TieFormat(
                    TieFormat.TwoLegs,
                    true,
                    extraTimeRule: new ExtraTimeRule(),
                    penaltyShootoutRule: new PenaltyShootoutRule())),
            _clock);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        CupTreeLot3TestScaffold.Track(
            _matches,
            MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), ["P1", "P2", "P3", "P4"], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>()));
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition,
            stage,
            "P1",
            _clock,
            _matches,
            [stage],
            0,
            0,
            legOneResult: new MatchResult(ResultType.Played, new Score(0, 0)),
            legTwoResult: new MatchResult(
                ResultType.Played,
                new Score(0, 0),
                true,
                new PenaltyShootoutScore(5, 4)));
        var fixture = stage.FindFixtureByBracketPairKey("P1")!;
        var legs = _matches
            .Where(match => fixture.Attachments.Any(attachment => attachment.MatchId.Equals(match.Id)))
            .OrderBy(match => fixture.Attachments.First(a => a.MatchId.Equals(match.Id)).LegIndex)
            .ToArray();

        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P2", _clock, _matches, [stage], 2, 0);
        CupTreeLot3TestScaffold.Track(
            _matches,
            MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), ["T2-P1"], _matches, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>()));
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "T2-P1", _clock, _matches, [stage], 1, 0);

        var legTwoScore = legs[1].Result!.Score;
        legs[1].CorrectMatchResult(
            new MatchResult(
                ResultType.Played,
                legTwoScore,
                true,
                new PenaltyShootoutScore(4, 5)),
            _clock);

        var stale = stage.FindSlot("T2-S1")!;
        var target = new CascadeReplaceTarget(
            StructureResolutionOccupantTarget.Slot,
            stale.EntryId!.Value.Value,
            "T2-S1",
            null);
        var stages = new List<Stage> { stage };
        var matches = _matches.ToList();
        var tokenBefore = CascadeReplaceVersion.Compute(stages, matches, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());

        CascadeReplace.Execute(competition, stage.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());

        CascadeReplaceVersion.Compute(stages, matches, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Should().NotBe(tokenBefore);
        stage.FindSlot("T2-S1")!.EntryId.Should().NotBeNull();
    }

    [Fact]
    public void Cup_tree_cascade_refuses_live_match_blocking_closure()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 2, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 2);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P1", _clock, _matches, [stage], 2, 0);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P2", _clock, _matches, [stage], 1, 0);
        CupTreeLot3TestScaffold.Track(
            _matches,
            MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), ["T2-P1"], _matches, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>()));
        var finalFixture = stage.FindFixtureByBracketPairKey("T2-P1")!;
        var finalMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, finalFixture);
        finalMatch.Start(_clock);

        var quarterFixture = stage.FindFixtureByBracketPairKey("P1")!;
        var quarterMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, quarterFixture);
        quarterMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);
        var origin = stage.FindSlot("T2-S1")!;
        var target = new CascadeReplaceTarget(
            StructureResolutionOccupantTarget.Slot,
            origin.EntryId!.Value.Value,
            "T2-S1",
            null);

        var actPlan = () => CascadeReplace.Plan(competition, stage.Id, target, [stage], new[] { stage }.DrawsByStage(), _matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
        var actExecute = () => CascadeReplace.Execute(competition, stage.Id, target, [stage], new[] { stage }.DrawsByStage(), _matches, _clock, new Dictionary<StageId, StageStandingPenalties>());

        actPlan.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CascadeReplaceLiveBlocked);
        actExecute.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CascadeReplaceLiveBlocked);
    }

    [Fact]
    public void Cup_tree_cascade_refuses_completed_phase_in_closure()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 2, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 2);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P1", _clock, _matches, [stage], 2, 0);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P2", _clock, _matches, [stage], 1, 0);
        CupTreeLot3TestScaffold.Track(
            _matches,
            MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), ["T2-P1"], _matches, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>()));
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "T2-P1", _clock, _matches, [stage], 2, 1);
        StartStage.ExecuteForLoadedMatches(stage, _clock, _matches);
        stage.Complete(_clock);

        var quarterFixture = stage.FindFixtureByBracketPairKey("P1")!;
        var quarterMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, quarterFixture);
        quarterMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);
        var origin = stage.FindSlot("T2-S1")!;
        var target = new CascadeReplaceTarget(
            StructureResolutionOccupantTarget.Slot,
            origin.EntryId!.Value.Value,
            "T2-S1",
            null);

        var act = () => CascadeReplace.Execute(competition, stage.Id, target, [stage], new[] { stage }.DrawsByStage(), _matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CascadeReplaceCompleted);
    }

    [Fact]
    public void Cup_tree_release_single_C_form_feed_slot_detaches_scheduled_match()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.Track(
            _matches,
            MaterializeCupFromOccupiedSlots.Execute(
                competition,
                stage,
                stage.DrawsOf(),
                null,
                [],
                _clock,
                [stage],
                new Dictionary<StageId, StageStandingPenalties>(),
                planEntireRound: true));
        CupTreeLot3TestScaffold.Track(
            _matches,
            MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), ["T2-P1"], _matches, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>()));
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P1", _clock, _matches, [stage], 2, 0);
        var quarterFixture = stage.FindFixtureByBracketPairKey("P1")!;
        var quarterMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, quarterFixture);
        var semiFixture = stage.FindFixtureByBracketPairKey("T2-P1")!;
        var semiMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, semiFixture);
        semiMatch.HomeEntryId.Should().NotBeNull();

        var filled = stage.FindSlot("T2-S1")!;
        quarterMatch.InvalidateFinishedResult(_clock);

        var releaseTarget = new ResolutionReleaseTarget(
            StructureResolutionOccupantTarget.Slot,
            filled.EntryId!.Value.Value,
            "T2-S1",
            null);

        var planned = ReleaseResolution.Plan(competition, stage.Id, releaseTarget, [stage], new[] { stage }.DrawsByStage(), _matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
        var result = ReleaseResolution.Execute(competition, stage.Id, releaseTarget, [stage], new[] { stage }.DrawsByStage(), _matches, _clock, new Dictionary<StageId, StageStandingPenalties>());

        result.VersionToken.Should().Be(planned.VersionToken);
        result.DetachedMatches.Should().ContainSingle();
        semiMatch.HomeEntryId.Should().BeNull();
        stage.FindSlot("T2-S1")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Cup_tree_release_definitive_grouped_C_form_feed_slots()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.Track(
            _matches,
            MaterializeCupFromOccupiedSlots.Execute(
                competition,
                stage,
                stage.DrawsOf(),
                null,
                [],
                _clock,
                [stage],
                new Dictionary<StageId, StageStandingPenalties>(),
                planEntireRound: true));
        CupTreeLot3TestScaffold.Track(
            _matches,
            MaterializeCupFromOccupiedSlots.Execute(
                competition,
                stage,
                stage.DrawsOf(),
                null,
                _matches,
                _clock,
                [stage],
                new Dictionary<StageId, StageStandingPenalties>(),
                planEntireRound: true));
        foreach (var pairKey in new[] { "P1", "P2", "P3", "P4" })
        {
            CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
                competition, stage, pairKey, _clock, _matches, [stage], 2, 0);
        }

        foreach (var pairKey in new[] { "P1", "P2" })
        {
            var quarter = CupTreeLot3TestScaffold.MatchForFixture(
                stage,
                _matches,
                stage.FindFixtureByBracketPairKey(pairKey)!);
            quarter.InvalidateFinishedResult(_clock);
        }

        StartStage.ExecuteForLoadedMatches(stage, _clock, _matches);
        var stages = new List<Stage> { stage };
        var summaries = CupTreeLot3TestScaffold.Summaries(_matches);
        var releasable = ResolutionFreshnessDetector
            .Evaluate(competition, stages, stages.DrawsByStage(), summaries, new Dictionary<StageId, StageStandingPenalties>())[stage.Id.Value]
            .Where(occupant =>
                occupant.SourcePathId.StartsWith("C|", StringComparison.Ordinal)
                && occupant is { SlotKey: "T2-S1" or "T2-S2", Releasable: true })
            .ToArray();
        releasable.Should().HaveCountGreaterThanOrEqualTo(2);

        var planned = ReleaseDefinitiveResolutionsUseCase.Plan(
            competition,
            stage.Id,
            stage.Id,
            stages,
            stages.DrawsByStage(),
            _matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        var primary = planned.Releases.Where(row => !row.SideEffect).Select(row => row.SlotKey).ToArray();
        if (primary.Length >= 2)
        {
            var places = primary
                .Take(2)
                .Select(slotKey =>
                {
                    var occupant = releasable.Single(row => row.SlotKey == slotKey);
                    return new DefinitiveResolutionReleasePlace(
                        stage.Id.Value,
                        StructureResolutionOccupantTarget.Slot,
                        occupant.EntryId,
                        slotKey,
                        null);
                })
                .ToArray();
            ReleaseDefinitiveResolutionsUseCase.Execute(
                competition,
                stage.Id,
                stage.Id,
                planned.VersionToken,
                places,
                stages,
                stages.DrawsByStage(),
                _matches,
                _clock,
                new Dictionary<StageId, StageStandingPenalties>());
        }
        else
        {
            foreach (var occupant in releasable.Take(2))
            {
                var releaseTarget = new ResolutionReleaseTarget(
                    StructureResolutionOccupantTarget.Slot,
                    occupant.EntryId,
                    occupant.SlotKey,
                    null);
                ReleaseResolution.Execute(competition, stage.Id, releaseTarget, stages, stages.DrawsByStage(), _matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
            }
        }

        stage.FindSlot("T2-S1")!.EntryId.Should().BeNull();
        stage.FindSlot("T2-S2")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Cascade_stale_version_token_refused_before_execute()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 2, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 2);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P1", _clock, _matches, [stage], 2, 0);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P2", _clock, _matches, [stage], 1, 0);
        CupTreeLot3TestScaffold.Track(
            _matches,
            MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), ["T2-P1"], _matches, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>()));
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "T2-P1", _clock, _matches, [stage], 3, 1);

        var quarterFixture = stage.FindFixtureByBracketPairKey("P1")!;
        var quarterMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, quarterFixture);
        quarterMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);
        var origin = stage.FindSlot("T2-S1")!;
        var target = new CascadeReplaceTarget(
            StructureResolutionOccupantTarget.Slot,
            origin.EntryId!.Value.Value,
            "T2-S1",
            null);
        var stages = new List<Stage> { stage };
        var matches = _matches.ToList();

        var planned = CascadeReplace.Plan(competition, stage.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
        var noise = Match.Create(
            competition.Id,
            stage.Id,
            stage.FindSlot("S3")!.EntryId,
            stage.FindSlot("S4")!.EntryId,
            _clock);
        matches.Add(noise);
        CascadeReplaceVersion.Compute(stages, matches, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>())
            .Should()
            .NotBe(planned.VersionToken, "preview token documents conflict when matches move after Plan");
        var refreshed = CascadeReplace.Plan(competition, stage.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
        var executed = CascadeReplace.Execute(
            competition,
            stage.Id,
            target,
            stages,
            stages.DrawsByStage(),
            matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        executed.VersionToken.Should().Be(refreshed.VersionToken);
        executed.PlayedMatches.Should().BeEquivalentTo(refreshed.PlayedMatches);
    }

    [Fact]
    public void Quarter_corrected_after_semi_played_played_final_downstream_cleared()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureEightTeamThreeRoundCup(_clock);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.MaterializeEntireEntryRound(competition, stage, _clock, _matches, [stage]);
        CupTreeLot3TestScaffold.PlayAllBracketPairsThroughRound(competition, stage, 2, _clock, _matches, [stage]);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "T3-P1", _clock, _matches, [stage], 2, 1);

        var quarterFixture = stage.FindFixtureByBracketPairKey("P1")!;
        var quarterMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, _matches, quarterFixture);
        quarterMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);

        var origin = stage.FindSlot("T2-S1")!;
        var target = new CascadeReplaceTarget(
            StructureResolutionOccupantTarget.Slot,
            origin.EntryId!.Value.Value,
            "T2-S1",
            null);
        var stages = new List<Stage> { stage };
        var matches = _matches.ToList();

        CascadeReplace.Execute(competition, stage.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());

        var finalFixture = stage.FindFixtureByBracketPairKey("T3-P1")!;
        var finalMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, matches, finalFixture);
        finalMatch.Result.Should().BeNull();
        finalMatch.Status.Should().Be(MatchStatus.Scheduled);
        stage.FindSlot("T3-S1")!.EntryId.Should().BeNull();
        stage.FindSlot("S1")!.EntryId.Should().NotBeNull();
    }
}
