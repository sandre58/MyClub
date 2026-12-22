// -----------------------------------------------------------------------
// <copyright file="CupTreeLot4ReadTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

/// <summary>
/// Lot 4 — cup-tree read surfaces (structure, schematic, overview, attention).
/// </summary>
public sealed class CupTreeLot4ReadTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(8, 4, true, 16)]
    [InlineData(12, 3, false, 24)]
    public void Structure_hub_compositionCapacity_uses_cup_shape_entry_places(
        int firstRound,
        int roundCount,
        bool thirdPlace,
        int expectedPlaces)
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, firstRound, roundCount, thirdPlace);
        var view = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Single();

        hub.CompositionCapacity.Should().Be(expectedPlaces);
        hub.CupShape.Should().NotBeNull();
        hub.CupShape!.FirstRoundConfrontations.Should().Be(firstRound);
        hub.CupShape.RoundCount.Should().Be(roundCount);
        hub.CupShape.ThirdPlace.Should().Be(thirdPlace);
        hub.RoundCount.Should().Be(stage.Rounds.Count);
    }

    [Fact]
    public void Structure_hub_mono_round_without_shape_keeps_legacy_compositionCapacity()
    {
        var competition = CreateCompetition.Execute("Mono", _clock);
        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(8), _clock, [], TestStageDraws.Empty).Stage;

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();

        hub.CupShape.Should().BeNull();
        hub.CompositionCapacity.Should().Be(8);
    }

    [Fact]
    public void Schematic_8_4_2_1_third_place_pairs_use_form_round_order_and_feed_wires()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 8, 4, true);
        var schematic = StageSchematicAssembler.Assemble(stage, stage.DrawsOf(), competition, [stage], new Dictionary<StageId, StageStandingPenalties>());

        schematic.CupShape.Should().NotBeNull();
        schematic.FeedWires.Should().NotBeNullOrEmpty();
        schematic.FeedWires!.Should().Contain(wire =>
            wire.SourcePairKey.StartsWith('T')
            && wire.TargetSlotKey.StartsWith("PF-", StringComparison.Ordinal)
            && wire.Outcome == ProgressionOutcome.Loser);

        var finalCase = schematic.Cases.First(c => c.FormPosition.SlotKey is "T4-S1" or "T4-S2");
        var thirdPlaceCase = schematic.Cases.First(c => c.FormPosition.SlotKey is "PF-S1" or "PF-S2");
        finalCase.FormPosition.RoundOrder.Should().BeLessThan(thirdPlaceCase.FormPosition.RoundOrder!.Value);
        finalCase.FormPosition.RoundName.Should().NotBe(
            schematic.Cases.Single(c => c.FormPosition.SlotKey == "S1").FormPosition.RoundName);
    }

    [Fact]
    public void Schematic_12_6_3_projects_all_round_numbers()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 12, 3, false);
        var schematic = StageSchematicAssembler.Assemble(stage, stage.DrawsOf(), competition, [stage], new Dictionary<StageId, StageStandingPenalties>());

        var roundOrders = schematic.Cases
            .Where(c => c.FormPosition.RoundOrder is not null)
            .Select(c => c.FormPosition.RoundOrder!.Value)
            .Distinct()
            .Order()
            .ToArray();

        roundOrders.Should().Equal(0, 1, 2);
    }

    [Fact]
    public void Structure_progression_intent_round_from_bracket_pair_on_12_6_3_draft()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 12, 3, false);
        var peer = CupTreeLot3TestScaffold.CreatePeer(competition, _clock);
        CupTreeLot3TestScaffold.WireTerminalSortiesToPeer(competition, stage, peer, _clock);

        var terminalRound = stage.Rounds.Single(r => r.CupTreeRoundNumber == 3);
        var hub = StructureViewAssembler.Assemble(competition, [stage, peer], new[] { stage, peer }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages
            .Single(h => h.StageId == stage.Id.Value);

        hub.ProgressionIntents.Should().ContainSingle();
        hub.ProgressionIntents![0].RoundId.Should().Be(terminalRound.Id.Value);
    }

    [Fact]
    public void Attention_and_overview_expose_apply_progression_after_finished_round_one_confrontation()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var matches = new List<Match>();
        CupTreeLot3TestScaffold.Track(
            matches,
            MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), ["P1"], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>()));

        _ = stage.FindFixtureByBracketPairKey("P1")!;
        var match = matches.Single();
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);

        var summaries = CupTreeLot3TestScaffold.Summaries(matches);
        var attention = NeedsAttentionAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), summaries, new Dictionary<StageId, StageStandingPenalties>());
        attention.Items.Should().Contain(item =>
            item.Source == NeedsAttentionAssembler.SourceProgressionPending);

        var overview = OverviewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), summaries, new Dictionary<StageId, StageSchedule>(), new Dictionary<StageId, StageStandingPenalties>());
        overview.AvailableActions.Should().Contain(action =>
            action.Code == OverviewAssembler.ActionApplyProgression);

        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition,
            stage,
            "P1",
            _clock,
            matches,
            [stage],
            2,
            0);

        var after = NeedsAttentionAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            CupTreeLot3TestScaffold.Summaries(matches),
            new Dictionary<StageId, StageStandingPenalties>());
        after.Items.Should().NotContain(item =>
            item.Source == NeedsAttentionAssembler.SourceProgressionPending
            && item.TargetType == "Fixture");
    }

    [Fact]
    public void Structure_materialize_rows_flag_round2_ineligible_until_round1_materialized()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        var round2Row = hub.Materialize!.Confrontations.Single(row => row.Key == "T2-P1");
        round2Row.CupTreeRoundNumber.Should().Be(2);
        round2Row.Eligible.Should().BeFalse();

        MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), null, [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>(), planEntireRound: true);
        hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        hub.Materialize!.Confrontations.Single(row => row.Key == "T2-P1").Eligible.Should().BeTrue();
    }

    [Fact]
    public void Overview_natural_progression_prefers_apply_progression_over_materialize_on_4_by_3_tree()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 3, true);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var matches = new List<Match>();
        CupTreeLot3TestScaffold.Track(
            matches,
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

        var fixture = stage.FindFixtureByBracketPairKey("P1")!;
        var match = matches.Single(m => fixture.MatchIds.Contains(m.Id));
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);

        var summaries = CupTreeLot3TestScaffold.Summaries(matches);
        var overview = OverviewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), summaries, new Dictionary<StageId, StageSchedule>(), new Dictionary<StageId, StageStandingPenalties>());
        overview.AvailableActions.Should().Contain(action =>
            action.Code == OverviewAssembler.ActionApplyProgression);
        overview.AvailableActions.Should().Contain(action =>
            action.Code == OverviewAssembler.ActionMaterializeFromOccupiedSlots);
        overview.NaturalProgression!.Code.Should().Be(OverviewAssembler.ActionApplyProgression);
    }

    [Fact]
    public void Structure_materialize_third_place_ineligible_until_both_semis_materialized()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 3, true);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), null, [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>(), planEntireRound: true);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        hub.Materialize!.Confrontations.Single(row => row.Key == "PF-P1").Eligible.Should().BeFalse();
    }

    [Fact]
    public void Confrontation_segments_follow_form_round_order_not_final_first_list()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 8, 4, true);
        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        hub.ConfrontationSegments.Should().NotBeNull();

        var sortOrders = hub.ConfrontationSegments!
            .SelectMany(segment => segment.Rounds)
            .Select(round => round.SortOrder)
            .ToArray();

        sortOrders.Should().BeInAscendingOrder();
        hub.ConfrontationSegments!
            .SelectMany(segment => segment.Rounds)
            .First()
            .RoundId
            .Should()
            .Be(stage.Rounds.Single(r => r.CupTreeRoundNumber == 1).Id.Value);
    }
}
