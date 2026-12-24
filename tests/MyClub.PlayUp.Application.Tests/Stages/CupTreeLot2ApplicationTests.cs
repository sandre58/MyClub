// -----------------------------------------------------------------------
// <copyright file="CupTreeLot2ApplicationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Stages.Events;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Lot 2 — multi-round cup tree materialization, intra-phase progression, lifecycle, and sorties.
/// </summary>
public sealed class CupTreeLot2ApplicationTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 30, 16, 0, 0, TimeSpan.Zero));
    private readonly List<Match> _matches = [];

    [Fact]
    public void MaterializeCupFromOccupiedSlots_attaches_fixtures_by_CupTreeRoundNumber_8_4_2_1()
    {
        var (competition, stage) = ConfigureCupTree(8, 4, false);
        FillEntryRoundSlots(competition, stage, 8);

        var round1 = RequireRound(stage, 1);
        var round2 = RequireRound(stage, 2);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        Track(MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), ["P1"], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>()));
        var p1Fixture = stage.FindFixtureByBracketPairKey("P1")!;
        round1.Fixtures.Should().Contain(p1Fixture);
        round2.Fixtures.Should().BeEmpty();

        PlayAndApplyIntraPhase(competition, stage, "P1", 2, 1);
        PlayAndApplyIntraPhase(competition, stage, "P2", 1, 0);
        PlayAndApplyIntraPhase(competition, stage, "P3", 3, 1);
        PlayAndApplyIntraPhase(competition, stage, "P4", 3, 2);
        PlayAndApplyIntraPhase(competition, stage, "P5", 1, 0);
        PlayAndApplyIntraPhase(competition, stage, "P6", 4, 2);
        PlayAndApplyIntraPhase(competition, stage, "P7", 2, 0);
        PlayAndApplyIntraPhase(competition, stage, "P8", 2, 1);

        var round1FixtureCount = round1.Fixtures.Count;
        var materializedRound2 = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["T2-P1"],
            _matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        materializedRound2.CreatedMatches.Should().ContainSingle();
        round1.Fixtures.Should().HaveCount(round1FixtureCount);
        var round2Fixture = round2.Fixtures.Should().ContainSingle().Subject;
        round2Fixture.BracketPairKey.Should().Be("T2-P1");
        round1.Fixtures.Should().NotContain(round2Fixture);
    }

    [Fact]
    public void ApplyProgressionOutcome_fills_deferred_round2_slots_after_round1_decision()
    {
        var (competition, stage) = ConfigureCupTree(4, 2, false);
        FillEntryRoundSlots(competition, stage, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var (_, match) = PlayAndApplyIntraPhase(competition, stage, "P1", 2, 0);
        var winner = match.HomeEntryId!;
        stage.FindSlot("T2-S1")!.EntryId.Should().Be(winner);

        var (_, match2) = PlayAndApplyIntraPhase(competition, stage, "P2", 0, 1);
        stage.FindSlot("T2-S2")!.EntryId.Should().Be(match2.AwayEntryId);

        var round2Pair = stage.BracketPairs.Single(p => p.PairKey == "T2-P1");
        stage.FindSlot(round2Pair.SlotAKey)!.EntryId.Should().NotBeNull();
        stage.FindSlot(round2Pair.SlotBKey)!.EntryId.Should().NotBeNull();
    }

    [Fact]
    public void ApplyProgressionOutcome_semi_final_losers_fill_third_place_slots_8_4_with_third()
    {
        var (competition, stage) = ConfigureCupTree(8, 4, true);
        FillEntryRoundSlots(competition, stage, 8);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        foreach (var pairKey in new[] { "P1", "P2", "P3", "P4", "P5", "P6", "P7", "P8" })
        {
            PlayAndApplyIntraPhase(competition, stage, pairKey, 2, 0);
        }

        foreach (var pairKey in new[] { "T2-P1", "T2-P2", "T2-P3", "T2-P4" })
        {
            PlayAndApplyIntraPhase(competition, stage, pairKey, 3, 1);
        }

        foreach (var pairKey in new[] { "T3-P1", "T3-P2" })
        {
            PlayAndApplyIntraPhase(competition, stage, pairKey, 1, 0);
        }

        stage.FindSlot("PF-S1")!.EntryId.Should().Be(_matches[^2].AwayEntryId);
        stage.FindSlot("PF-S2")!.EntryId.Should().Be(_matches[^1].AwayEntryId);
        MaterializeCupFromOccupiedSlots.Execute(
                competition,
                stage,
                stage.DrawsOf(),
                ["PF-P1"],
                _matches,
                _clock,
                [stage],
                new Dictionary<StageId, StageStandingPenalties>())
            .CreatedMatches.Should()
            .ContainSingle();
    }

    [Fact]
    public void MaterializeCupFromOccupiedSlots_two_leg_default_single_leg_final_per_round_tie_format()
    {
        var (competition, stage) = ConfigureCupTree(4, 2, false);
        FillEntryRoundSlots(competition, stage, 4);
        var twoLeg = new TieFormat(TieFormat.TwoLegs, true);
        var singleLeg = SampleRegulations.KnockoutTieDecidable();
        stage.ReplaceRegulation(stage.Regulation.WithTieFormat(twoLeg), _clock);
        var finaleRound = RequireRound(stage, 2);
        ReplaceRoundTieFormat.Execute(stage, competition, finaleRound.Id, singleLeg, [], _clock);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var round1 = RequireRound(stage, 1);
        var created = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        created.CreatedMatches.Should().HaveCount(2);
        CupConfrontationMaterializer.ExpectedLegsForRound(stage, round1).Should().Be(TieFormat.TwoLegs);

        Track(created);
        PlayAndApplyIntraPhase(competition, stage, "P1", 2, 0, 0, 1);
        PlayAndApplyIntraPhase(competition, stage, "P2", 1, 0);
        PlayAndApplyIntraPhase(competition, stage, "P3", 2, 0, 1);
        PlayAndApplyIntraPhase(competition, stage, "P4", 3, 1);

        var finalMaterialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["T2-P1"],
            _matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        finalMaterialized.CreatedMatches.Should().ContainSingle();
        CupConfrontationMaterializer.ExpectedLegsForRound(stage, finaleRound).Should().Be(TieFormat.SingleLeg);
    }

    [Fact]
    public void MaterializeCupFromOccupiedSlots_third_place_round_respects_TieFormat_override()
    {
        var (competition, stage) = ConfigureCupTree(8, 4, true);
        FillEntryRoundSlots(competition, stage, 8);
        stage.ReplaceRegulation(
            stage.Regulation.WithTieFormat(new TieFormat(TieFormat.TwoLegs, true)),
            _clock);
        var thirdPlaceRound = RequireRound(stage, CupShape.ThirdPlaceRoundNumber);
        var overrideTie = SampleRegulations.KnockoutTieDecidable();
        ReplaceRoundTieFormat.Execute(stage, competition, thirdPlaceRound.Id, overrideTie, [], _clock);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        CompleteThroughSemiFinals(competition, stage);
        stage.FindSlot("PF-S1")!.EntryId.Should().NotBeNull();
        stage.FindSlot("PF-S2")!.EntryId.Should().NotBeNull();

        var created = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["PF-P1"],
            _matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        created.CreatedMatches.Should().ContainSingle();
        CupConfrontationMaterializer.ExpectedLegsForRound(stage, thirdPlaceRound).Should().Be(TieFormat.SingleLeg);
    }

    [Fact]
    public void ReplaceStageProgressionRules_rejects_winner_sortie_from_intermediate_on_4_3_tree()
    {
        var (competition, stage) = ConfigureCupTree(4, 3, false);
        var peer = Stage.Create(competition.Id, new StageName("Peer"), SampleRegulations.Standard(), _clock);
        competition.AddStage(peer.Id, _clock);
        var intermediateRound = RequireRound(stage, 2);

        var act = () => ReplaceStageProgressionRules.Execute(
            stage,
            [
                new ProgressionIntentSpec(
                    null,
                    1,
                    intermediateRound.Id,
                    ProgressionOutcome.Winner,
                    peer.Id)
            ],
            _clock,
            CompetitionInboundFeeds.CompetitionOwning(_clock, stage, peer),
            [stage, peer],
            new[] { stage, peer }.DrawsByStage());

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(RulesErrorCodes.ProgressionRulesInvalid);
    }

    [Fact]
    public void ReplaceStageProgressionRules_accepts_winner_sortie_from_terminal_on_4_3_tree()
    {
        var (competition, stage) = ConfigureCupTree(4, 3, false);
        var peer = Stage.Create(competition.Id, new StageName("Peer"), SampleRegulations.Standard(), _clock);
        competition.AddStage(peer.Id, _clock);
        var terminalRound = RequireRound(stage, 3);

        var act = () => ReplaceStageProgressionRules.Execute(
            stage,
            [
                new ProgressionIntentSpec(
                    null,
                    1,
                    terminalRound.Id,
                    ProgressionOutcome.Winner,
                    peer.Id)
            ],
            _clock,
            CompetitionInboundFeeds.CompetitionOwning(_clock, stage, peer),
            [stage, peer],
            new[] { stage, peer }.DrawsByStage());

        act.Should().NotThrow();
    }

    [Fact]
    public void ReplaceStageProgressionRules_accepts_winner_sortie_from_finale_only_on_8_4_2_1_with_third()
    {
        var (competition, stage) = ConfigureCupTree(8, 4, true);
        var peer = Stage.Create(competition.Id, new StageName("Peer"), SampleRegulations.Standard(), _clock);
        competition.AddStage(peer.Id, _clock);
        var finalRound = RequireRound(stage, 4);

        var actWinner = () => ReplaceStageProgressionRules.Execute(
            stage,
            [
                new ProgressionIntentSpec(
                    null,
                    1,
                    finalRound.Id,
                    ProgressionOutcome.Winner,
                    peer.Id)
            ],
            _clock,
            CompetitionInboundFeeds.CompetitionOwning(_clock, stage, peer),
            [stage, peer],
            new[] { stage, peer }.DrawsByStage());
        actWinner.Should().NotThrow();

        var semiRound = RequireRound(stage, 3);
        var actSemiWinner = () => ReplaceStageProgressionRules.Execute(
            stage,
            [
                new ProgressionIntentSpec(
                    null,
                    2,
                    semiRound.Id,
                    ProgressionOutcome.Winner,
                    peer.Id)
            ],
            _clock,
            CompetitionInboundFeeds.CompetitionOwning(_clock, stage, peer),
            [stage, peer],
            new[] { stage, peer }.DrawsByStage());
        actSemiWinner.Should().Throw<DomainException>()
            .Which.Code.Should().Be(RulesErrorCodes.ProgressionRulesInvalid);
    }

    [Fact]
    public void ReplaceStageProgressionRules_accepts_winner_sortie_from_last_round_on_12_6_3_tree()
    {
        var (competition, stage) = ConfigureCupTree(12, 3, false);
        var peer = Stage.Create(competition.Id, new StageName("Peer"), SampleRegulations.Standard(), _clock);
        competition.AddStage(peer.Id, _clock);
        var terminalRound = RequireRound(stage, 3);

        var act = () => ReplaceStageProgressionRules.Execute(
            stage,
            [
                new ProgressionIntentSpec(
                    null,
                    1,
                    terminalRound.Id,
                    ProgressionOutcome.Winner,
                    peer.Id)
            ],
            _clock,
            CompetitionInboundFeeds.CompetitionOwning(_clock, stage, peer),
            [stage, peer],
            new[] { stage, peer }.DrawsByStage());

        act.Should().NotThrow();
    }

    [Fact]
    public void PrepareStage_succeeds_on_cup_tree_without_outbound_sorties()
    {
        var (competition, stage) = ConfigureCupTree(8, 4, true);
        FillEntryRoundSlots(competition, stage, 8);

        var act = () => PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        act.Should().NotThrow();
        stage.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void ReplaceStageProgressionRules_allows_loser_sortie_from_intermediate_round()
    {
        var (competition, stage) = ConfigureCupTree(4, 2, false);
        FillEntryRoundSlots(competition, stage, 4);
        var peer = Stage.Create(competition.Id, new StageName("Consolation"), SampleRegulations.Standard(), _clock);
        competition.AddStage(peer.Id, _clock);
        var entryRound = RequireRound(stage, 1);

        var act = () => ReplaceStageProgressionRules.Execute(
            stage,
            [
                new ProgressionIntentSpec(
                    null,
                    1,
                    entryRound.Id,
                    ProgressionOutcome.Loser,
                    peer.Id)
            ],
            _clock,
            CompetitionInboundFeeds.CompetitionOwning(_clock, stage, peer),
            [stage, peer],
            new[] { stage, peer }.DrawsByStage());

        act.Should().NotThrow();
        PrepareStage.Execute(stage, new[] { stage, peer }.DrawsByStage(), [stage, peer], _clock);
        stage.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void PrepareStage_and_StartStage_with_entry_round_full_later_rounds_empty_12_6_3()
    {
        var (competition, stage) = ConfigureCupTree(12, 3, false);
        FillEntryRoundSlots(competition, stage, 12);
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
        Track(materialized);
        var summaries = StageStartReadinessGuard.ToSummaryRows(_matches);
        RequireRound(stage, 2).Fixtures.Should().BeEmpty();
        RequireRound(stage, 3).Fixtures.Should().BeEmpty();

        StageStartReadinessGuard.EnsureReadyToStart(stage, stage.DrawsOf(), competition, summaries, [stage], new Dictionary<StageId, StageStandingPenalties>());
        StartCupStage(stage);
        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void PrepareStage_and_StartStage_with_entry_round_full_later_rounds_empty_8_4_with_third()
    {
        var (competition, stage) = ConfigureCupTree(8, 4, true);
        FillEntryRoundSlots(competition, stage, 8);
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
        Track(materialized);
        stage.FindFixtureByBracketPairKey("PF-P1").Should()
            .BeNull("third place waits until semi-finals are materialized");
        var summaries = StageStartReadinessGuard.ToSummaryRows(_matches);

        StageStartReadinessGuard.EnsureReadyToStart(stage, stage.DrawsOf(), competition, summaries, [stage], new Dictionary<StageId, StageStandingPenalties>());
        StartCupStage(stage);
        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void MaterializeCupFromOccupiedSlots_materializes_round2_after_start_with_only_round1_8_4()
    {
        var (competition, stage) = ConfigureCupTree(8, 4, false);
        FillEntryRoundSlots(competition, stage, 8);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        Track(MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true));
        var round1FixtureCount = RequireRound(stage, 1).Fixtures.Count;
        RequireRound(stage, 2).Fixtures.Should().BeEmpty();

        StartCupStage(stage);
        stage.Status.Should().Be(StageStatus.Running);
        var actShape = () => ReplaceCupShape.Execute(
            competition,
            stage,
            stage.CupShape!.RoundCount,
            stage.CupShape.ThirdPlaceEnabled,
            _clock,
            [stage]);
        actShape.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);

        var materialized = Track(MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            _matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true));

        materialized.CreatedMatches.Should().HaveCount(4);
        RequireRound(stage, 1).Fixtures.Should().HaveCount(round1FixtureCount);
        RequireRound(stage, 2).Fixtures.Should().HaveCount(4);
        RequireRound(stage, 3).Fixtures.Should().BeEmpty();
    }

    [Fact]
    public void ReplaceCupShape_on_a_running_stage_reports_the_locked_stage_before_an_impossible_shape()
    {
        var (competition, stage) = ConfigureCupTree(8, 4, false);
        FillEntryRoundSlots(competition, stage, 8);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        StartCupStage(stage);

        var act = () => ReplaceCupShape.Execute(competition, stage, 0, false, _clock, [stage]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void MaterializeMatches_rejects_championship_running_stage()
    {
        var situation = TestCompetition.Create("Ch-Run", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Championship());
        var stage = situation.PreparePrimaryStageForMaterialization();
        situation.Competition.Prepare(_clock);
        situation.Competition.Start(_clock);
        StartStage.Execute(stage, _clock, []);
        stage.Status.Should().Be(StageStatus.Running);

        var act = () => MaterializeMatches.Execute(situation.Competition, stage, stage.DrawsOf(), [], _clock, situation.Stages);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void MaterializeMatches_rejects_groups_running_stage()
    {
        var competition = CreateCompetition.Execute("Groups-Run", _clock);
        var e1 = competition.AddEntry(TeamId.New(), "A", _clock);
        var e2 = competition.AddEntry(TeamId.New(), "B", _clock);
        var e3 = competition.AddEntry(TeamId.New(), "C", _clock);
        var e4 = competition.AddEntry(TeamId.New(), "D", _clock);
        var configured = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 2),
            _clock,
            [],
            TestStageDraws.Empty);
        var stage = configured.Stage;
        stage.AssignEntryToGroup(stage.Groups[0].Id, e1.Id);
        stage.AssignEntryToGroup(stage.Groups[0].Id, e2.Id);
        stage.AssignEntryToGroup(stage.Groups[1].Id, e3.Id);
        stage.AssignEntryToGroup(stage.Groups[1].Id, e4.Id);
        StageMaterializationTestSupport.EnsureReadyForMaterialize(competition, stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        competition.Prepare(_clock);
        competition.Start(_clock);
        StartStage.Execute(stage, _clock, []);
        stage.Status.Should().Be(StageStatus.Running);

        var act = () => MaterializeMatches.Execute(competition, stage, stage.DrawsOf(), [], _clock, [stage]);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void MaterializeCupFromOccupiedSlots_rejects_cup_tree_when_stage_draft()
    {
        var (competition, stage) = ConfigureCupTree(8, 4, false);
        FillEntryRoundSlots(competition, stage, 8);
        stage.Status.Should().Be(StageStatus.Draft);

        var act = () => MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void MaterializeCupFromOccupiedSlots_rejects_when_competition_archived()
    {
        var (competition, stage) = ConfigureCupTree(8, 4, false);
        FillEntryRoundSlots(competition, stage, 8);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        competition.Prepare(_clock);
        competition.Start(_clock);
        competition.Complete(CompletionMode.Administrative, _clock);
        competition.Archive(_clock);

        var act = () => MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void MaterializeCupFromOccupiedSlots_rejects_when_competition_suspended_after_start()
    {
        var (competition, stage) = ConfigureCupTree(8, 4, false);
        FillEntryRoundSlots(competition, stage, 8);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        Track(MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true));
        competition.Prepare(_clock);
        competition.Start(_clock);
        StartCupStage(stage);
        competition.Suspend(_clock);

        var act = () => MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            _matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void MaterializeCupFromOccupiedSlots_plan_entire_round_idempotent_in_running_when_no_eligible_pairs_remain()
    {
        var (competition, stage) = ConfigureCupTree(4, 2, false);
        FillEntryRoundSlots(competition, stage, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        Track(MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true));
        Track(MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            _matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true));
        var matchCount = _matches.Count;
        StartCupStage(stage);

        var firstRepeat = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            _matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        firstRepeat.CreatedMatches.Should().BeEmpty();
        firstRepeat.AlreadyComplete.Should().BeTrue();

        var secondRepeat = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            _matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        secondRepeat.CreatedMatches.Should().BeEmpty();
        secondRepeat.AlreadyComplete.Should().BeTrue();
        _matches.Should().HaveCount(matchCount);
    }

    [Fact]
    public void MaterializeCupFromOccupiedSlots_materializes_third_place_after_start_when_semis_materialized_8_4()
    {
        var (competition, stage) = ConfigureCupTree(8, 4, true);
        FillEntryRoundSlots(competition, stage, 8);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        Track(MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true));
        StartCupStage(stage);

        Track(MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            _matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true));
        Track(MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            _matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true));

        stage.FindFixtureByBracketPairKey("PF-P1").Should().BeNull();

        var pf = Track(MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["PF-P1"],
            _matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>()));

        pf.CreatedMatches.Should().ContainSingle();
        stage.FindFixtureByBracketPairKey("PF-P1").Should().NotBeNull();
    }

    [Theory]
    [InlineData(StageStatus.Suspended)]
    [InlineData(StageStatus.Completed)]
    public void MaterializeCupFromOccupiedSlots_rejects_cup_tree_when_stage_not_ready_or_running(
        StageStatus blockedStatus)
    {
        var (competition, stage) = ConfigureCupTree(8, 4, false);
        FillEntryRoundSlots(competition, stage, 8);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        Track(MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true));

        StartCupStage(stage);
        switch (blockedStatus)
        {
            case StageStatus.Suspended:
                stage.Suspend(_clock);
                break;
            case StageStatus.Completed:
                stage.Complete(_clock);
                break;
        }

        var act = () => MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            _matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Theory]
    [InlineData(4, 3, true)]
    [InlineData(8, 4, true)]
    public void MaterializeCupFromOccupiedSlots_plan_entire_round_1_does_not_create_pf_until_semis_materialized(
        int firstRoundConfrontations,
        int roundCount,
        bool thirdPlace)
    {
        var (competition, stage) = ConfigureCupTree(firstRoundConfrontations, roundCount, thirdPlace);
        FillEntryRoundSlots(competition, stage, firstRoundConfrontations);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        Track(MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true));
        stage.FindFixtureByBracketPairKey("PF-P1").Should().BeNull();

        foreach (var pairKey in stage.BracketPairs.Where(pair => pair is { IsThirdPlace: false, RoundNumber: 1 })
                     .Select(pair => pair.PairKey))
        {
            PlayAndApplyIntraPhase(competition, stage, pairKey, 2, 0);
        }

        var semiRound = stage.CupShape!.RoundCount - 1;
        for (var roundNumber = 2; roundNumber < semiRound; roundNumber++)
        {
            foreach (var pairKey in stage.BracketPairs
                         .Where(pair => !pair.IsThirdPlace && pair.RoundNumber == roundNumber)
                         .Select(pair => pair.PairKey))
            {
                Track(MaterializeCupFromOccupiedSlots.Execute(
                    competition,
                    stage,
                    stage.DrawsOf(),
                    [pairKey],
                    _matches,
                    _clock,
                    [stage],
                    new Dictionary<StageId, StageStandingPenalties>()));
                PlayAndApplyIntraPhase(competition, stage, pairKey, 2, 0);
            }
        }

        foreach (var pairKey in stage.BracketPairs.Where(pair => !pair.IsThirdPlace && pair.RoundNumber == semiRound)
                     .Select(pair => pair.PairKey))
        {
            Track(MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), [pairKey], _matches, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>()));
            PlayAndApplyIntraPhase(competition, stage, pairKey, 2, 0);
        }

        stage.FindSlot("PF-S1")!.EntryId.Should().NotBeNull();
        stage.FindSlot("PF-S2")!.EntryId.Should().NotBeNull();
        MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), ["PF-P1"], _matches, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>())
            .CreatedMatches.Should()
            .ContainSingle();
    }

    [Fact]
    public void StartStage_refused_when_entry_round_incomplete_on_cup_tree()
    {
        var (competition, stage) = ConfigureCupTree(12, 3, false);
        FillEntryRoundSlots(competition, stage, 12, 2);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1", "P2"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        Track(materialized);
        var summaries = StageStartReadinessGuard.ToSummaryRows(_matches);

        var act = () => StageStartReadinessGuard.EnsureReadyToStart(stage, stage.DrawsOf(), competition, summaries, [stage], new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StartBlockedIncompleteEntryRound);
    }

    [Fact]
    public void ApplyProgressionOutcome_intra_phase_idempotent_second_call_is_noop()
    {
        var (competition, stage) = ConfigureCupTree(4, 2, false);
        FillEntryRoundSlots(competition, stage, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var (fixture, match) = PlayAndApplyIntraPhase(competition, stage, "P1", 2, 0);
        stage.ClearDomainEvents();

        var fixtureMatches = MatchesForFixture(fixture);
        ApplyProgressionOutcome.Execute(stage, fixture.Id, fixtureMatches, [stage], _clock);

        stage.FindSlot("T2-S1")!.EntryId.Should().Be(match.HomeEntryId);
        stage.DomainEvents.Should().NotContain(e => e is StageSlotOccupantChanged);
    }

    [Fact]
    public void ApplyProgressionOutcome_intra_phase_slot_conflict_refused()
    {
        var (competition, stage) = ConfigureCupTree(4, 2, false);
        FillEntryRoundSlots(competition, stage, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var (fixture, _) = PlayAndApplyIntraPhase(competition, stage, "P1", 2, 0);
        stage.ClearDomainEvents();
        var occupant = EntryId.New();
        stage.ApplyResolvedEntry("T2-S1", occupant, _clock, ResolutionProvenance.Unverified());
        stage.ClearDomainEvents();

        var fixtureMatches = MatchesForFixture(fixture);
        var act = () => ApplyProgressionOutcome.Execute(
            stage,
            fixture.Id,
            fixtureMatches,
            [stage],
            _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SlotOccupancyConflict);
        stage.FindSlot("T2-S1")!.EntryId.Should().Be(occupant);
    }

    [Fact]
    public void MaterializeCupFromOccupiedSlots_refuses_repeat_on_already_materialized_pair()
    {
        var (competition, stage) = ConfigureCupTree(4, 2, false);
        FillEntryRoundSlots(competition, stage, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var first = MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), ["P1"], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>());
        Track(first);
        var act = () => MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            _matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.MaterializationFailure);
    }

    [Fact]
    public void ApplyResolvedEntry_refuses_duplicate_entry_on_two_slots_without_cup_tree()
    {
        var competition = CreateCompetition.Execute("Mono", _clock);
        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(4), _clock, [], TestStageDraws.Empty).Stage;
        var entry = competition.AddEntry(TeamId.New(), "A", _clock).Id;
        stage.ReplaceManualEntries([entry], _clock);
        stage.AssignEntryToSlot("S1", entry, CompetitionInboundFeeds.For(stage, stage), _clock);

        var act = () => stage.AssignEntryToSlot("S2", entry, CompetitionInboundFeeds.For(stage, stage), _clock);
        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DuplicateEntry);
    }

    [Fact]
    public void ConfigureStructure_mono_round_cup_without_shape_non_regression()
    {
        var competition = CreateCompetition.Execute("Mono-Cup", _clock);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(8), _clock, [], TestStageDraws.Empty);
        var stage = configured.Stage;

        stage.HasCupShape.Should().BeFalse();
        stage.Rounds.Should().ContainSingle();
        stage.BracketPairs.Should().HaveCount(4);
        FillEntryRoundSlots(competition, stage, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var result = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);

        result.CreatedMatches.Should().HaveCount(4);
        stage.Rounds[0].Fixtures.Should().HaveCount(4);
    }

    [Fact]
    public void ApplyProgressionOutcome_succeeds_when_round2_was_materialized_before_slots_filled()
    {
        var (competition, stage) = ConfigureCupTree(4, 2, false);
        FillEntryRoundSlots(competition, stage, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        Track(MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true));
        var round2Matches = Track(MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["T2-P1"],
            _matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>()));

        round2Matches.CreatedMatches.Should().ContainSingle();
        round2Matches.CreatedMatches[0].HomeEntryId.Should().BeNull();
        round2Matches.CreatedMatches[0].AwayEntryId.Should().BeNull();

        var (_, match) = PlayAndApplyIntraPhase(competition, stage, "P1", 2, 0);
        stage.FindSlot("T2-S1")!.EntryId.Should().Be(match.HomeEntryId);
        stage.FindSlot("S1")!.EntryId.Should().Be(match.HomeEntryId);
    }

    [Fact]
    public void Full_intra_phase_progression_12_6_3_leaves_three_terminal_winners()
    {
        var (competition, stage) = ConfigureCupTree(12, 3, false);
        FillEntryRoundSlots(competition, stage, 12);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        Track(MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true));

        foreach (var pairKey in stage.BracketPairs.Where(p => p.RoundNumber == 1).Select(p => p.PairKey))
        {
            PlayAndApplyIntraPhase(competition, stage, pairKey, 2, 0);
        }

        foreach (var pairKey in stage.BracketPairs.Where(p => p.RoundNumber == 2).Select(p => p.PairKey))
        {
            PlayAndApplyIntraPhase(competition, stage, pairKey, 2, 0);
        }

        foreach (var pairKey in stage.BracketPairs.Where(p => p.RoundNumber == 3).Select(p => p.PairKey))
        {
            PlayAndApplyIntraPhase(competition, stage, pairKey, 1, 0);
        }

        stage.FindSlot("S1")!.EntryId.Should().NotBeNull();
        stage.FindSlot("T2-S1")!.EntryId.Should().NotBeNull();
        stage.BracketPairs.Where(pair => pair.RoundNumber == 3).Should().HaveCount(3);
        var t3WinnerSlots = stage.BracketPairs
            .Where(pair => pair.RoundNumber == 3)
            .Select(pair => stage.FindSlot(pair.SlotAKey)!.EntryId!.Value)
            .ToArray();
        t3WinnerSlots.Should().OnlyHaveUniqueItems();
        t3WinnerSlots.Should().HaveCount(3);
    }

    [Fact]
    public void StartStage_succeeds_after_round1_progression_while_still_ready()
    {
        var (competition, stage) = ConfigureCupTree(8, 4, false);
        FillEntryRoundSlots(competition, stage, 8);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        Track(MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true));

        PlayAndApplyIntraPhase(competition, stage, "P1", 1, 0);
        stage.FindSlot("S1")!.EntryId.Should().NotBeNull();

        var summaries = StageStartReadinessGuard.ToSummaryRows(_matches);
        StageStartReadinessGuard.EnsureReadyToStart(stage, stage.DrawsOf(), competition, summaries, [stage], new Dictionary<StageId, StageStandingPenalties>());
        StartCupStage(stage);
        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void ApplyResolvedEntry_allows_same_entry_on_entry_and_round2_slots_on_cup_tree()
    {
        var (competition, stage) = ConfigureCupTree(4, 2, false);
        FillEntryRoundSlots(competition, stage, 4);
        var winner = stage.FindSlot("S1")!.EntryId!.Value;
        stage.ApplyResolvedEntry("T2-S1", winner, _clock, ResolutionProvenance.Unverified());
        stage.FindSlot("S1")!.EntryId.Should().Be(winner);
        stage.FindSlot("T2-S1")!.EntryId.Should().Be(winner);
    }

    [Fact]
    public void MaterializeCupFromOccupiedSlots_round2_not_eligible_until_round1_fully_materialized()
    {
        var (competition, stage) = ConfigureCupTree(4, 2, false);
        FillEntryRoundSlots(competition, stage, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        Track(MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), ["P1"], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>()));
        PlayAndApplyIntraPhase(competition, stage, "P1", 1, 0);

        var act = () => MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["T2-P1"],
            _matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.MaterializationFailure);
    }

    private static Round RequireRound(Stage stage, int cupTreeRoundNumber) =>
        stage.Rounds.Single(r => r.CupTreeRoundNumber == cupTreeRoundNumber);

    private Match[] MatchesForFixture(Fixture fixture) =>
    [
        .. _matches
            .Where(match => fixture.Attachments.Any(attachment => attachment.MatchId.Equals(match.Id)))
            .OrderBy(match => fixture.Attachments.First(a => a.MatchId.Equals(match.Id)).LegIndex)
    ];

    private (Competition Competition, Stage Stage) ConfigureCupTree(
        int firstRoundConfrontations,
        int roundCount,
        bool thirdPlace)
    {
        var competition = CreateCompetition.Execute("CupTree-Lot2", _clock);
        var intent = StructureIntent.CupTree(firstRoundConfrontations, roundCount, thirdPlace);
        var configured = ConfigureStructure.Execute(competition, null, intent, _clock, [], TestStageDraws.Empty);
        var stage = configured.Stage;
        stage.ReplaceRegulation(
            stage.Regulation.WithTieFormat(SampleRegulations.KnockoutTieDecidable()),
            _clock);
        return (competition, stage);
    }

    private void StartCupStage(Stage stage) =>
        StartStageTestSupport.ExecuteForLoadedMatches(stage, _clock, _matches);

    private MaterializeCupFromOccupiedSlotsResult Track(MaterializeCupFromOccupiedSlotsResult result)
    {
        _matches.AddRange(result.CreatedMatches);
        return result;
    }

    private void FillEntryRoundSlots(
        Competition competition,
        Stage stage,
        int firstRoundConfrontations,
        int skipLastSlots = 0)
    {
        var slotCount = firstRoundConfrontations * 2;
        var entries = new List<EntryId>(slotCount);
        for (var i = 0; i < slotCount; i++)
        {
            entries.Add(competition.AddEntry(TeamId.New(), $"Team {i + 1}", _clock).Id);
        }

        stage.ReplaceManualEntries(entries, _clock);
        for (var i = 0; i < slotCount - skipLastSlots; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i], _clock, ResolutionProvenance.Unverified());
        }
    }

    private (Fixture Fixture, Match PrimaryMatch) PlayAndApplyIntraPhase(
        Competition competition,
        Stage stage,
        string pairKey,
        int homeGoals,
        int awayGoals,
        int legTwoHomeGoals = 0,
        int legTwoAwayGoals = 0)
    {
        IReadOnlyList<Match> legMatches;
        if (stage.FindFixtureByBracketPairKey(pairKey) is null)
        {
            var materialized = Track(MaterializeCupFromOccupiedSlots.Execute(
                competition,
                stage,
                stage.DrawsOf(),
                [pairKey],
                _matches,
                _clock,
                [stage],
                new Dictionary<StageId, StageStandingPenalties>()));
            legMatches = materialized.CreatedMatches;
        }
        else
        {
            var fixture = stage.FindFixtureByBracketPairKey(pairKey)!;
            legMatches =
            [
                .. _matches
                    .Where(match => fixture.Attachments.Any(attachment => attachment.MatchId.Equals(match.Id)))
                    .OrderBy(match => fixture.Attachments.First(a => a.MatchId.Equals(match.Id)).LegIndex)
            ];
        }

        var primary = legMatches[0];
        if (legMatches.Count == 1)
        {
            if (primary.Status is MatchStatus.Scheduled)
            {
                primary.Start(_clock);
                primary.Finish(new MatchResult(ResultType.Played, new Score(homeGoals, awayGoals)), _clock);
            }
        }
        else
        {
            if (legMatches[0].Status is MatchStatus.Scheduled)
            {
                legMatches[0].Start(_clock);
                legMatches[0].Finish(new MatchResult(ResultType.Played, new Score(homeGoals, awayGoals)), _clock);
            }

            if (legMatches[1].Status is MatchStatus.Scheduled)
            {
                legMatches[1].Start(_clock);
                legMatches[1].Finish(new MatchResult(ResultType.Played, new Score(legTwoHomeGoals, legTwoAwayGoals)),
                    _clock);
            }
        }

        var resolvedFixture = stage.FindFixtureByBracketPairKey(pairKey)!;
        ApplyProgressionOutcome.Execute(
            stage,
            resolvedFixture.Id,
            [.. legMatches],
            [stage],
            _clock,
            _matches);
        return (resolvedFixture, primary);
    }

    private void CompleteThroughSemiFinals(Competition competition, Stage stage)
    {
        foreach (var pairKey in stage.BracketPairs.Where(p => p.RoundNumber == 1).Select(p => p.PairKey))
        {
            PlayAndApplyIntraPhase(competition, stage, pairKey, 2, 0);
        }

        foreach (var pairKey in stage.BracketPairs.Where(p => p.RoundNumber == 2).Select(p => p.PairKey))
        {
            PlayAndApplyIntraPhase(competition, stage, pairKey, 2, 0);
        }

        foreach (var pairKey in stage.BracketPairs.Where(p => p.RoundNumber == 3).Select(p => p.PairKey))
        {
            PlayAndApplyIntraPhase(competition, stage, pairKey, 1, 0);
        }
    }
}
