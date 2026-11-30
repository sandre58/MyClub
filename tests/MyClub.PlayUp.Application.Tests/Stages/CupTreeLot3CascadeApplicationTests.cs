// -----------------------------------------------------------------------
// <copyright file="CupTreeLot3CascadeApplicationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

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
        var (competition, stage) = ConfigureCupTree(4, 2, thirdPlace: false);
        FillEntryRoundSlots(competition, stage, 4);
        PrepareStage.Execute(stage, [stage], _clock);
        PlayAndApplyIntraPhase(competition, stage, "P1", homeGoals: 2, awayGoals: 0);
        var semiSlot = stage.FindSlot("T2-S1")!;
        semiSlot.EntryId.Should().NotBeNull();
        semiSlot.ResolutionProvenance!.SourcePathId.Should().StartWith("C|");

        var fixture = stage.FindFixtureByBracketPairKey("P1")!;
        var quarterMatch = MatchForFixture(stage, fixture);
        quarterMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);

        var assessments = ResolutionFreshnessDetector.Inspect(
            competition,
            [stage],
            Summaries([quarterMatch]));
        assessments.Should().Contain(assessment =>
            assessment.SlotKey == "T2-S1"
            && assessment.State == StructureResolutionFreshness.Perime
            && assessment.ReplayEntryId != null);
    }

    [Fact]
    public void Quarter_corrected_after_semi_played_cascade_replaces_semi_releases_final_and_rotates_token()
    {
        var (competition, stage) = ConfigureCupTree(2, 2, thirdPlace: false);
        FillEntryRoundSlots(competition, stage, 2);
        PrepareStage.Execute(stage, [stage], _clock);
        PlayAndApplyIntraPhase(competition, stage, "P1", homeGoals: 2, awayGoals: 0);
        PlayAndApplyIntraPhase(competition, stage, "P2", homeGoals: 1, awayGoals: 0);
        Track(MaterializeCupFromOccupiedSlots.Execute(competition, stage, ["T2-P1"], _matches, _clock, [stage]));
        PlayAndApplyIntraPhase(competition, stage, "T2-P1", homeGoals: 3, awayGoals: 1);

        var quarterFixture = stage.FindFixtureByBracketPairKey("P1")!;
        var quarterMatch = MatchForFixture(stage, quarterFixture);
        var semiFixture = stage.FindFixtureByBracketPairKey("T2-P1")!;
        var semiMatch = MatchForFixture(stage, semiFixture);
        quarterMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);

        var origin = stage.FindSlot("T2-S1")!;
        var target = new CascadeReplaceTarget(
            StructureResolutionOccupantTarget.Slot,
            origin.EntryId!.Value.Value,
            "T2-S1",
            null);
        var stages = new List<Stage> { stage };
        var matches = _matches.ToList();
        var tokenBefore = CascadeReplaceVersion.Compute(stages, matches);

        var planned = CascadeReplace.Plan(competition, stage.Id, target, stages, matches, _clock);
        planned.PlayedMatches.Should().Contain(row => row.MatchId == semiMatch.Id.Value);

        CascadeReplace.Execute(competition, stage.Id, target, stages, matches, _clock);

        semiMatch.Status.Should().Be(MatchStatus.Scheduled);
        semiMatch.Result.Should().BeNull();
        stage.FindSlot("T2-S1")!.EntryId.Should().Be(quarterMatch.AwayEntryId);
        semiMatch.Result.Should().BeNull();
        stage.FindSlot("S1")!.EntryId.Should().NotBeNull();
        CascadeReplaceVersion.Compute(stages, matches).Should().NotBe(tokenBefore);
        planned.VersionToken.Should().Be(tokenBefore);

        var replay = ResolutionFreshnessDetector.Inspect(competition, stages, Summaries(matches));
        replay.Should().Contain(assessment =>
            assessment.SlotKey == "T2-S1" && assessment.State == StructureResolutionFreshness.AJour);
    }

    [Fact]
    public void Round1_slot_occupancy_unchanged_after_intra_phase_cascade()
    {
        var (competition, stage) = ConfigureCupTree(4, 2, thirdPlace: false);
        FillEntryRoundSlots(competition, stage, 4);
        var round1Before = stage.Slots
            .Where(slot => slot.SlotKey.StartsWith('S', StringComparison.Ordinal))
            .ToDictionary(slot => slot.SlotKey, slot => slot.EntryId);
        PrepareStage.Execute(stage, [stage], _clock);
        PlayAndApplyIntraPhase(competition, stage, "P1", homeGoals: 2, awayGoals: 0);
        PlayAndApplyIntraPhase(competition, stage, "P2", homeGoals: 0, awayGoals: 1);

        var quarterMatch = MatchForFixture(stage, stage.FindFixtureByBracketPairKey("P1")!);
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
            _matches,
            _clock);

        foreach (var (key, entry) in round1Before)
        {
            stage.FindSlot(key)!.EntryId.Should().Be(entry);
        }
    }

    private static Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> Summaries(IReadOnlyList<Match> matches) =>
        matches
            .GroupBy(match => match.StageId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<MatchSummaryRow>)[
                    .. group.Select(match => new MatchSummaryRow(
                        match.Id,
                        match.StageId,
                        match.Status,
                        match.HomeEntryId,
                        match.AwayEntryId,
                        match.Result,
                        match.HasObservedLive))
                ]);

    private Match MatchForFixture(Stage stage, Fixture fixture) =>
        _matches
            .Where(match => fixture.Attachments.Any(attachment => attachment.MatchId.Equals(match.Id)))
            .OrderBy(match => fixture.Attachments.First(a => a.MatchId.Equals(match.Id)).LegIndex)
            .First();

    private (Competition Competition, Stage Stage) ConfigureCupTree(
        int firstRoundConfrontations,
        int roundCount,
        bool thirdPlace)
    {
        var competition = CreateCompetition.Execute("CupTree-Lot3", _clock);
        var configured = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(firstRoundConfrontations, roundCount, thirdPlace),
            _clock,
            []);
        var stage = configured.Stage;
        stage.ReplaceRegulation(
            stage.Regulation.WithTieFormat(SampleRegulations.KnockoutTieDecidable()),
            _clock);
        return (competition, stage);
    }

    private void FillEntryRoundSlots(Competition competition, Stage stage, int firstRoundConfrontations)
    {
        var slotCount = firstRoundConfrontations * 2;
        var entries = new List<EntryId>(slotCount);
        for (var i = 0; i < slotCount; i++)
        {
            entries.Add(competition.AddEntry(TeamId.New(), $"Team {i + 1}", _clock).Id);
        }

        stage.ReplaceAffectationAuthoring(entries, _clock);
        for (var i = 0; i < slotCount; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i], _clock);
        }
    }

    private MaterializeCupFromOccupiedSlotsResult Track(MaterializeCupFromOccupiedSlotsResult result)
    {
        _matches.AddRange(result.CreatedMatches);
        return result;
    }

    private void PlayAndApplyIntraPhase(
        Competition competition,
        Stage stage,
        string pairKey,
        int homeGoals,
        int awayGoals)
    {
        if (stage.FindFixtureByBracketPairKey(pairKey) is null)
        {
            var materialized = MaterializeCupFromOccupiedSlots.Execute(
                competition,
                stage,
                [pairKey],
                _matches,
                _clock,
                [stage]);
            _matches.AddRange(materialized.CreatedMatches);
        }

        var fixture = stage.FindFixtureByBracketPairKey(pairKey)!;
        var match = _matches
            .Where(row => fixture.Attachments.Any(attachment => attachment.MatchId.Equals(row.Id)))
            .OrderBy(row => fixture.Attachments.First(a => a.MatchId.Equals(row.Id)).LegIndex)
            .First();
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(homeGoals, awayGoals)), _clock);
        var coherence = _matches.Where(row => row.StageId.Equals(stage.Id)).ToArray();
        var legMatches = coherence
            .Where(row => fixture.Attachments.Any(attachment => attachment.MatchId.Equals(row.Id)))
            .OrderBy(row => fixture.Attachments.First(a => a.MatchId.Equals(row.Id)).LegIndex)
            .ToArray();
        ApplyProgressionOutcome.Execute(stage, fixture.Id, legMatches, [stage], _clock, coherence);
    }
}
