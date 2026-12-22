// -----------------------------------------------------------------------
// <copyright file="CupUniformReadLot4Tests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;
using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

/// <summary>
/// PR 4 — uniform cup read (entry pairs, placeable wire, creatable-round gauges, exploitation signal).
/// </summary>
public sealed class CupUniformReadLot4Tests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData("legacy")]
    [InlineData("mono-tree")]
    [InlineData("multi-tree")]
    public void Entry_round_pair_gauge_uses_shared_entry_round_rules(string form)
    {
        var (competition, stage) = CreateCupForm(form, 8);
        SeedEntrySlots(competition, stage, 8);

        var pairs = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage);
        pairs.Should().NotBeEmpty();

        CupEntryRoundPairPlacementGauge.TryGetCanonicalEntryRoundDisplayProgress(
                competition,
                stage,
                stage.DrawsOf(),
                [stage],
                new Dictionary<StageId, StageStandingPenalties>(),
                out var canonical,
                out _)
            .Should()
            .BeTrue();
        canonical.Should().Be(pairs.Count);
    }

    [Fact]
    public void Canonical_entry_pair_display_counts_all_expected_pairs_not_started_only()
    {
        var (competition, stage) = CreateMultiTreeCup(8);
        var pairs = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage);
        pairs.Should().HaveCount(4);

        CupEntryRoundPairPlacementGauge.TryGetCanonicalEntryRoundProgress(
                competition,
                stage,
                stage.DrawsOf(),
                [stage],
                new Dictionary<StageId, StageStandingPenalties>(),
                out _,
                out _)
            .Should()
            .BeFalse("legacy started-pair-only progress hides unscaffolded pairs");

        CupEntryRoundPairPlacementGauge.TryGetCanonicalEntryRoundDisplayProgress(
                competition,
                stage,
                stage.DrawsOf(),
                [stage],
                new Dictionary<StageId, StageStandingPenalties>(),
                out var canonical,
                out var incomplete)
            .Should()
            .BeTrue();
        canonical.Should().Be(pairs.Count);
        incomplete.Should().Be(pairs.Count);
    }

    [Theory]
    [InlineData("legacy", true)]
    [InlineData("mono-tree", true)]
    [InlineData("multi-tree", false)]
    public void Schematic_emits_placeable_wire_on_non_entry_slots(string form, bool entryPlaceable)
    {
        var (competition, stage) = CreateCupForm(form, 8);
        var schematic = StageSchematicAssembler.Assemble(stage, stage.DrawsOf(), competition, [stage], new Dictionary<StageId, StageStandingPenalties>());
        var cupSlots = schematic.Cases
            .Where(c => c.FormPosition.Kind == StageSchematicAssembler.FormKindCupSlot)
            .ToArray();
        cupSlots.Should().NotBeEmpty();
        if (entryPlaceable)
        {
            cupSlots.Where(c => c.FormPosition.RoundOrder == 0)
                .Should()
                .OnlyContain(c => c.Placeable == null);
        }
        else
        {
            cupSlots.Where(c => c.FormPosition.RoundOrder > 0).Should().OnlyContain(c => c.Placeable == false);
        }
    }

    [Fact]
    public void Multi_tree_placeable_entry_slots_match_twice_entry_confrontations()
    {
        var (competition, stage) = CreateMultiTreeCup(8);
        var shape = stage.CupShape!;
        var entrySlots = shape.ConfrontationsAtCompetitiveRound(1) * 2;

        var schematic = StageSchematicAssembler.Assemble(stage, stage.DrawsOf(), competition, [stage], new Dictionary<StageId, StageStandingPenalties>());
        schematic.Cases
            .Where(c => c.FormPosition is { Kind: StageSchematicAssembler.FormKindCupSlot, RoundOrder: 0 })
            .Should()
            .HaveCount(entrySlots)
            .And.OnlyContain(c => c.Placeable == null);

        var overview = StageOverviewAssembler.Assemble(stage, stage.DrawsOf(), competition, [stage]);
        overview.Slots
            .Where(slot => slot.SlotKey.StartsWith('S', StringComparison.Ordinal))
            .Should()
            .HaveCount(entrySlots);
    }

    [Fact]
    public void Overview_placeable_wire_matches_schematic_on_multi_round_tree()
    {
        var (competition, stage) = CreateMultiTreeCup(8);
        stage.ApplyResolvedEntry("T2-S1", competition.Entries[0].Id, _clock, ResolutionProvenance.NonVerifiee());

        var schematic = StageSchematicAssembler.Assemble(stage, stage.DrawsOf(), competition, [stage], new Dictionary<StageId, StageStandingPenalties>());
        var overview = StageOverviewAssembler.Assemble(stage, stage.DrawsOf(), competition, [stage]);

        overview.Slots.Single(slot => slot.SlotKey == "T2-S1").Placeable.Should().Be(false);
        schematic.Cases.Single(place => place.FormPosition.SlotKey == "T2-S1").Placeable.Should().Be(false);
    }

    [Theory]
    [InlineData("legacy")]
    [InlineData("mono-tree")]
    [InlineData("multi-tree")]
    public void Match_production_gauge_complete_when_entire_tree_materialized(string form)
    {
        var (competition, stage) = CreateCupForm(form, 8);
        SeedEntrySlots(competition, stage, 8);
        stage.Prepare(_clock);
        MaterializeEntireCupTree(competition, stage);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        var gauge = hub.MatchProductionPresentation!.PrimaryGauge;
        gauge.Current.Should().Be(gauge.Capacity);
        gauge.Current.Should().BeGreaterThan(0);
        gauge.MessageCode.Should().Be(StructureMatchProductionMessageCodes.Complete);
    }

    [Fact]
    public void Creatable_round_after_round_one_materialized_targets_semis_for_tree()
    {
        var (competition, stage) = CreateCupForm("multi-tree", 8);
        SeedEntrySlots(competition, stage, 8);
        stage.Prepare(_clock);
        MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), [], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>(), planEntireRound: true);

        var scope = CupCreatableRoundRead.TryResolveCreatableRound(stage);
        scope.Should().NotBeNull();
        scope.Value.CupTreeRoundNumber.Should().Be(2);
        scope.Value.Pairs.Should().HaveCount(2);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        hub.Materialize!.CreatableRoundRemainingMatchSlots.Should().Be(2);
        hub.Materialize.CreatableRoundCupTreeRoundNumber.Should().Be(2);
        hub.MatchProductionPresentation!.PrimaryGauge.Capacity.Should().Be(8);
        hub.MatchProductionPresentation.PrimaryGauge.Current.Should().Be(4);
        hub.MatchProductionPresentation.PrimaryGauge.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.Partial);
    }

    [Theory]
    [InlineData("legacy", 4)]
    [InlineData("mono-tree", 8)]
    public void Partial_entry_materialization_exposes_il_reste_n_and_partial_primary_gauge(
        string form,
        int teamCount)
    {
        var (competition, stage) = CreateCupForm(form, teamCount);
        SeedEntrySlots(competition, stage, teamCount);
        stage.Prepare(_clock);
        var firstPair = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage)[0];
        MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            [firstPair.PairKey],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        var gaugeScope = CupCreatableRoundRead.TryResolveGaugeScope(stage)!.Value;
        var expectedCapacity = CupCreatableRoundRead.CountCapacityMatchSlots(stage, gaugeScope);
        var expectedCurrent = CupCreatableRoundRead.CountMaterializedMatchSlots(stage, gaugeScope);
        hub.MatchProductionPresentation!.PrimaryGauge.Capacity.Should().Be(expectedCapacity);
        hub.MatchProductionPresentation.PrimaryGauge.Current.Should().Be(expectedCurrent);
        hub.MatchProductionPresentation.PrimaryGauge.MessageCode.Should().Be(
            StructureMatchProductionMessageCodes.Partial);
        hub.Materialize!.CreatableRoundRemainingMatchSlots.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Incomplete_entry_round_remains_creatable_on_shaped_tree()
    {
        var (_, stage) = CreateMultiTreeCup(8);
        stage.Prepare(_clock);

        var scope = CupCreatableRoundRead.TryResolveCreatableRound(stage);
        scope.Should().NotBeNull();
        scope.Value.CupTreeRoundNumber.Should().Be(1);
    }

    [Fact]
    public void Third_place_confrontation_eligible_once_semis_materialized_before_final_exists()
    {
        var (competition, stage) = CreateMultiTreeCup(8);
        SeedEntrySlots(competition, stage, 8);
        stage.Prepare(_clock);
        MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), [], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>(), planEntireRound: true);
        MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), [], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>(), planEntireRound: true);

        CupCreatableRoundRead.TryResolveCreatableRound(stage)!.Value.CupTreeRoundNumber.Should().Be(3);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        var materialize = hub.Materialize!;
        materialize.CreatableRoundRemainingMatchSlots.Should()
            .Be(2, "final plus third place once semis are materialized");
        materialize.Confrontations.Single(row => row.Key == "PF-P1").Eligible.Should().BeTrue();
        materialize.Confrontations.Should().Contain(row => row.CupTreeRoundNumber == 3 && row.Eligible);

        var gauge = hub.MatchProductionPresentation!.PrimaryGauge;
        gauge.Current.Should().Be(6);
        gauge.Capacity.Should().Be(8);
        CupShapedMultiTreeGaugeAssertions.AssertFullTreePrimaryAndCreatableRemaining(
            competition,
            stage,
            hub,
            expectedPrimaryCurrent: 6,
            expectedCreatableRoundRemaining: 2);
    }

    [Fact]
    public void After_semis_when_only_final_is_materialized_primary_gauge_reflects_full_tree()
    {
        var (competition, stage) = CreateMultiTreeCup(8);
        SeedEntrySlots(competition, stage, 8);
        stage.Prepare(_clock);
        MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), [], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>(), planEntireRound: true);
        MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), [], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>(), planEntireRound: true);

        var finalPairKey = stage.BracketPairs.Single(pair =>
            pair is { RoundNumber: 3, IsThirdPlace: false }).PairKey;
        MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), [finalPairKey], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>());

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        hub.Materialize!.CreatableRoundRemainingMatchSlots.Should().Be(1);
        var gauge = hub.MatchProductionPresentation!.PrimaryGauge;
        gauge.Current.Should().Be(7);
        gauge.Capacity.Should().Be(8);
        CupShapedMultiTreeGaugeAssertions.AssertFullTreePrimaryAndCreatableRemaining(
            competition,
            stage,
            hub,
            expectedPrimaryCurrent: 7,
            expectedCreatableRoundRemaining: 1);
    }

    [Theory]
    [InlineData("legacy")]
    [InlineData("mono-tree")]
    public void Primary_gauge_remaining_matches_creatable_round_for_non_multi_tree_forms(string form)
    {
        var (competition, stage) = CreateCupForm(form, 8);
        SeedEntrySlots(competition, stage, 8);
        stage.Prepare(_clock);

        var firstPair = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage)[0];
        MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            [firstPair.PairKey],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        AssertCreatableRemainingMatchesPrimaryGauge(hub);
    }

    [Fact]
    public void Multi_tree_primary_gauge_matches_full_tree_while_remaining_follows_creatable_round()
    {
        var (competition, stage) = CreateCupForm("multi-tree", 8);
        SeedEntrySlots(competition, stage, 8);
        stage.Prepare(_clock);
        MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), [], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>(), planEntireRound: true);
        MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), [], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>(), planEntireRound: true);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        CupShapedMultiTreeGaugeAssertions.AssertFullTreePrimaryAndCreatableRemaining(
            competition,
            stage,
            hub);
    }

    [Fact]
    public void Creatable_round_remaining_counts_two_legs_per_confrontation()
    {
        var (competition, stage) = CreateMultiTreeCup(8);
        SeedEntrySlots(competition, stage, 8);
        stage.ReplaceRegulation(
            stage.Regulation.WithTieFormat(new TieFormat(TieFormat.TwoLegs, true)),
            _clock);
        stage.Prepare(_clock);

        var scope = CupCreatableRoundRead.TryResolveCreatableRound(stage)!;
        var remaining = CupCreatableRoundRead.CountRemainingMatchSlotsToCreate(
            stage,
            stage.DrawsOf(),
            scope.Value,
            competition,
            [stage],
            true,
            new Dictionary<StageId, StageStandingPenalties>());

        remaining.Should().Be(8, "four entry confrontations × two legs");
    }

    [Fact]
    public void Cup_tree_round_read_rows_expose_slot_totals_per_round()
    {
        var (competition, stage) = CreateMultiTreeCup(8);
        SeedEntrySlots(competition, stage, 8);
        stage.Prepare(_clock);
        MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), [], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>(), planEntireRound: true);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        hub.CupTreeRounds.Should().NotBeNullOrEmpty();
        var roundOne = hub.CupTreeRounds!.Single(row => row.CupTreeRoundNumber == 1);
        roundOne.MatchSlotCapacity.Should().Be(4);
        roundOne.MaterializedMatchSlotCount.Should().Be(4);
        var roundTwo = hub.CupTreeRounds!.Single(row => row.CupTreeRoundNumber == 2);
        roundTwo.MatchSlotCapacity.Should().Be(2);
        roundTwo.MaterializedMatchSlotCount.Should().Be(0);
    }

    [Fact]
    public void Running_shaped_cup_incomplete_entry_match_surfaces_presented_issue_code()
    {
        var (competition, stage) = CreateMultiTreeCup(8);
        SeedEntrySlots(competition, stage, 8);
        var pair = CupTreeRoundPairs.PairsInCompetitiveRound(stage, 1)[0];
        var round = stage.Rounds.First(candidate => candidate.CupTreeRoundNumber == 1);
        var away = stage.FindSlot(pair.SlotBKey)!.EntryId!.Value;
        var fixture = stage.AddFixture(round.Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
        var match = Match.Create(competition.Id, stage.Id, null, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        stage.Prepare(_clock);
        ForceStageStatus(stage, StageStatus.Running);
        var summaries = new[] { new MatchSummaryRow(match.Id, stage.Id, MatchStatus.Scheduled, null, away, null) };

        var hub = StructureViewAssembler.Assemble(
                competition,
                [stage],
                new[] { stage }.DrawsByStage(),
                new Dictionary<StageId, StageStandingPenalties>(),
                matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
                {
                    [stage.Id] = summaries
                })
            .Stages.Single();

        hub.PresentedIssueCodes.Should().Contain(CupExploitationEntryIntegrityRead.PresentedCode);
        hub.Lifecycle!.CupExploitationEntryIntegrity.Should().NotBeNull();
        hub.Lifecycle.CupExploitationEntryIntegrity!.MaterializedEntryMatchesIncomplete.Should().BeTrue();
    }

    [Fact]
    public void Running_materialized_entry_match_without_both_teams_signals_exploitation_integrity()
    {
        var (stage, matchId, awayId) = CreateRunningMonoRoundWithPartialMaterializedMatch();
        var summaries = new[] { new MatchSummaryRow(matchId, stage.Id, MatchStatus.Scheduled, null, awayId, null) };

        var signal = CupExploitationEntryIntegrityRead.TryAssemble(stage, summaries);
        signal.Should().NotBeNull();
        signal.MaterializedEntryMatchesIncomplete.Should().BeTrue();
        signal.PlacementIncomplete.Should().BeFalse();
        signal.RevertToReadyPossible.Should().BeTrue();
    }

    [Fact]
    public void Suspended_incomplete_materialized_entry_match_signals_exploitation_integrity()
    {
        var (stage, matchId, awayId) = CreateRunningMonoRoundWithPartialMaterializedMatch();
        ForceStageStatus(stage, StageStatus.Suspended);
        var summaries = new[] { new MatchSummaryRow(matchId, stage.Id, MatchStatus.Scheduled, null, awayId, null) };

        var signal = CupExploitationEntryIntegrityRead.TryAssemble(stage, summaries);
        signal.Should().NotBeNull();
        signal.MaterializedEntryMatchesIncomplete.Should().BeTrue();
    }

    [Fact]
    public void Running_reconstituted_empty_entry_slot_signals_placement_incomplete()
    {
        var stage = CreateMonoRoundCupDomain(4);
        FillAllEntrySlots(stage);
        stage.Prepare(_clock);
        ForceStageStatus(stage, StageStatus.Running);
        stage.ClearResolvedEntry("S1", _clock);

        var signal = CupExploitationEntryIntegrityRead.TryAssemble(stage, []);
        signal.Should().NotBeNull();
        signal.PlacementIncomplete.Should().BeTrue();
        signal.MaterializedEntryMatchesIncomplete.Should().BeFalse();
    }

    [Fact]
    public void Running_without_match_summaries_does_not_falsely_signal_materialized_incomplete()
    {
        var stage = CreateMonoRoundCupDomain(4);
        FillAllEntrySlots(stage);
        stage.Prepare(_clock);
        ForceStageStatus(stage, StageStatus.Running);

        var signal = CupExploitationEntryIntegrityRead.TryAssemble(stage, []);
        signal.Should().BeNull();
    }

    [Fact]
    public void Running_live_match_blocks_revert_to_ready_on_exploitation_signal()
    {
        var (stage, matchId, awayId) = CreateRunningMonoRoundWithPartialMaterializedMatch();
        var summaries = new[] { new MatchSummaryRow(matchId, stage.Id, MatchStatus.Live, null, awayId, null, true) };

        var signal = CupExploitationEntryIntegrityRead.TryAssemble(stage, summaries);
        signal.Should().NotBeNull();
        signal.RevertToReadyPossible.Should().BeFalse();
        signal.RevertBlockedReasonCode.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void Ready_cup_does_not_emit_exploitation_entry_integrity()
    {
        var situation = TestCompetition.Create("Cup ready", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.Prepare(_clock);

        var hub = StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        hub.Lifecycle!.CupExploitationEntryIntegrity.Should().BeNull();
        hub.PresentedIssueCodes.Should().NotContain(CupExploitationEntryIntegrityRead.PresentedCode);
    }

    [Fact]
    public void Running_complete_cup_does_not_emit_exploitation_entry_integrity()
    {
        var situation = TestCompetition.Create("Cup run", _clock)
            .WithTeams("A", "B")
            .WithStructure(StructureIntent.Cup(2));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry(stage.Slots[0].SlotKey, entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry(stage.Slots[1].SlotKey, entries[1], _clock, ResolutionProvenance.NonVerifiee());
        stage.Prepare(_clock);
        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            [],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        var snapshots = materialized.CreatedMatches
            .Select(match => new MatchParticipantSnapshot(match.Id, match.HomeEntryId, match.AwayEntryId))
            .ToArray();
        stage.Start(_clock, snapshots);

        var summaries = StageStartReadinessGuard.ToSummaryRows(materialized.CreatedMatches);
        var hub = StructureViewAssembler.Assemble(
                situation.Competition,
                [stage],
                new[] { stage }.DrawsByStage(),
                new Dictionary<StageId, StageStandingPenalties>(),
                matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
                {
                    [stage.Id] = summaries
                })
            .Stages.Single();

        hub.Lifecycle!.CupExploitationEntryIntegrity.Should().BeNull();
    }

    [Theory]
    [InlineData("legacy")]
    [InlineData("mono-tree")]
    [InlineData("multi-tree")]
    public void Creatable_round_resolves_for_each_form_before_materialization(string form)
    {
        var (competition, stage) = CreateCupForm(form, 8);
        SeedEntrySlots(competition, stage, 8);
        stage.Prepare(_clock);

        CupCreatableRoundRead.TryResolveCreatableRound(stage).Should().NotBeNull();
    }

    private static void AssertCreatableRemainingMatchesPrimaryGauge(StructureStageHubSummaryDto hub)
    {
        var presentation = hub.MatchProductionPresentation!;
        var remaining = hub.Materialize!.CreatableRoundRemainingMatchSlots;
        (presentation.PrimaryGauge.Capacity - presentation.PrimaryGauge.Current)
            .Should()
            .Be(remaining);
    }

    private static void ForceStageStatus(Stage stage, StageStatus status) =>
        typeof(Stage).GetProperty(nameof(Stage.Status), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(stage, status);

    private static Stage CreateMonoRoundCupDomain(int bracketSize)
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), clock);
        stage.AddRound("R1", clock);
        for (var index = 1; index <= bracketSize; index++)
        {
            stage.AddSlot($"S{index}");
        }

        stage.SeedEntryRoundBracketPairs();
        return stage;
    }

    private (Competition Competition, Stage Stage) CreateCupForm(string form, int teamCount) =>
        form switch
        {
            "legacy" => CreateLegacyCup(teamCount),
            "mono-tree" => CreateMonoTreeCup(teamCount),
            _ => CreateMultiTreeCup(teamCount)
        };

    private (Competition Competition, Stage Stage) CreateLegacyCup(int teamCount)
    {
        var situation = TestCompetition.Create("Legacy", _clock)
            .WithTeams(teamCount)
            .WithStructure(StructureIntent.Cup(teamCount));
        return (situation.Competition, situation.RequirePrimaryStage());
    }

    private (Competition Competition, Stage Stage) CreateMonoTreeCup(int teamCount)
    {
        var competition = CreateCompetition.Execute("Mono tree", _clock);
        for (var i = 0; i < teamCount; i++)
        {
            competition.AddEntry(TeamId.New(), $"T{i}", _clock);
        }

        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(teamCount / 2, 1, false),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        return (competition, stage);
    }

    private (Competition Competition, Stage Stage) CreateMultiTreeCup(int teamCount)
    {
        var competition = CreateCompetition.Execute("Multi tree", _clock);
        for (var i = 0; i < teamCount; i++)
        {
            competition.AddEntry(TeamId.New(), $"T{i}", _clock);
        }

        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(4, 3, true),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        return (competition, stage);
    }

    private void SeedEntrySlots(Competition competition, Stage stage, int count)
    {
        var entries = competition.Entries.Take(count).Select(entry => entry.Id).ToArray();
        stage.ReplaceAffectationAuthoring(entries, _clock);
        for (var i = 0; i < count; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i], _clock, ResolutionProvenance.NonVerifiee());
        }
    }

    private void MaterializeEntireCupTree(Competition competition, Stage stage)
    {
        for (var attempt = 0; attempt < 12; attempt++)
        {
            var created = MaterializeCupFromOccupiedSlots.Execute(
                competition,
                stage,
                stage.DrawsOf(),
                [],
                [],
                _clock,
                [stage],
                new Dictionary<StageId, StageStandingPenalties>(),
                planEntireRound: true).CreatedMatches;
            if (created.Count == 0)
            {
                break;
            }
        }
    }

    private void FillAllEntrySlots(Stage stage)
    {
        foreach (var slot in stage.Slots.OrderBy(slot => slot.SlotKey, StringComparer.Ordinal))
        {
            stage.ApplyResolvedEntry(slot.SlotKey, EntryId.New(), _clock, ResolutionProvenance.NonVerifiee());
        }
    }

    private (Stage Stage, MatchId MatchId, EntryId AwayId) CreateRunningMonoRoundWithPartialMaterializedMatch()
    {
        var competitionId = CompetitionId.New();
        var stage = CreateMonoRoundCupDomain(4);
        FillAllEntrySlots(stage);
        var pair = stage.BracketPairs[0];
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
        var away = stage.FindSlot(pair.SlotBKey)!.EntryId!.Value;
        var match = Match.Create(competitionId, stage.Id, null, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        stage.Prepare(_clock);
        ForceStageStatus(stage, StageStatus.Running);
        return (stage, match.Id, away);
    }
}
