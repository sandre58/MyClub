// -----------------------------------------------------------------------
// <copyright file="CupMultiRoundPlaceableA2Tests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class CupMultiRoundPlaceableA2Tests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 5, 15, 0, 0, TimeSpan.Zero));
    private readonly List<Match> _matches = [];

    [Fact]
    public void Quarter_played_on_four_two_one_tree_fills_round_two_via_form_feed()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 3, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition,
            stage,
            "P1",
            _clock,
            _matches,
            [stage],
            2,
            0);

        stage.FindSlot("T2-S1")!.EntryId.Should().NotBeNull();
        stage.FindSlot("T2-S1")!.ResolutionProvenance!.SourcePathId.Should().StartWith("C|");
    }

    [Fact]
    public void Cascade_replay_with_extra_time_penalties_fills_non_placeable_slots_on_four_two_one_tree()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 3, true);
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
        legs.Should().HaveCountGreaterThanOrEqualTo(2);

        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "P2", _clock, _matches, [stage], 2, 0);
        CupTreeLot3TestScaffold.Track(
            _matches,
            MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), ["T2-P1"], _matches, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>()));
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition, stage, "T2-P1", _clock, _matches, [stage], 1, 0);

        legs[1].CorrectMatchResult(
            new MatchResult(
                ResultType.Played,
                legs[1].Result!.Score,
                true,
                new PenaltyShootoutScore(4, 5)),
            _clock);

        var target = new CascadeReplaceTarget(
            StructureResolutionOccupantTarget.Slot,
            stage.FindSlot("T2-S1")!.EntryId!.Value.Value,
            "T2-S1",
            null);
        var stages = new List<Stage> { stage };
        var matches = _matches.ToList();

        CascadeReplace.Execute(competition, stage.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());

        var quarterMatch = CupTreeLot3TestScaffold.MatchForFixture(stage, matches, fixture);
        var p2Fixture = stage.FindFixtureByBracketPairKey("P2")!;
        var p2Match = CupTreeLot3TestScaffold.MatchForFixture(stage, matches, p2Fixture);

        stage.FindSlot("T2-S1")!.EntryId.Should().NotBeNull();
        stage.FindSlot("T2-S1")!.EntryId.Should().Be(quarterMatch.HomeEntryId);
        stage.FindSlot("T2-S2")!.EntryId.Should().Be(p2Match.HomeEntryId);
        stage.FindSlot("PF-S1")!.EntryId.Should().BeNull();
        stage.FindSlot("T3-S1")!.EntryId.Should().BeNull();
    }
}
