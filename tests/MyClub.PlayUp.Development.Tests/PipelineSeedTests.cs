// -----------------------------------------------------------------------
// <copyright file="PipelineSeedTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Development.Datasets;
using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Development.Scenarios;
using MyClub.PlayUp.Development.Templates;
using MyClub.PlayUp.Development.Tests.Support;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;
using MediaService = MyClub.Media.Application.MediaService;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// Pipeline-first scenarios: built only through <see cref="UseCaseExecutor"/>, they reach the
/// expected product states (in-memory ports, no Docker). The Testcontainers suites keep covering
/// the same scenarios against PostgreSQL.
/// </summary>
public sealed class PipelineSeedTests
{
    /// <summary>Place the T3 league winner lands on; the e2e helper replaceQualificationRulesForStaleBadge targets it.</summary>
    private const string TerminalWinnerSlotKey = "S1";

    private static readonly DateTimeOffset Epoch = new(2026, 8, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Every scenario and template id of the Development assembly.</summary>
    /// <returns>The ids, ordinal order.</returns>
    public static TheoryData<string> SeedIds()
    {
        TheoryData<string> data = [.. Seeds().Keys.Order(StringComparer.Ordinal)];

        return data;
    }

    [Theory]
    [InlineData(SeedProgress.Prepared, 0, CompetitionStatus.Running)]
    [InlineData(SeedProgress.Running, 14, CompetitionStatus.Running)]
    [InlineData(SeedProgress.Finished, 28, CompetitionStatus.Completed)]
    public async Task Championship_reaches_progress_through_use_casesAsync(
        SeedProgress progress,
        int expectedFinished,
        CompetitionStatus expectedStatus)
    {
        var (store, _) = await RunAsync(new ChampionshipScenario(), progress);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Name.Value.Should().Be("Championnat généré");
        competition.Entries.Should().HaveCount(8);
        competition.Entries.Should().OnlyContain(entry => entry.DeclaredMembers.Count > 0, "rosters are declared");
        competition.Status.Should().Be(expectedStatus);
        store.Matches.Should().HaveCount(28, "8 teams single round robin");
        store.Matches.Count(match => match.Status == MatchStatus.Finished).Should().Be(expectedFinished);
    }

    [Theory]
    [InlineData(SeedProgress.Prepared, 0, CompetitionStatus.Running)]
    [InlineData(SeedProgress.Running, 12, CompetitionStatus.Running)]
    [InlineData(SeedProgress.Finished, 24, CompetitionStatus.Completed)]
    public async Task Groups_reaches_progress_through_use_casesAsync(
        SeedProgress progress,
        int expectedFinished,
        CompetitionStatus expectedStatus)
    {
        var (store, _) = await RunAsync(new GroupsScenario(), progress);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(expectedStatus);
        competition.Entries.Should().HaveCount(16);
        store.Matches.Should().HaveCount(24, "4 groups of 4, single round robin");
        store.Matches.Count(match => match.Status == MatchStatus.Finished).Should().Be(expectedFinished);
    }

    [Theory]
    [InlineData(SeedProgress.Prepared, 0, CompetitionStatus.Running)]
    [InlineData(SeedProgress.Running, 4, CompetitionStatus.Running)]
    [InlineData(SeedProgress.Finished, 8, CompetitionStatus.Completed)]
    public async Task Cup_reaches_progress_through_use_casesAsync(
        SeedProgress progress,
        int expectedFinished,
        CompetitionStatus expectedStatus)
    {
        var (store, _) = await RunAsync(new CupScenario(), progress);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(expectedStatus);
        store.AllStages.Single().Slots.Should().OnlyContain(slot => slot.EntryId != null);
        store.Matches.Should().HaveCount(8, "16 teams, one knockout round");
        store.Matches.Count(match => match.Status == MatchStatus.Finished).Should().Be(expectedFinished);
    }

    [Fact]
    public async Task Cup_qf_sf_fills_semi_places_from_quarter_winnersAsync()
    {
        var (store, _) = await RunAsync(new CupQfSfScenario(), SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(CompetitionStatus.Running);
        competition.StageIds.Should().HaveCount(2);
        var quarter = store.AllStages.Single(stage => stage.Id == competition.StageIds[0]);
        var semi = store.AllStages.Single(stage => stage.Id == competition.StageIds[1]);
        quarter.Regulation.DrawRules.Should().NotBeNull();
        store.DrawsByStage.For(quarter.Id).Draws.Should().NotBeEmpty().And.OnlyContain(draw => draw.Status != DrawStatus.Cancelled);
        quarter.CompositionEntries.Should().HaveCount(8);
        semi.Status.Should().Be(StageStatus.Draft);
        semi.Slots.Count(slot => slot.EntryId is not null).Should().Be(4);
        semi.Rounds[0].Fixtures.Should().BeEmpty();
        quarter.Regulation.ProgressionRules!.Paths.Should().OnlyContain(path =>
            path.Destination.TargetsSlot && path.Destination.StageId.Equals(semi.Id));
        store.Matches.Should().HaveCount(4).And.OnlyContain(match => match.Status == MatchStatus.Finished);
    }

    [Fact]
    public async Task Cup_sf_running_has_semi_half_playedAsync()
    {
        var (store, _) = await RunAsync(new CupSfRunningScenario(), SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(CompetitionStatus.Running);
        var quarter = store.AllStages.Single(stage => stage.Id == competition.StageIds[0]);
        var semi = store.AllStages.Single(stage => stage.Id == competition.StageIds[1]);
        quarter.Status.Should().Be(StageStatus.Completed);
        semi.Status.Should().Be(StageStatus.Running);
        var semiMatches = store.Matches.Where(match => match.StageId == semi.Id).ToArray();
        semiMatches.Should().HaveCount(2);
        semiMatches.Count(match => match.Status == MatchStatus.Finished).Should().Be(1);
    }

    [Theory]
    [InlineData("swiss-draft-empty", CompetitionStatus.Draft, StageStatus.Draft, 8, 0, 0)]
    [InlineData("swiss-ready-odd-7", CompetitionStatus.Ready, StageStatus.Ready, 7, 0, 0)]
    [InlineData("swiss-ready-manual-partial", CompetitionStatus.Ready, StageStatus.Ready, 8, 2, 0)]
    [InlineData("swiss-ready-cases-full", CompetitionStatus.Ready, StageStatus.Ready, 8, 8, 0)]
    [InlineData("swiss-ready-partial-matches", CompetitionStatus.Ready, StageStatus.Ready, 8, 2, 1)]
    [InlineData("swiss-ready-r1-complete", CompetitionStatus.Ready, StageStatus.Ready, 8, 8, 4)]
    [InlineData("swiss-running-r1-unplayed", CompetitionStatus.Running, StageStatus.Running, 8, 8, 4)]
    [InlineData("swiss-running-r1-complete", CompetitionStatus.Running, StageStatus.Running, 8, 8, 4)]
    [InlineData("swiss-suspended", CompetitionStatus.Suspended, StageStatus.Suspended, 8, 8, 8)]
    public async Task Swiss_dev_scenario_reaches_expected_state_through_use_casesAsync(
        string scenarioId,
        CompetitionStatus competitionStatus,
        StageStatus stageStatus,
        int expectedSlots,
        int expectedFilledSlots,
        int expectedMatches)
    {
        IScenario[] swiss =
        [
            new SwissDraftEmptyScenario(),
            new SwissReadyOddSevenScenario(),
            new SwissReadyManualPartialScenario(),
            new SwissReadyCasesFullNoMatchesScenario(),
            new SwissReadyPartialMatchesScenario(),
            new SwissReadyRoundOneCompleteScenario(),
            new SwissRunningRoundOneUnplayedScenario(),
            new SwissRunningRoundOneCompleteScenario(),
            new SwissSuspendedScenario()
        ];
        var (store, _) = await RunAsync(swiss.Single(candidate => candidate.Id == scenarioId), SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        var stage = store.AllStages.Should().ContainSingle().Subject;
        competition.Status.Should().Be(competitionStatus);
        stage.Status.Should().Be(stageStatus);
        stage.IsSwiss.Should().BeTrue();
        stage.Slots.Should().HaveCount(expectedSlots);
        stage.Slots.Count(slot => slot.EntryId is not null).Should().Be(expectedFilledSlots);
        store.Matches.Should().HaveCount(expectedMatches);
        switch (scenarioId)
        {
            case "swiss-running-r1-complete":
                store.Matches.Should().OnlyContain(match => match.Status == MatchStatus.Finished);
                break;
            case "swiss-suspended":
                stage.Matchdays.Should().HaveCount(2);
                store.Matches.Should().Contain(match => match.Status == MatchStatus.Finished)
                    .And.Contain(match => match.Status == MatchStatus.Scheduled);
                break;
        }
    }

    [Theory]
    [InlineData(SeedProgress.Prepared, CompetitionStatus.Running, 1, 4, 0)]
    [InlineData(SeedProgress.Running, CompetitionStatus.Running, 2, 8, 6)]
    [InlineData(SeedProgress.Finished, CompetitionStatus.Completed, 3, 12, 12)]
    public async Task Swiss_8x3_reaches_progress_through_use_casesAsync(
        SeedProgress progress,
        CompetitionStatus expectedStatus,
        int expectedMatchdays,
        int expectedMatches,
        int expectedFinished)
    {
        var (store, _) = await RunAsync(new Swiss8X3Scenario(), progress);

        store.Competitions.Single().Status.Should().Be(expectedStatus);
        store.AllStages.Single().Matchdays.Should().HaveCount(expectedMatchdays);
        store.Matches.Should().HaveCount(expectedMatches);
        store.Matches.Count(match => match.Status == MatchStatus.Finished).Should().Be(expectedFinished);
    }

    [Fact]
    public async Task Swiss_ready_is_ready_with_empty_casesAsync()
    {
        var (store, _) = await RunAsync(new SwissReadyScenario(), SeedProgress.Prepared);

        store.Competitions.Single().Status.Should().Be(CompetitionStatus.Ready);
        store.AllStages.Single().Status.Should().Be(StageStatus.Ready);
        store.Matches.Should().BeEmpty();
    }

    [Fact]
    public async Task Groups_heterogeneous_draft_seeds_capacities_pots_and_empty_groupsAsync()
    {
        var (store, _) = await RunAsync(new GroupsHeterogeneousDraftScenario(), SeedProgress.Prepared);

        store.Competitions.Should().ContainSingle().Which.Status.Should().Be(CompetitionStatus.Draft);
        var stage = store.AllStages.Should().ContainSingle().Subject;
        stage.Groups.Select(group => group.Capacity).Should().Equal(6, 4, 3);
        stage.Groups.Should().OnlyContain(group => group.EntryIds.Count == 0);
        stage.CompositionEntries.Should().HaveCount(13);
        stage.Regulation.DrawRules!.PotRules!.NumberOfPots.Should().Be(6);
        stage.Regulation.DrawRules.Constraints.Should().BeEmpty();
    }

    [Fact]
    public async Task Groups_heterogeneous_draft_group_draw_generates_end_to_endAsync()
    {
        var (store, useCases) = await RunAsync(new GroupsHeterogeneousDraftScenario(), SeedProgress.Prepared);
        var stage = store.AllStages.Should().ContainSingle().Subject;

        var created = await useCases.CreateDrawAsync(stage.Id, DrawResolutionKind.Group);
        var drawId = new DrawId(created.DrawId);
        await useCases.ConfigureDrawInputsAsync(stage.Id, drawId);

        var generated = await useCases.GenerateDrawAsync(stage.Id, drawId);

        generated.IsResolved.Should().BeTrue();
        generated.IsNoSolution.Should().BeFalse();
        generated.ResolutionState.Should().Be(DrawResolutionState.Resolved);
        store.DrawsByStage.For(stage.Id).GetDraw(drawId).Resolution.State.Should().Be(DrawResolutionState.Resolved);
    }

    [Fact]
    public async Task Groups_heterogeneous_to_ko_plays_groups_and_leaves_qual_pendingAsync()
    {
        var (store, useCases) = await RunAsync(new GroupsHeterogeneousToKoScenario(), SeedProgress.Prepared);

        var (competition, groups, knockout) = TwoStages(store);
        competition.Status.Should().Be(CompetitionStatus.Running);
        groups.Status.Should().Be(StageStatus.Running);
        groups.Groups.Select(group => group.Capacity).Should().Equal(4, 4, 5);
        groups.Matchdays.Should().HaveCount(5);
        store.Matches.Where(match => match.StageId == groups.Id).Should().OnlyContain(match => match.Status == MatchStatus.Finished);
        knockout.Status.Should().Be(StageStatus.Draft);
        knockout.CompositionEntries.Should().BeEmpty();
        groups.Regulation.QualificationRules!.Paths.Should().HaveCount(8);
        groups.Regulation.QualificationRules.Paths.Should().Contain(path =>
            path.Source.Scope == RankingScope.AcrossGroups);

        await useCases.ApplyQualificationAsync(groups.Id);
        knockout = store.AllStages.Single(stage => stage.Id == competition.StageIds[1]);
        knockout.CompositionEntries.Should().HaveCount(8);
    }

    [Fact]
    public async Task Groups_to_ko_mid_draws_qualified_population_into_quarter_placesAsync()
    {
        var (store, _) = await RunAsync(new GroupsToKoMidScenario(), SeedProgress.Prepared);

        var (competition, groups, ko) = TwoStages(store);
        competition.Status.Should().Be(CompetitionStatus.Running);
        groups.Status.Should().Be(StageStatus.Completed);
        ko.Status.Should().Be(StageStatus.Draft);
        ko.CompositionEntries.Should().HaveCount(4);
        ko.Slots.Count(slot => slot.EntryId is not null).Should().Be(4);
        store.DrawsByStage.For(ko.Id).Draws.Should().Contain(draw => draw.Kind == DrawResolutionKind.Slot && draw.Status == DrawStatus.Published);
    }

    [Fact]
    public async Task Qual_auto_place_mid_places_qualified_without_drawAsync()
    {
        var (store, _) = await RunAsync(new QualAutoPlaceMidScenario(), SeedProgress.Prepared);

        var (_, _, quarter) = TwoStages(store);
        quarter.Status.Should().Be(StageStatus.Draft);
        quarter.CompositionEntries.Should().HaveCount(4);
        store.DrawsByStage.For(quarter.Id).Draws.Should().BeEmpty();
        var occupants = quarter.Slots.Where(slot => slot.EntryId is not null).Select(slot => slot.EntryId!.Value).ToArray();
        occupants.Should().HaveCount(4).And.OnlyHaveUniqueItems();
        occupants.Should().BeSubsetOf(quarter.CompositionEntries.Select(entry => entry.EntryId));
    }

    [Fact]
    public async Task Qual_hybrid_auto_draw_mid_draws_only_the_runners_upAsync()
    {
        var (store, _) = await RunAsync(new QualHybridAutoDrawMidScenario(), SeedProgress.Prepared);

        var (_, _, quarter) = TwoStages(store);
        quarter.CompositionEntries.Should().HaveCount(4);
        quarter.Slots.Count(slot => slot.EntryId is not null).Should().Be(4);
        store.DrawsByStage.For(quarter.Id).Draws.Should().ContainSingle(draw =>
            draw.Kind == DrawResolutionKind.Slot && draw.Status == DrawStatus.Published);
        store.DrawsByStage.For(quarter.Id).Draws.Single().Inputs!.Entries.Should().HaveCount(2);
    }

    [Fact]
    public async Task Prog_auto_place_mid_completes_quarters_and_fills_semisAsync()
    {
        var (store, _) = await RunAsync(new ProgAutoPlaceMidScenario(), SeedProgress.Prepared);

        var (_, quarter, semi) = TwoStages(store);
        quarter.Status.Should().Be(StageStatus.Completed);
        semi.Status.Should().Be(StageStatus.Draft);
        semi.CompositionEntries.Should().HaveCount(4);
        semi.Slots.Count(slot => slot.EntryId is not null).Should().Be(4);
        store.DrawsByStage.For(semi.Id).Draws.Should().BeEmpty();
    }

    [Fact]
    public async Task Qual_form_to_champ_mid_records_form_path_resolutionsAsync()
    {
        var (store, _) = await RunAsync(new QualFormToChampMidScenario(), SeedProgress.Prepared);

        var (_, groups, champ) = TwoStages(store);
        groups.Status.Should().Be(StageStatus.Completed);
        champ.Status.Should().Be(StageStatus.Draft);
        champ.CompositionEntries.Should().HaveCount(4);
        champ.FormPathResolutions.Should().HaveCount(2);
        groups.Regulation.QualificationRules!.Paths.Should().OnlyContain(path => path.Destination.TargetsForm);
    }

    [Fact]
    public async Task Qual_form_champ_ready_partial_blocks_materialize_and_startAsync()
    {
        var (store, _) = await RunAsync(new QualFormChampReadyPartialScenario(), SeedProgress.Prepared);

        var (competition, groups, champ) = TwoStages(store);
        champ.Status.Should().Be(StageStatus.Ready);
        champ.CompositionEntries.Should().HaveCount(2);
        var hub = StructureViewAssembler.Assemble(competition, [groups, champ], store.DrawsByStage, new Dictionary<StageId, StageStandingPenalties>()).Stages
            .Single(stage => stage.StageId == champ.Id.Value);
        hub.MatchCount.Should().Be(0);
        hub.Materialize!.CommandEnabled.Should().BeFalse();
        hub.Materialize.DisabledReason.Should().Be(StructureMaterializeDisabledReasons.PhaseRosterIncomplete);
        hub.Lifecycle!.Transition.Enabled.Should().BeFalse();
    }

    [Fact]
    public async Task Qual_form_champ_ready_full_allows_materialize_blocks_startAsync()
    {
        var (store, _) = await RunAsync(new QualFormChampReadyFullScenario(), SeedProgress.Prepared);

        var (competition, groups, champ) = TwoStages(store);
        competition.Status.Should().Be(CompetitionStatus.Ready);
        champ.CompositionEntries.Should().HaveCount(4);
        var hub = StructureViewAssembler.Assemble(competition, [groups, champ], store.DrawsByStage, new Dictionary<StageId, StageStandingPenalties>()).Stages
            .Single(stage => stage.StageId == champ.Id.Value);
        hub.Materialize!.CommandEnabled.Should().BeTrue();
        hub.Materialize.DeterminedCount.Should().Be(6);
        hub.Lifecycle!.Transition.Enabled.Should().BeFalse();
    }

    [Fact]
    public async Task Qual_form_champ_running_has_materialized_matchesAsync()
    {
        var (store, _) = await RunAsync(new QualFormChampRunningScenario(), SeedProgress.Prepared);

        var (competition, _, champ) = TwoStages(store);
        competition.Status.Should().Be(CompetitionStatus.Running);
        champ.Status.Should().Be(StageStatus.Running);
        store.Matches.Count(match => match.StageId == champ.Id).Should().Be(6);
    }

    [Theory]
    [InlineData(typeof(CupDrawPendingScenario), 0, true)]
    [InlineData(typeof(CupCompositionPartialScenario), 10, false)]
    [InlineData(typeof(CupCompositionCompleteScenario), 16, true)]
    public async Task Cup_composition_ladder_stays_draftAsync(Type scenarioType, int composition, bool drawRules)
    {
        var (store, _) = await RunAsync((IScenario)Activator.CreateInstance(scenarioType)!, SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(CompetitionStatus.Draft);
        var stage = store.AllStages.Should().ContainSingle().Subject;
        stage.CompositionEntries.Should().HaveCount(composition);
        stage.Slots.Should().OnlyContain(slot => slot.EntryId == null);
        (stage.Regulation.DrawRules is not null).Should().Be(drawRules);
    }

    [Fact]
    public async Task Groups_draw_pending_has_pots_and_empty_groupsAsync()
    {
        var (store, _) = await RunAsync(new GroupsDrawPendingScenario(), SeedProgress.Prepared);

        store.Competitions.Should().ContainSingle().Which.Status.Should().Be(CompetitionStatus.Draft);
        var stage = store.AllStages.Should().ContainSingle().Subject;
        stage.CompositionEntries.Should().HaveCount(16);
        stage.Groups.Should().HaveCount(4).And.OnlyContain(group => group.EntryIds.Count == 0);
        stage.Regulation.DrawRules!.PotRules.Should().NotBeNull();
    }

    [Fact]
    public async Task Groups_manual_placement_seeds_three_placement_statesAsync()
    {
        var (store, _) = await RunAsync(new GroupsManualPlacementScenario(), SeedProgress.Prepared);

        store.Competitions.Should().HaveCount(3);
        var ready = store.Competitions.Single(c => c.Name.Value.EndsWith("match", StringComparison.Ordinal));
        ready.Status.Should().Be(CompetitionStatus.Ready);
        var readyStage = store.AllStages.Single(stage => stage.Id == ready.StageIds[0]);
        readyStage.Status.Should().Be(StageStatus.Ready);
        readyStage.Groups.Select(group => group.EntryIds.Count).Should().Equal(3, 4);
        store.Matches.Should().NotBeEmpty().And.OnlyContain(m => m.StageId == readyStage.Id);
        store.Competitions.Where(c => c != ready).Should().OnlyContain(c => c.Status == CompetitionStatus.Draft);
    }

    [Fact]
    public async Task Championship_structure_draft_has_composition_and_stays_draftAsync()
    {
        var (store, _) = await RunAsync(new ChampionshipStructureDraftScenario(), SeedProgress.Prepared);

        store.Competitions.Should().ContainSingle().Which.Status.Should().Be(CompetitionStatus.Draft);
        store.AllStages.Should().ContainSingle().Which.Status.Should().Be(StageStatus.Draft);
        store.AllStages.Single().CompositionEntries.Should().HaveCount(8);
        store.Matches.Should().BeEmpty();
    }

    [Fact]
    public async Task Flux_qualif_draft_wires_auto_place_intentsAsync()
    {
        var (store, _) = await RunAsync(new FluxQualifDraftScenario(), SeedProgress.Prepared);

        var (competition, groups, quarter) = TwoStages(store);
        competition.Status.Should().Be(CompetitionStatus.Draft);
        var rules = groups.Regulation.QualificationRules!;
        rules.Intents.Should().ContainSingle().Which.DestinationSlotKeys.Should().HaveCount(4);
        rules.Intents.Should().OnlyContain(intent => !intent.TargetsPopulation);
        rules.Paths.Should().OnlyContain(path => !path.Destination.TargetsPopulation);
        quarter.Slots.Should().HaveCount(4);
    }

    [Fact]
    public async Task Flux_qual_form_draft_wires_for_form_intentsAsync()
    {
        var (store, _) = await RunAsync(new FluxQualFormDraftScenario(), SeedProgress.Prepared);

        var (competition, groups, champ) = TwoStages(store);
        competition.Status.Should().Be(CompetitionStatus.Draft);
        competition.Entries.Should().HaveCount(6);
        groups.Groups.Should().HaveCount(2);
        groups.Regulation.QualificationRules!.Intents.Should().ContainSingle(intent => intent.TargetsForm);
        groups.Regulation.QualificationRules.Paths.Should().HaveCount(2)
            .And.OnlyContain(path => path.Destination.TargetsForm);
        champ.CompositionEntries.Should().HaveCount(2);
        champ.FormPathResolutions.Should().BeEmpty();
        champ.Slots.Should().BeEmpty();
        champ.Groups.Should().BeEmpty();
    }

    [Fact]
    public async Task Flux_prog_group_draft_wires_for_group_progressionAsync()
    {
        var (store, _) = await RunAsync(new FluxProgGroupDraftScenario(), SeedProgress.Prepared);

        var (competition, semi, groups) = TwoStages(store);
        competition.Status.Should().Be(CompetitionStatus.Draft);
        groups.Groups.Should().HaveCount(2);
        semi.Regulation.ProgressionRules!.Paths.Should().HaveCount(2).And.OnlyContain(path =>
            path.Destination.TargetsGroup && path.Outcome == ProgressionOutcome.Winner);
        groups.CompositionEntries.Should().BeEmpty();
    }

    [Theory]
    [InlineData(typeof(FluxProgPlacementDraftScenario), 3)]
    [InlineData(typeof(FluxEmptyRelationsDraftScenario), 2)]
    [InlineData(typeof(FluxFullGraphDraftScenario), 4)]
    public async Task Flux_draft_graphs_stay_draftAsync(Type scenarioType, int stageCount)
    {
        var (store, _) = await RunAsync((IScenario)Activator.CreateInstance(scenarioType)!, SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(CompetitionStatus.Draft);
        competition.StageIds.Should().HaveCount(stageCount);
        store.AllStages.Should().OnlyContain(stage => stage.Status == StageStatus.Draft);
        if (stageCount > 2)
        {
            var awards = store.AllStages
                .Where(stage => stage.Regulation.FinalRankingRules is not null)
                .SelectMany(stage => stage.Regulation.FinalRankingRules!.Paths)
                .Select(path => path.Rank);
            awards.Should().BeEquivalentTo([1, 2, 3, 4]);
        }
    }

    [Fact]
    public async Task Confrontation_multi_round_seeds_a_cup_tree_with_feed_linksAsync()
    {
        var (store, _) = await RunAsync(new ConfrontationMultiRoundScenario(), SeedProgress.Prepared);

        var (competition, tableau, downstream) = TwoStages(store);
        competition.Status.Should().Be(CompetitionStatus.Draft);
        tableau.Status.Should().Be(StageStatus.Draft);
        tableau.CupShape!.FirstRoundConfrontations.Should().Be(4);
        tableau.CupShape.RoundCount.Should().Be(3);
        tableau.Regulation.DrawRules.Should().BeNull();
        tableau.CompositionEntries.Should().HaveCount(8);
        tableau.BracketPairs.Should().HaveCount(7);
        tableau.BracketPairs.Where(pair => pair.RoundNumber > 1).Should().OnlyContain(pair =>
            pair.SlotAFeed != null && pair.SlotBFeed != null);
        var rounds = tableau.Rounds.OrderBy(round => round.CupTreeRoundNumber).ToArray();
        rounds.Select(round => round.Name).Should().Equal("Quarts de finale", "Demi-finales", "Finale");
        rounds.Select(round => round.TieFormat!.NumberOfLegs).Should().Equal(TieFormat.SingleLeg, TieFormat.TwoLegs, TieFormat.SingleLeg);
        Stage.ResolveEffectiveDefault(tableau.Regulation).NumberOfLegs.Should().Be(TieFormat.TwoLegs);
        downstream.Regulation.ProgressionRules?.Paths.Should().BeNullOrEmpty();

        var schematic = StageSchematicAssembler.Assemble(tableau, store.DrawsByStage.For(tableau.Id), competition, [tableau, downstream], new Dictionary<StageId, StageStandingPenalties>());
        schematic.FeedWires.Should().Contain(wire =>
            wire.SourcePairKey == "P1"
            && wire.TargetSlotKey.StartsWith("T2-", StringComparison.Ordinal)
            && wire.Outcome == ProgressionOutcome.Winner);
    }

    [Fact]
    public async Task Regulation_demo_splits_confrontation_segments_by_formatAsync()
    {
        var (store, _) = await RunAsync(new RegulationDemoScenario(), SeedProgress.Prepared);

        var (competition, groups, knockout) = TwoStages(store);
        competition.Status.Should().Be(CompetitionStatus.Draft);
        competition.Regulation.EntryRules.MaximumTeams.Should().Be(16);
        groups.Regulation.DrawRules!.PotRules.Should().NotBeNull();
        groups.Regulation.QualificationRules!.Paths.Should().OnlyContain(path => path.Destination.StageId.Equals(knockout.Id));
        knockout.Regulation.FinalRankingRules!.Paths.Select(path => path.Rank).Should().BeEquivalentTo([1, 2]);
        knockout.Rounds.OrderBy(round => round.CupTreeRoundNumber).Select(round => round.Name)
            .Should().Equal("Quarts de finale", "Demi-finales", "Finale");

        var hub = StructureViewAssembler.Assemble(competition, [groups, knockout], store.DrawsByStage, new Dictionary<StageId, StageStandingPenalties>()).Stages
            .Single(stage => stage.StageId == knockout.Id.Value);
        hub.ConfrontationSegments.Should().HaveCount(2);
        hub.ConfrontationSegments[0].Rounds.Select(round => round.Name).Should().Equal("Quarts de finale", "Demi-finales");
        hub.ConfrontationSegments[1].Rounds.Select(round => round.Name).Should().Equal("Finale");
    }

    [Fact]
    public async Task Regulation_tie_homogeneous_uses_rich_two_legs_finalAsync()
    {
        var (store, _) = await RunAsync(new RegulationTieHomogeneousScenario(), SeedProgress.Prepared);

        store.Competitions.Should().ContainSingle().Which.Status.Should().Be(CompetitionStatus.Draft);
        var final = store.AllStages.Should().ContainSingle().Subject;
        Stage.ResolveEffectiveDefault(final.Regulation).NumberOfLegs.Should().Be(TieFormat.TwoLegs);
        final.Rounds.Should().ContainSingle().Which.TieFormat!.PenaltyShootoutRule.Should().NotBeNull();
        final.Regulation.FinalRankingRules!.Paths.Should().HaveCount(2);
    }

    [Fact]
    public async Task Structure_materialize_recette_seeds_reachable_materialize_statesAsync()
    {
        var (store, _) = await RunAsync(new StructureMaterializeRecetteScenario(), SeedProgress.Prepared);

        store.Competitions.Select(c => c.Name.Value[..10]).Should().Equal(
            "RECETTE G1", "RECETTE G3", "RECETTE C1", "RECETTE C2", "RECETTE C3", "RECETTE R3");

        var g1 = single("RECETTE G1");
        g1.Stage.Status.Should().Be(StageStatus.Ready);
        g1.Competition.Status.Should().Be(CompetitionStatus.Draft);
        g1.Matches.Should().BeEmpty();

        var g3 = single("RECETTE G3");
        g3.Stage.Status.Should().Be(StageStatus.Ready);
        g3.Matches.Should().HaveCount(6);

        var c1 = single("RECETTE C1");
        c1.Stage.Status.Should().Be(StageStatus.Draft);
        c1.Stage.Slots.Count(slot => slot.EntryId is not null).Should().Be(2);
        c1.Matches.Should().BeEmpty();

        var c2 = single("RECETTE C2");
        c2.Stage.Status.Should().Be(StageStatus.Ready);
        c2.Competition.Status.Should().Be(CompetitionStatus.Draft);
        c2.Stage.Slots.Count(slot => slot.EntryId is not null).Should().Be(4);
        var c2Hub = hub(c2);
        c2Hub.Materialize!.MaterializedCount.Should().Be(1);
        c2Hub.Materialize.DeterminedCount.Should().Be(2);
        c2Hub.Materialize.EligibleCount.Should().Be(3);

        var c3 = single("RECETTE C3");
        c3.Stage.Status.Should().Be(StageStatus.Ready);
        store.DrawsByStage.For(c3.Stage.Id).Draws.Should().NotBeEmpty();
        c3.Matches.Should().HaveCount(4);
        var c3Hub = hub(c3);
        c3Hub.Materialize!.MaterializedCount.Should().Be(c3Hub.Materialize.DeterminedCount);
        c3Hub.Materialize.CommandEnabled.Should().BeFalse();

        var r3 = single("RECETTE R3");
        r3.Competition.Status.Should().Be(CompetitionStatus.Running);
        r3.Stage.Status.Should().Be(StageStatus.Running);
        r3.Matches.Should().HaveCount(6);
        return;

        (Competition Competition, Stage Stage, Match[] Matches) single(string prefix)
        {
            var competition = store.Competitions.Single(c => c.Name.Value.StartsWith(prefix, StringComparison.Ordinal));
            var stage = store.AllStages.Single(s => s.Id == competition.StageIds.Single());
            return (competition, stage, [.. store.Matches.Where(match => match.StageId == stage.Id)]);
        }

        StructureStageHubSummaryDto hub((Competition Competition, Stage Stage, Match[] Matches) seeded) =>
            StructureViewAssembler.Assemble(
                    seeded.Competition,
                    [seeded.Stage],
                    store.DrawsByStage,
                    new Dictionary<StageId, StageStandingPenalties>(),
                    matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
                    {
                        [seeded.Stage.Id] =
                        [
                            .. seeded.Matches.Select(match => new MatchSummaryRow(
                                match.Id,
                                match.StageId,
                                match.Status,
                                match.HomeEntryId,
                                match.AwayEntryId,
                                match.Result,
                                match.HasObservedLive))
                        ]
                    })
                .Stages.Single();
    }

    [Fact]
    public async Task Ctrl_o3_mat_recette_seeds_suspended_and_ready_phasesAsync()
    {
        var (store, _) = await RunAsync(new CtrlO3MatRecetteScenario(), SeedProgress.Prepared);

        store.Competitions.Should().HaveCount(8).And.OnlyContain(c => c.Name.Value.Contains("CTRL-O3-MAT", StringComparison.Ordinal));

        var s1 = primary("S1");
        s1.Competition.Status.Should().Be(CompetitionStatus.Suspended);
        s1.Stage.Status.Should().Be(StageStatus.Suspended);
        s1.Matches.Should().HaveCount(6);
        s1.Matches.Count(match => match.Status == MatchStatus.Finished).Should().Be(3);

        var s2 = primary("S2");
        s2.Competition.Status.Should().Be(CompetitionStatus.Running);
        s2.Stage.Status.Should().Be(StageStatus.Suspended);

        var s3 = findCompetition("S3");
        s3.Status.Should().Be(CompetitionStatus.Running);
        var champ = store.AllStages.Single(stage => stage.Id == s3.StageIds[1]);
        champ.Status.Should().Be(StageStatus.Suspended);
        store.Matches.Count(match => match.StageId == champ.Id).Should().Be(6);

        var s4 = primary("S4");
        s4.Stage.Status.Should().Be(StageStatus.Suspended);
        s4.Matches.Should().HaveCount(4);

        foreach (var (key, composition, placed) in new[] { ("S5", 8, 0), ("S6", 8, 2), ("S7", 5, 0) })
        {
            var cup = primary(key);
            cup.Competition.Status.Should().Be(CompetitionStatus.Ready, key);
            cup.Stage.Status.Should().Be(StageStatus.Ready, key);
            cup.Stage.CompositionEntries.Should().HaveCount(composition, key);
            cup.Stage.Slots.Count(slot => slot.EntryId is not null).Should().Be(placed, key);
            cup.Matches.Should().BeEmpty(key);
        }

        var s8 = primary("S8");
        s8.Competition.Status.Should().Be(CompetitionStatus.Running);
        s8.Stage.Status.Should().Be(StageStatus.Suspended);
        s8.Stage.Slots.Count(slot => slot.EntryId is not null).Should().Be(8);
        s8.Matches.Should().HaveCount(4).And.OnlyContain(match => match.ParticipantsResolved);
        return;

        Competition findCompetition(string key) =>
            store.Competitions.Single(c => c.Name.Value.StartsWith($"CTRL-O3-MAT {key} ", StringComparison.Ordinal));

        (Competition Competition, Stage Stage, Match[] Matches) primary(string key)
        {
            var found = findCompetition(key);
            var stage = store.AllStages.Single(s => s.Id == found.StageIds[0]);
            return (
                found,
                stage,
                [.. store.Matches.Where(match => match.StageId == stage.Id)]);
        }
    }

    [Theory]
    [InlineData(SeedProgress.Prepared, 0)]
    [InlineData(SeedProgress.Running, 50)]
    [InlineData(SeedProgress.Finished, 100)]
    public async Task Ligue1_template_plays_its_dataset_league_through_the_productAsync(SeedProgress progress, int playedPercent)
    {
        var template = new Ligue1Template();
        var (store, _) = await RunAsync(template, progress);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Name.Value.Should().Be("Ligue 1");
        competition.ShortName.Should().NotBeNull();
        competition.ScheduledStart.Should().NotBeNull();
        competition.Entries.Should().HaveCount(18).And.OnlyContain(entry => entry.LogoMediaId != null);
        var datasetNames = DatasetCatalog.LoadFromAssembly(typeof(DatasetCatalog).Assembly).Get("ligue-1").Teams.Select(team => team.DisplayName);
        competition.Entries.Select(entry => entry.DisplayName).Should().BeEquivalentTo(datasetNames);
        var stage = store.AllStages.Should().ContainSingle().Subject;
        stage.Name.Value.Should().Be("Championnat");
        store.Matches.Should().HaveCount(18 * 17);
        (store.Matches.Count(match => match.Status == MatchStatus.Finished) * 100 / store.Matches.Count).Should().Be(playedPercent);
    }

    [Fact]
    public async Task Champions_league_template_runs_eight_groups_of_fourAsync()
    {
        var (store, _) = await RunAsync(new ChampionsLeagueTemplate(), SeedProgress.Prepared);

        store.Competitions.Should().ContainSingle().Which.Status.Should().Be(CompetitionStatus.Running);
        var stage = store.AllStages.Should().ContainSingle().Subject;
        stage.Groups.Should().HaveCount(8).And.OnlyContain(group => group.EntryIds.Count == 4);
        store.Matches.Should().HaveCount(8 * 6);
    }

    public static TheoryData<string, int, int> CupTemplates => new()
    {
        { "coupe-de-france", 5, 31 },
        { "euro-across-groups", 5, 36 + 15 },
        { "world-cup", 6, 48 + 16 }
    };

    [Theory]
    [MemberData(nameof(CupTemplates))]
    public async Task Cup_templates_play_every_phase_to_a_completed_competitionAsync(string templateId, int phases, int matches)
    {
        var template = new TemplateCatalog([new CoupeDeFranceTemplate(), new EuroAcrossGroupsTemplate(), new WorldCupTemplate()]).Get(templateId);
        var (store, _) = await RunAsync(template, SeedProgress.Prepared);

        store.Competitions.Should().ContainSingle().Which.Status.Should().Be(CompetitionStatus.Completed);
        store.AllStages.Should().HaveCount(phases).And.OnlyContain(stage => stage.Status == StageStatus.Completed);
        store.Matches.Should().HaveCount(matches).And.OnlyContain(match => match.Status == MatchStatus.Finished);
        var sheeted = store.Matches.Where(match => match.DeclaredParticipations.Count > 0).ToList();
        store.AllStages.Should().OnlyContain(
            stage => sheeted.Any(match => match.StageId == stage.Id),
            "the last round each phase plays gets match sheets");
        sheeted.Should().OnlyContain(match => match.DeclaredParticipations.Count >= 22)
            .And.OnlyContain(match => match.RecordedGoals.Count == match.Result!.Score.HomeGoals + match.Result.Score.AwayGoals);
        store.AllSchedules.SelectMany(schedule => schedule.Placements).Should().NotBeEmpty();
        if (templateId == "coupe-de-france")
        {
            store.AllStages.Should().OnlyContain(stage => store.DrawsByStage.For(stage.Id).Draws.Count == 1, "every round is drawn onto its places");
        }

        // Coupe de France: every phase is drawn onto its places. Euro / World Cup: the round of 16 is drawn,
        // later phases take the previous winners on their places (WhoFeeds = Progression).
        var competition = store.Competitions.Single();
        var knockouts = competition.StageIds.Skip(1).Select(id => store.AllStages.Single(stage => stage.Id == id)).ToList();
        foreach (var (knockout, index) in knockouts.Select((knockout, index) => (knockout, index)))
        {
            var expected = templateId == "coupe-de-france" || index == 0 ? FeedKind.Draw : FeedKind.Progression;
            StageSchematicAssembler.Assemble(knockout, store.DrawsByStage.For(knockout.Id), competition, [.. store.AllStages], new Dictionary<StageId, StageStandingPenalties>()).Cases
                .Should().OnlyContain(c => c.FeedOrigin != null && c.FeedOrigin.Kind == expected, knockout.Name.Value);
        }
    }

    [Fact]
    public async Task Invariants_exec_undecidable_is_a_product_draft_whose_semi_prepare_is_refusedAsync()
    {
        var (store, useCases) = await RunAsync(new InvariantsExecUndecidableScenario(), SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(CompetitionStatus.Draft);
        var semi = store.AllStages.Single(stage => stage.Name.Value == "Demi-finales");
        semi.Status.Should().Be(StageStatus.Draft);
        var final = store.AllStages.Single(stage => stage.Name.Value == "Finale");
        StructureViewAssembler.Assemble(competition, [.. store.AllStages], store.DrawsByStage, new Dictionary<StageId, StageStandingPenalties>()).Stages.Single(stage => stage.StageId == final.Id.Value)
            .StructureIssues.Should().NotContain(CompetitionFlowAnalyzer.ConfrontationUndecidable);

        // Same witnesses as the PostgreSQL recette test: the semi carries the diagnostic and its prepare gate refuses,
        // in the Domain-level step and through the product.
        CompetitionFlowAnalyzer.AnalyzeExecution([semi]).Should()
            .Contain(diagnostic => diagnostic.Code == CompetitionFlowAnalyzer.ConfrontationUndecidable);
        var semiAlone = () => PrepareStage.Execute(semi, new Dictionary<StageId, StageDraws>(), [.. store.AllStages], new ControlledClock(Epoch));
        semiAlone.Should().Throw<ApplicationFailureException>().WithMessage("*ConfrontationUndecidable*");
        var prepare = () => useCases.PrepareStageAsync(semi.Id);
        await prepare.Should().ThrowAsync<ApplicationFailureException>().WithMessage("*ConfrontationUndecidable*");
    }

    [Fact]
    public async Task Structure_graph_invalid_forges_only_the_dangling_qualificationAsync()
    {
        var (store, useCases) = await RunAsync(new StructureGraphInvalidScenario(), SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(CompetitionStatus.Draft);
        store.AllStages.Select(stage => stage.Name.Value).Should()
            .BeEquivalentTo("Poules", "Barrages", "Finale", "Match pour la 3e place");
        var structure = await useCases.GetStructureViewAsync(competition.Id);
        structure.Readiness.Blockers.Should().Contain(StructureViewAssembler.BlockerStructureGraphInvalid);
        structure.Stages.Single(stage => stage.Name == "Poules").StructureIssues.Should().NotBeNull().And
            .Contain(StructureViewAssembler.IssueDanglingQualificationTarget);
    }

    [Fact]
    public async Task Resolution_visual_states_come_from_product_storiesAsync()
    {
        var (store, _) = await RunAsync(new ResolutionVisualRecetteScenario(), SeedProgress.Prepared);

        store.Competitions.Select(c => c.Name.Value).Should().Equal(ResolutionVisualRecetteChecks.Names);
        foreach (var competition in store.Competitions)
        {
            Stage[] stages = [.. competition.StageIds.Select(id => store.AllStages.Single(stage => stage.Id == id))];
            Match[] matches = [.. store.Matches.Where(match => competition.StageIds.Contains(match.StageId))];
            ResolutionVisualRecetteChecks.Check(competition, stages, store.DrawsByStage, matches);
        }
    }

    [Fact]
    public async Task Freshness_actions_reach_each_state_through_the_product_storyAsync()
    {
        var (store, _) = await RunAsync(new FreshnessActionsRecetteScenario(), SeedProgress.Prepared);

        var competition = store.Competitions.Single();
        Stage[] stages = [.. competition.StageIds.Select(id => store.AllStages.Single(stage => stage.Id == id))];
        FreshnessActionsRecetteChecks.Check(competition, stages, store.DrawsByStage, [.. store.Matches]);
    }

    [Fact]
    public async Task Cascade_replace_seeds_stale_occupants_the_product_can_replaceAsync()
    {
        var (store, _) = await RunAsync(new CascadeReplaceRecetteScenario(), SeedProgress.Prepared);

        store.Competitions.Should().HaveCount(5);
        foreach (var competition in store.Competitions)
        {
            Stage[] stages = [.. competition.StageIds.Select(id => store.AllStages.Single(stage => stage.Id == id))];
            Match[] matches = [.. store.Matches.Where(match => competition.StageIds.Contains(match.StageId))];
            CascadeReplaceRecetteChecks.Check(competition, stages, store.DrawsByStage, matches);
        }
    }

    [Fact]
    public async Task Deferred_participants_plan_semis_before_qualificationAsync()
    {
        var (store, _) = await RunAsync(new DeferredParticipantsRecetteScenario(), SeedProgress.Prepared);

        store.Competitions.Select(c => c.Name.Value).Should().Equal(
            DeferredParticipantsRecetteNames.Planned,
            DeferredParticipantsRecetteNames.OneSide,
            DeferredParticipantsRecetteNames.BothSides,
            DeferredParticipantsRecetteNames.PoolStanding);

        var planned = semiOf(DeferredParticipantsRecetteNames.Planned);
        planned.HomeEntryId.Should().BeNull();
        planned.AwayEntryId.Should().BeNull();
        var oneSide = semiOf(DeferredParticipantsRecetteNames.OneSide);
        oneSide.ParticipantsResolved.Should().BeFalse();
        new[] { oneSide.HomeEntryId, oneSide.AwayEntryId }.Count(id => id is not null).Should().Be(1);
        var both = semiOf(DeferredParticipantsRecetteNames.BothSides);
        both.HomeEntryId.Should().NotBeNull();
        both.AwayEntryId.Should().NotBeNull().And.NotBe(both.HomeEntryId);
        var poolSemi = semiOf(DeferredParticipantsRecetteNames.PoolStanding);
        poolSemi.ParticipantsResolved.Should().BeFalse();
        poolSemi.Status.Should().Be(MatchStatus.Scheduled);
        store.Matches.Count(m => m.Status == MatchStatus.Finished).Should().Be(4);
        return;

        Match semiOf(string name)
        {
            var (competition, _, semi) = TwoStages(store, store.Competitions.Single(c => c.Name.Value == name));
            competition.Status.Should().Be(CompetitionStatus.Running);
            semi.Name.Value.Should().Be("Demi-finale");
            return store.Matches.Should().ContainSingle(m => m.StageId == semi.Id).Subject;
        }
    }

    [Fact]
    public async Task Resolution_freshness_qual_slot_places_league_winner_on_terminalAsync()
    {
        var (store, _) = await RunAsync(new ResolutionFreshnessQualSlotScenario(), SeedProgress.Prepared);

        store.Competitions.Select(c => c.Name.Value).Should().Equal(
            "RECETTE T3 — Qual slot fraîcheur",
            "RECETTE T3 — Score upstream fraîcheur");
        foreach (var competition in store.Competitions)
        {
            var (_, league, terminal) = TwoStages(store, competition);
            competition.Status.Should().Be(CompetitionStatus.Running);
            league.Name.Value.Should().Be("League");
            terminal.Name.Value.Should().Be("Terminal");
            var match = store.Matches.Should().ContainSingle(m => m.StageId == league.Id).Subject;
            match.Result!.Score.HomeGoals.Should().Be(2);
            match.Result.Score.AwayGoals.Should().Be(0);
            var occupied = terminal.Slots.Where(slot => slot.EntryId is not null).ToArray();
            occupied.Should().ContainSingle().Which.EntryId.Should().Be(match.HomeEntryId);
            occupied[0].Id.Should().Be(TerminalWinnerSlotKey, "the e2e helper replaceQualificationRulesForStaleBadge targets it");
        }
    }

    [Fact]
    public async Task Draft_empty_is_a_bare_draftAsync()
    {
        var (store, _) = await RunAsync(new DraftEmptyScenario(), SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(CompetitionStatus.Draft);
        competition.Entries.Should().BeEmpty();
        competition.StageIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Registration_open_has_three_of_sixteen_entriesAsync()
    {
        var (store, _) = await RunAsync(new RegistrationOpenScenario(), SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(CompetitionStatus.Draft);
        competition.Entries.Should().HaveCount(3);
        competition.Regulation.EntryRules.MinimumTeams.Should().Be(16);
        competition.Regulation.EntryRules.MaximumTeams.Should().Be(16);
    }

    [Fact]
    public async Task Championship_ready_is_ready_with_scheduled_matchesAsync()
    {
        var (store, _) = await RunAsync(new ChampionshipReadyScenario(), SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Name.Value.Should().Be("Championnat Ready", "Host E2E finds it by name");
        competition.Status.Should().Be(CompetitionStatus.Ready);
        store.Matches.Should().HaveCount(28);
        store.Matches.Should().OnlyContain(match => match.Status == MatchStatus.Scheduled);
    }

    [Fact]
    public async Task Championship_archived_is_archivedAsync()
    {
        var (store, _) = await RunAsync(new ChampionshipArchivedScenario(), SeedProgress.Prepared);

        store.Competitions.Should().ContainSingle().Which.Status.Should().Be(CompetitionStatus.Archived);
        store.Matches.Should().OnlyContain(match => match.Status == MatchStatus.Finished);
    }

    [Fact]
    public async Task Groups_suspended_is_suspended_mid_resultsAsync()
    {
        var (store, _) = await RunAsync(new GroupsSuspendedScenario(), SeedProgress.Prepared);

        store.Competitions.Should().ContainSingle().Which.Status.Should().Be(CompetitionStatus.Suspended);
        store.Matches.Should().HaveCount(24, "4 groups of 4");
        store.Matches.Count(match => match.Status == MatchStatus.Finished).Should().Be(12);
    }

    [Fact]
    public async Task Registration_withdrawn_matches_population_witnessAsync()
    {
        var (store, useCases) = await RunAsync(new RegistrationWithdrawnScenario(), SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(CompetitionStatus.Running);
        competition.Entries.Count(entry => entry.Status == EntryStatus.Withdrawn).Should().Be(1);

        // Same witness as the PostgreSQL integration test on this scenario.
        var structure = await useCases.GetStructureViewAsync(competition.Id);
        var hub = structure.Stages.Should().ContainSingle().Subject;
        hub.Status.Should().Be(StageStatus.Running);
        hub.ManualEntryCount.Should().Be(8);
        hub.CompositionEntryCount.Should().Be(8);
        hub.CompositionCapacity.Should().Be(8);
        hub.CompositionIneligibleCount.Should().Be(1);
        structure.Participants.ActiveCount.Should().Be(7);
        structure.Participants.OccupyingCount.Should().Be(8);
        hub.PresentedIssueCodes.Should().NotContain(CompetitionFlowAnalyzer.PopulationShortfall);
    }

    [Fact]
    public async Task Pipeline_seed_is_deterministic_on_ids_fixtures_and_resultsAsync()
    {
        var (first, _) = await RunAsync(new ChampionshipScenario(), SeedProgress.Running);
        var (second, _) = await RunAsync(new ChampionshipScenario(), SeedProgress.Running);

        first.Competitions.Single().Id.Should().Be(second.Competitions.Single().Id);
        entryIds(first).Should().Equal(entryIds(second));
        fixtures(first).Should().Equal(fixtures(second));
        return;

        static IEnumerable<Guid> entryIds(InMemoryPlayUpStore store) =>
            store.Competitions.Single().Entries.Select(entry => entry.Id.Value);

        static IEnumerable<string> fixtures(InMemoryPlayUpStore store)
        {
            var names = store.Competitions.Single().Entries.ToDictionary(entry => entry.Id, entry => entry.DisplayName);
            return store.Matches
                .Select(match =>
                    $"{names[match.HomeEntryId!.Value]}-{names[match.AwayEntryId!.Value]}:{match.Status}:{match.Result}")
                .Order(StringComparer.Ordinal);
        }
    }

    /// <summary>
    /// The Host reads matches from PostgreSQL, which returns rows in no guaranteed order: a seed that picks
    /// "the first" match of a store list builds a different competition on the Host than in these tests.
    /// </summary>
    /// <summary>
    /// No seed runs or suspends a cup whose entry round has an empty slot or a match without its participants.
    /// The invariant belongs to the domain, not to the store: checked here for every seed rather than by replaying
    /// them all on PostgreSQL.
    /// </summary>
    [Theory]
    [MemberData(nameof(SeedIds))]
    public async Task Seed_never_runs_or_suspends_a_cup_with_an_incomplete_entryAsync(string id)
    {
        var (store, _) = await RunSeedAsync(id, reverseListOrder: false);

        var matchesByStage = store.AllStages.ToDictionary(
            stage => stage.Id,
            stage => (IReadOnlyList<Match>)[.. store.Matches.Where(match => match.StageId == stage.Id)]);
        CupSeedEntryIntegrityIntegrationFactsTests.AssertCupEntryIntegrityForActiveStages([.. store.AllStages], matchesByStage, id);
    }

    [Theory]
    [MemberData(nameof(SeedIds))]
    public async Task Seed_does_not_depend_on_the_store_list_orderAsync(string id)
    {
        var (insertionOrder, insertionUseCases) = await RunSeedAsync(id, reverseListOrder: false);
        var (reversedOrder, reversedUseCases) = await RunSeedAsync(id, reverseListOrder: true);

        (await fingerprintAsync(reversedOrder, reversedUseCases)).Should().Equal(await fingerprintAsync(insertionOrder, insertionUseCases));
        return;

        static async Task<IReadOnlyList<string>> fingerprintAsync(InMemoryPlayUpStore store, UseCaseExecutor useCases)
        {
            var lines = new List<string>();
            foreach (var competition in store.Competitions.OrderBy(competition => competition.Name.Value, StringComparer.Ordinal))
            {
                var names = competition.Entries.ToDictionary(entry => entry.Id, entry => entry.DisplayName);
                var view = await useCases.GetStructureViewAsync(competition.Id);
                foreach (var stage in store.AllStages.Where(stage => stage.CompetitionId == competition.Id))
                {
                    var prefix = $"{competition.Name.Value}/{stage.Name.Value}";
                    lines.Add($"{prefix} {stage.Status} " + string.Join(",", stage.Slots.Select(slot => $"{slot.SlotKey}={name(slot.EntryId)}")));
                    lines.AddRange(store.Matches.Where(match => match.StageId == stage.Id)
                        .Select(match => $"{prefix} {name(match.HomeEntryId)}-{name(match.AwayEntryId)}:{match.Status}:{match.Result}"));
                    lines.AddRange((view.Stages.Single(row => row.StageId == stage.Id.Value).ResolutionOccupants ?? [])
                        .Select(occupant =>
                            $"{prefix} {occupant.Target}:{occupant.SlotKey}:{name(new EntryId(occupant.EntryId))}:{occupant.State}"
                            + $":{occupant.StalenessCause}{occupant.IndeterminacyCause}:{occupant.Releasable}"));
                }

                continue;

                string name(EntryId? entryId) => entryId is { } value ? names.GetValueOrDefault(value, "?") : "-";
            }

            return [.. lines.Order(StringComparer.Ordinal)];
        }
    }

    private static Dictionary<string, Func<ScenarioContext, CancellationToken, Task>> Seeds()
    {
        var assembly = typeof(IScenario).Assembly;
        var seeds = new Dictionary<string, Func<ScenarioContext, CancellationToken, Task>>(StringComparer.Ordinal);
        foreach (var type in assembly.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false } && type.GetConstructor(Type.EmptyTypes) is not null))
        {
            switch (Activator.CreateInstance(type))
            {
                case IScenario scenario:
                    seeds[scenario.Id] = scenario.ExecuteAsync;
                    break;
                case ICompetitionTemplate template:
                    seeds[template.Id] = template.ExecuteAsync;
                    break;
            }
        }

        return seeds;
    }

    private static Task<(InMemoryPlayUpStore Store, UseCaseExecutor UseCases)> RunSeedAsync(string id, bool reverseListOrder) =>
        RunAsync(id, Seeds()[id], SeedProgress.Running, reverseListOrder);

    private static (Competition Competition, Stage First, Stage Second) TwoStages(InMemoryPlayUpStore store) =>
        TwoStages(store, store.Competitions.Should().ContainSingle().Subject);

    private static (Competition Competition, Stage First, Stage Second) TwoStages(InMemoryPlayUpStore store, Competition competition)
    {
        competition.StageIds.Should().HaveCount(2);
        return (
            competition,
            store.AllStages.Single(stage => stage.Id == competition.StageIds[0]),
            store.AllStages.Single(stage => stage.Id == competition.StageIds[1]));
    }

    private static Task<(InMemoryPlayUpStore Store, UseCaseExecutor UseCases)> RunAsync(
        IScenario scenario,
        SeedProgress progress,
        bool reverseListOrder = false) =>
        RunAsync(scenario.Id, scenario.ExecuteAsync, progress, reverseListOrder);

    private static Task<(InMemoryPlayUpStore Store, UseCaseExecutor UseCases)> RunAsync(
        ICompetitionTemplate template,
        SeedProgress progress,
        bool reverseListOrder = false) =>
        RunAsync(template.Id, template.ExecuteAsync, progress, reverseListOrder);

    private static async Task<(InMemoryPlayUpStore Store, UseCaseExecutor UseCases)> RunAsync(
        string id,
        Func<ScenarioContext, CancellationToken, Task> execute,
        SeedProgress progress,
        bool reverseListOrder = false)
    {
        var store = new InMemoryPlayUpStore(reverseListOrder);
        var media = new InMemoryPlayUpStore.InMemoryMedia();
        var clock = new ControlledClock(Epoch);
        var ids = new DeterministicIdFactory(id, 42);

        // Same wiring as SeedExecution.
        var unitOfWork = new RequestScopedUnitOfWork(store);
        var useCases = new UseCaseExecutor(
            store,
            store,
            store,
            store,
            store,
            store,
            unitOfWork,
            clock,
            media,
            new DeterministicIdentityGenerator(ids),
            new SeededRandomSource(ids.Seed("draws")),
            NullLogger<UseCaseExecutor>.Instance);
        var context = new ScenarioContext(
            id,
            seed: 42,
            progress,
            store,
            store,
            store,
            unitOfWork,
            clock,
            ids,
            new DeterministicEntropy(id, 42),
            DatasetCatalog.LoadFromAssembly(typeof(DatasetCatalog).Assembly),
            new SeedLogoImporter(new MediaService(media, media)))
        {
            UseCases = useCases
        };

        await execute(context, CancellationToken.None);
        return (store, useCases);
    }
}
