// -----------------------------------------------------------------------
// <copyright file="ResolutionFreshnessDetectorCupFormFeedTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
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
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, thirdPlace: false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        var matches = new List<Match>();
        PrepareStage.Execute(stage, [stage], _clock);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P1", _clock, matches, [stage], homeGoals: 1, awayGoals: 0);

        var slot = ResolutionFreshnessDetector
            .Inspect(competition, [stage], CupTreeLot3TestScaffold.Summaries(matches))
            .Single(assessment => assessment.SlotKey == "T2-S1");

        slot.SourcePathId.Should().StartWith("C|");
        slot.State.Should().Be(StructureResolutionFreshness.AJour);
        slot.Kind.Should().Be(ResolutionProvenanceKind.Progression);
    }

    [Fact]
    public void Source_correction_marks_C_form_slot_stale_with_replay()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, thirdPlace: false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        var matches = new List<Match>();
        PrepareStage.Execute(stage, [stage], _clock);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P1", _clock, matches, [stage], homeGoals: 2, awayGoals: 0);

        var fixture = stage.FindFixtureByBracketPairKey("P1")!;
        var match = CupTreeLot3TestScaffold.MatchForFixture(stage, matches, fixture);
        match.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 2)), _clock);

        var slot = ResolutionFreshnessDetector
            .Inspect(competition, [stage], CupTreeLot3TestScaffold.Summaries(matches))
            .Single(assessment => assessment.SlotKey == "T2-S1");

        slot.State.Should().Be(StructureResolutionFreshness.Perime);
        slot.Cause.Should().Be(StructureResolutionStalenessCause.ResultatAmont);
        slot.ReplayEntryId.Should().Be(match.AwayEntryId!.Value.Value);
    }

    [Fact(Skip = "Cup form feeds without a resolved intra-phase occupant are not listed until progression applies; MatchNonJoue on C| is covered once deferred fill lands.")]
    public void Unplayed_feed_source_is_indeterminate_match_non_joue()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, thirdPlace: false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        var matches = new List<Match>();
        PrepareStage.Execute(stage, [stage], _clock);
        CupTreeLot3TestScaffold.MaterializeEntireEntryRound(competition, stage, _clock, matches, [stage]);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P1", _clock, matches, [stage], homeGoals: 1, awayGoals: 0);

        var assessments = ResolutionFreshnessDetector.Inspect(
            competition,
            [stage],
            CupTreeLot3TestScaffold.Summaries(matches));
        var cupFormIndeterminate = assessments
            .Where(assessment =>
                assessment.SourcePathId.StartsWith("C|", StringComparison.Ordinal)
                && assessment.State == StructureResolutionFreshness.Indetermine
                && assessment.IndeterminacyCause == StructureResolutionIndeterminacyCause.MatchNonJoue)
            .ToArray();
        cupFormIndeterminate.Should().NotBeEmpty();
        cupFormIndeterminate
            .Should()
            .Contain(assessment => assessment.SourcePathId.Contains("|P2|", StringComparison.Ordinal));
    }
}
