// -----------------------------------------------------------------------
// <copyright file="ResolutionFreshnessDetectorCupFormFeedTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Application.Tests.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class ResolutionFreshnessDetectorCupFormFeedTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Intra_phase_feed_is_current_right_after_progression()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        var matches = new List<Match>();
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P1", _clock, matches, [stage], 1, 0);

        var slot = ResolutionFreshnessDetector
            .Inspect(competition, [stage], new[] { stage }.DrawsByStage(), CupTreeLot3TestScaffold.Summaries(matches), new Dictionary<StageId, StageStandingPenalties>())
            .Single(assessment => assessment.SlotKey == "T2-S1");

        slot.SourcePathId.Should().StartWith("C|");
        slot.State.Should().Be(StructureResolutionFreshness.AJour);
        slot.Kind.Should().Be(ResolutionProvenanceKind.Progression);
    }

    [Fact]
    public void Source_correction_marks_C_form_slot_stale_with_replay()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        var matches = new List<Match>();
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P1", _clock, matches, [stage], 2, 0);

        var fixture = stage.FindFixtureByBracketPairKey("P1")!;
        var match = CupTreeLot3TestScaffold.MatchForFixture(stage, matches, fixture);
        match.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 2)), _clock);

        var slot = ResolutionFreshnessDetector
            .Inspect(competition, [stage], new[] { stage }.DrawsByStage(), CupTreeLot3TestScaffold.Summaries(matches), new Dictionary<StageId, StageStandingPenalties>())
            .Single(assessment => assessment.SlotKey == "T2-S1");

        slot.State.Should().Be(StructureResolutionFreshness.Perime);
        slot.Cause.Should().Be(StructureResolutionStalenessCause.ResultatAmont);
        slot.ReplayEntryId.Should().Be(match.AwayEntryId!.Value.Value);
    }

    [Fact]
    public void Unplayed_feed_source_is_indeterminate_match_non_joue()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        var matches = new List<Match>();
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.MaterializeEntireEntryRound(competition, stage, _clock, matches, [stage]);
        foreach (var pairKey in new[] { "P1", "P2" })
        {
            CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
                competition, stage, pairKey, _clock, matches, [stage], 1, 0);
        }

        var quarter = CupTreeLot3TestScaffold.MatchForFixture(
            stage,
            matches,
            stage.FindFixtureByBracketPairKey("P2")!);
        quarter.InvalidateFinishedResult(_clock);

        var slot = ResolutionFreshnessDetector
            .Inspect(competition, [stage], new[] { stage }.DrawsByStage(), CupTreeLot3TestScaffold.Summaries(matches), new Dictionary<StageId, StageStandingPenalties>())
            .Single(assessment => assessment.SlotKey == "T2-S2");

        slot.SourcePathId.Should().StartWith("C|");
        slot.SourcePathId.Should().Contain("|P2|");
        slot.State.Should().Be(StructureResolutionFreshness.Indetermine);
        slot.IndeterminacyCause.Should().Be(StructureResolutionIndeterminacyCause.MatchNonJoue);
    }
}
