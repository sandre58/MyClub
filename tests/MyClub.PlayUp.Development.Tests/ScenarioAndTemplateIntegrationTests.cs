// -----------------------------------------------------------------------
// <copyright file="ScenarioAndTemplateIntegrationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

[Collection("DevelopmentPostgres")]
[Trait("Category", "Integration")]
public sealed class ScenarioAndTemplateIntegrationTests(DevelopmentPostgresFixture fixture)
{
    [Fact]
    public void Scenario_catalog_lists_exact_ids_and_progress_flags()
    {
        var catalog = fixture.Services.GetRequiredService<ScenarioCatalog>();
        string[] expectedIds =
        [
            "empty-workspace",
            "draft-empty",
            "registration-open",
            "registration-withdrawn",
            "championship",
            "championship-ready",
            "championship-archived",
            "championship-structure-draft",
            "structure-graph-invalid",
            "ctrl-o3-mat-recette",
            "structure-materialize-recette",
            "invariants-exec-undecidable",
            "groups",
            "groups-suspended",
            "groups-draw-pending",
            "groups-manual-placement",
            "groups-heterogeneous",
            "groups-heterogeneous-draft",
            "groups-heterogeneous-to-ko",
            "groups-to-ko-mid",
            "qual-auto-place-mid",
            "qual-hybrid-auto-draw-mid",
            "prog-auto-place-mid",
            "flux-qualif-draft",
            "flux-qual-form-draft",
            "flux-prog-group-draft",
            "flux-prog-placement-draft",
            "flux-empty-relations-draft",
            "flux-full-graph-draft",
            "qual-form-to-champ-mid",
            "qual-form-champ-ready-partial",
            "qual-form-champ-ready-full",
            "qual-form-champ-running",
            "resolution-freshness-qual-slot",
            "resolution-visual-recette",
            "deferred-participants-recette",
            "cascade-replace-recette",
            "freshness-actions-recette",
            "regulation-demo",
            "regulation-tie-homogeneous",
            "confrontation-multi-round",
            "cup",
            "cup-draw-pending",
            "cup-composition-partial",
            "cup-composition-complete",
            "cup-qf-sf",
            "cup-sf-running",
            "swiss-8x3",
            "swiss-draft-empty",
            "swiss-ready",
            "swiss-ready-cases-full",
            "swiss-ready-manual-partial",
            "swiss-ready-odd-7",
            "swiss-ready-partial-matches",
            "swiss-ready-r1-complete",
            "swiss-running-r1-complete",
            "swiss-running-r1-unplayed",
            "swiss-suspended",
            "random"
        ];
        string[] progressiveIds =
            ["championship", "groups", "cup", "swiss-8x3", "random"];

        catalog.All.Select(s => s.Id).OrderBy(id => id, StringComparer.Ordinal)
            .Should().Equal(expectedIds.OrderBy(id => id, StringComparer.Ordinal));
        catalog.All.Should().HaveCount(59);

        foreach (var id in progressiveIds)
        {
            catalog.Get(id).AcceptsProgress.Should().BeTrue(id);
        }

        foreach (var scenario in catalog.All.Where(s => !progressiveIds.Contains(s.Id, StringComparer.Ordinal)))
        {
            scenario.AcceptsProgress.Should().BeFalse(scenario.Id);
        }

        catalog.Get("random").Category.Should().Be(ScenarioCategory.Random);
        catalog.Get("random").Description.Should().Contain("Meta-picker");
    }

    [Fact]
    public async Task Cup_composition_ladder_stays_draft_with_expected_sizesAsync()
    {
        await fixture.ResetAndRunAsync(
        [
            SeedSpec.Parse("cup-draw-pending"),
            SeedSpec.Parse("cup-composition-partial"),
            SeedSpec.Parse("cup-composition-complete")
        ]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var list = await competitions.ListAsync();
        list.Should().HaveCount(3);
        list.Should().OnlyContain(c => c.Status == CompetitionStatus.Draft);

        await assertCompositionAsync("tirage en attente", 0, true);
        await assertCompositionAsync("composition partielle", 10, false);
        await assertCompositionAsync("composition complète", 16, true);
        return;

        async Task assertCompositionAsync(string nameFragment, int expectedComposition, bool expectDrawRules)
        {
            var summary = list.Single(c => c.Name.Value.Contains(nameFragment, StringComparison.Ordinal));
            var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
            competition.Should().NotBeNull();
            var stage = await stages.GetByIdForUpdateAsync(competition.StageIds[0]);
            stage.Should().NotBeNull();
            stage.CompositionEntries.Should().HaveCount(expectedComposition);
            if (expectDrawRules)
            {
                stage.Regulation.DrawRules.Should().NotBeNull();
            }
        }
    }

    [Fact]
    public async Task Flux_remainder_and_structure_graph_invalid_seed_draft_graphsAsync()
    {
        await fixture.ResetAndRunAsync(
        [
            SeedSpec.Parse("flux-prog-placement-draft"),
            SeedSpec.Parse("flux-empty-relations-draft"),
            SeedSpec.Parse("flux-full-graph-draft"),
            SeedSpec.Parse("structure-graph-invalid")
        ]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var list = await competitions.ListAsync();
        list.Should().HaveCount(4);
        list.Should().OnlyContain(c => c.Status == CompetitionStatus.Draft);

        foreach (var summary in list)
        {
            var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
            competition.Should().NotBeNull();
            competition.StageIds.Should().HaveCountGreaterThanOrEqualTo(2, competition.Name.Value);
        }
    }

    [Fact]
    public async Task Empty_workspace_has_no_competitionsAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("empty-workspace")]);

        using var scope = fixture.Services.CreateScope();
        var list = await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().ListAsync();
        list.Should().BeEmpty();
    }

    [Fact]
    public async Task Draft_and_registration_fixed_scenariosAsync()
    {
        await fixture.ResetAndRunAsync(
        [
            SeedSpec.Parse("draft-empty"),
            SeedSpec.Parse("registration-open")
        ]);

        using var scope = fixture.Services.CreateScope();
        var list = await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().ListAsync();
        list.Should().HaveCount(2);
        list.Should().Contain(c => c.Entries.Count == 0 && c.Status == CompetitionStatus.Draft);
        list.Should().Contain(c => c.Entries.Count == 3 && c.Status == CompetitionStatus.Draft);
    }

    [Fact]
    public async Task Groups_prepared_running_finished_progressAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("groups:prepared")]);
        await AssertMatchSplitAsync(0, true);

        await fixture.ResetAndRunAsync([SeedSpec.Parse("groups:running")]);
        await AssertPartialAsync();

        await fixture.ResetAndRunAsync([SeedSpec.Parse("groups:finished")]);
        await AssertAllFinishedAsync();
    }

    [Fact]
    public async Task Cup_and_championship_accept_progressAsync()
    {
        await fixture.ResetAndRunAsync(
        [
            SeedSpec.Parse("cup:prepared"),
            SeedSpec.Parse("championship:running")
        ]);

        using var scope = fixture.Services.CreateScope();
        var list = await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().ListAsync();
        list.Should().HaveCount(2);
    }

    [Fact]
    public async Task Alias_group_stage_mid_maps_to_groups_runningAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("group-stage-mid")]);
        await AssertPartialAsync();
    }

    [Fact]
    public async Task Ligue1_prepared_template_and_use_case_readAsync()
    {
        await fixture.ResetAndRunTemplatesAsync([SeedSpec.Parse("ligue-1:prepared")]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        competition.Entries.Should().HaveCount(18);
        competition.Status.Should().Be(CompetitionStatus.Running);
        competition.LogoMediaId.Should().NotBeNull();
        competition.Entries.Select(e => e.LogoMediaId).Should().OnlyContain(id => id.HasValue);

        var executor = scope.ServiceProvider.GetRequiredService<UseCaseExecutor>();
        var overview = await executor.GetCompetitionDetailAsync(competition.Id);
        overview.Id.Should().Be(competition.Id.Value);

        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(competition.StageIds[0]);
        var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
            .ListByStageForUpdateAsync(stage!.Id);
        matches.Should().OnlyContain(m => m.Status == MatchStatus.Scheduled);
        stage.MatchGenerationFormat.Should().Be(MatchGenerationFormat.DoubleRoundRobin);
        stage.Matchdays.Should().HaveCount(34);
        matches.Should().HaveCount(18 * 17); // N×(N−1) directed fixtures for Double RR
        competition.Entries.Should().OnlyContain(entry =>
            entry.DeclaredMembers.Count(member => member.Role == DeclaredMemberRole.Player) >= 11);
        competition.Regulation.DisciplinaryRules.AllowedTypes.Should().Contain(DisciplinaryType.Yellow);
        competition.Regulation.DisciplinaryRules.AllowedTypes.Should().Contain(DisciplinaryType.Red);
    }

    [Fact]
    public async Task ChampionsLeague_running_seeds_match_factsAsync()
    {
        await fixture.ResetAndRunTemplatesAsync([SeedSpec.Parse("champions-league:running")]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(competition.StageIds[0]);
        var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
            .ListByStageForUpdateAsync(stage!.Id);

        var finished = matches.Where(match => match.Status == MatchStatus.Finished).ToList();
        finished.Should().NotBeEmpty();
        finished.Should().OnlyContain(match => match.Result != null);

        // A few matches of the last matchday the seed plays get match sheets; the others keep a bare result.
        var sheeted = finished.Where(match => match.DeclaredParticipations.Count > 0).ToList();
        sheeted.Should().NotBeEmpty().And.HaveCountLessThan(finished.Count);
        sheeted.Should().OnlyContain(match => match.DeclaredParticipations.Count >= 22);
        foreach (var match in sheeted)
        {
            match.RecordedGoals.Should().HaveCount(
                match.Result!.Score.HomeGoals + match.Result.Score.AwayGoals);
        }

        sheeted.SelectMany(match => match.RecordedDisciplinaryEvents).Should().NotBeEmpty();
        var schedule = await scope.ServiceProvider.GetRequiredService<IStageRepository>().FindScheduleForUpdateAsync(stage.Id);
        schedule.Should().NotBeNull();
        schedule!.Placements.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Structure_lifecycle_and_draw_pending_scenariosAsync()
    {
        await fixture.ResetAndRunAsync(
        [
            SeedSpec.Parse("championship-ready"),
            SeedSpec.Parse("groups-suspended"),
            SeedSpec.Parse("championship-archived"),
            SeedSpec.Parse("cup-draw-pending"),
            SeedSpec.Parse("groups-draw-pending"),
            SeedSpec.Parse("registration-withdrawn")
        ]);

        using var scope = fixture.Services.CreateScope();
        var list = await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().ListAsync();
        list.Should().HaveCount(6);
        list.Should().Contain(c => c.Status == CompetitionStatus.Ready);
        list.Should().Contain(c => c.Status == CompetitionStatus.Suspended);
        list.Should().Contain(c => c.Status == CompetitionStatus.Archived);
        list.Should().Contain(c =>
            c.Status == CompetitionStatus.Running
            && c.Entries.Count(e => e.Status == EntryStatus.Withdrawn) == 1);
    }

    [Fact]
    public async Task Registration_withdrawn_seed_matches_population_witness_on_structure_and_attentionAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("registration-withdrawn")]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        summary.Status.Should().Be(CompetitionStatus.Running);

        var executor = scope.ServiceProvider.GetRequiredService<UseCaseExecutor>();
        var structure = await executor.GetStructureViewAsync(summary.Id);
        var hub = structure.Stages.Should().ContainSingle().Subject;

        hub.Status.Should().Be(StageStatus.Running);
        hub.AffectationEntryCount.Should().Be(8);
        hub.CompositionEntryCount.Should().Be(8);
        hub.CompositionCapacity.Should().Be(8);
        hub.CompositionIneligibleCount.Should().Be(1);
        structure.Participants.ActiveCount.Should().Be(7);
        structure.Participants.OccupyingCount.Should().Be(8);
        hub.PresentedIssueCodes.Should().NotContain(CompetitionFlowAnalyzer.PopulationShortfall);

        var attention = await executor.GetNeedsAttentionAsync(summary.Id);
        attention.Items.Should().NotContain(item =>
            item.Source == CompetitionFlowAnalyzer.PopulationShortfall);
    }

    [Fact]
    public async Task Groups_heterogeneous_draft_group_draw_generates_end_to_endAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("groups-heterogeneous-draft")]);

        StageId stageId;
        using (var readScope = fixture.Services.CreateScope())
        {
            var readExecutor = readScope.ServiceProvider.GetRequiredService<UseCaseExecutor>();
            var competitions = readScope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
            var structure = await readExecutor.GetStructureViewAsync(summary.Id);
            stageId = new StageId(structure.Stages.Should().ContainSingle().Subject.StageId);
        }

        DrawSummaryDto created;
        using (var createScope = fixture.Services.CreateScope())
        {
            var executor = createScope.ServiceProvider.GetRequiredService<UseCaseExecutor>();
            created = await executor.CreateDrawAsync(stageId, DrawResolutionKind.Group);
        }

        var drawId = new DrawId(created.DrawId);
        using (var configureScope = fixture.Services.CreateScope())
        {
            var executor = configureScope.ServiceProvider.GetRequiredService<UseCaseExecutor>();
            await executor.ConfigureDrawInputsAsync(stageId, drawId);
        }

        DrawGenerationDto generated;
        using (var generateScope = fixture.Services.CreateScope())
        {
            var executor = generateScope.ServiceProvider.GetRequiredService<UseCaseExecutor>();
            generated = await executor.GenerateDrawAsync(stageId, drawId);
        }

        generated.IsResolved.Should().BeTrue();
        generated.IsNoSolution.Should().BeFalse();
        generated.ResolutionState.Should().Be(DrawResolutionState.Resolved);
    }

    [Fact]
    public async Task Groups_heterogeneous_draft_and_to_ko_scenariosAsync()
    {
        await fixture.ResetAndRunAsync(
        [
            SeedSpec.Parse("groups-heterogeneous-draft"),
            SeedSpec.Parse("groups-heterogeneous-to-ko")
        ]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var executor = scope.ServiceProvider.GetRequiredService<UseCaseExecutor>();
        var list = await competitions.ListAsync();
        list.Should().HaveCount(2);

        var draftSummary = list.Single(c => c.Name.Value.Contains("pré-tirage", StringComparison.Ordinal));
        draftSummary.Status.Should().Be(CompetitionStatus.Draft);
        var draftStructure = await executor.GetStructureViewAsync(draftSummary.Id);
        var draftHub = draftStructure.Stages.Should().ContainSingle().Subject;
        draftHub.Status.Should().Be(StageStatus.Draft);
        draftHub.CompositionEntryCount.Should().Be(13);
        draftHub.GroupCapacities.Should().Equal(6, 4, 3);
        draftHub.HasHeterogeneousGroupCapacities.Should().BeTrue();
        draftHub.NumberOfPots.Should().Be(6);
        draftStructure.Participants.ActiveCount.Should().Be(13);

        var draftStage = await stages.GetByIdForUpdateAsync(new StageId(draftHub.StageId));
        draftStage.Should().NotBeNull();
        draftStage.Groups.Should().OnlyContain(group => group.EntryIds.Count == 0);
        draftStage.Regulation.DrawRules!.PotRules!.NumberOfPots.Should().Be(6);
        draftStage.Regulation.DrawRules.Constraints.Should().BeEmpty();

        var koSummary = list.Single(c => c.Name.Value.Contains("KO 8", StringComparison.Ordinal));
        koSummary.Status.Should().Be(CompetitionStatus.Running);
        var koStructure = await executor.GetStructureViewAsync(koSummary.Id);
        var groupsHub =
            koStructure.Stages.Single(stage => stage.Name.Contains("groupes", StringComparison.OrdinalIgnoreCase));
        var knockoutHub = koStructure.Stages.Single(stage =>
            stage.Name.Contains("élimination", StringComparison.OrdinalIgnoreCase));
        groupsHub.GroupCapacities.Should().Equal(4, 4, 5);
        groupsHub.HasHeterogeneousGroupCapacities.Should().BeTrue();
        groupsHub.Status.Should().Be(StageStatus.Running);
        groupsHub.MatchdayCount.Should().Be(5);
        knockoutHub.Status.Should().Be(StageStatus.Draft);
        knockoutHub.CompositionEntryCount.Should().Be(0);

        var groupsStage = await stages.GetByIdForUpdateAsync(new StageId(groupsHub.StageId));
        groupsStage!.Matchdays.Should().HaveCount(5);
        var groupMatches = await matches.ListByStageForUpdateAsync(groupsStage.Id);
        groupMatches.Should().OnlyContain(match => match.Status == MatchStatus.Finished);
        groupsStage.Regulation.QualificationRules.Should().NotBeNull();
        groupsStage.Regulation.QualificationRules!.Paths.Should().HaveCount(8);
        groupsStage.Regulation.QualificationRules.Paths.Should().Contain(path =>
            path.Source.Scope == RankingScope.AcrossGroups && path.Source.AcrossGroupsPosition == 3);
        groupsHub.HasQualificationRules.Should().BeTrue();
    }

    [Fact]
    public async Task Groups_to_ko_mid_and_cup_sf_running_multi_phaseAsync()
    {
        await fixture.ResetAndRunAsync(
        [
            SeedSpec.Parse("groups-to-ko-mid"),
            SeedSpec.Parse("cup-sf-running")
        ]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var list = await competitions.ListAsync();
        list.Should().HaveCount(2);

        var groupsToKoSummary = list.Single(c => c.Name.Value.Contains("Groupes → QF", StringComparison.Ordinal));
        var groupsToKo = await competitions.GetByIdForUpdateAsync(groupsToKoSummary.Id);
        groupsToKo.Should().NotBeNull();
        groupsToKo.Status.Should().Be(CompetitionStatus.Running);
        groupsToKo.StageIds.Should().HaveCount(2);
        var ko = await stages.GetByIdForUpdateAsync(groupsToKo.StageIds[1]);
        ko.Should().NotBeNull();
        ko.Status.Should().Be(StageStatus.Draft);
        ko.CompositionEntries.Should().HaveCount(4);
        ko.Slots.Count(slot => slot.EntryId is not null).Should().Be(4);
        var drawsByStage = await scope.LoadDrawsAsync([ko]);
        drawsByStage.For(ko.Id).Draws.Should().Contain(draw =>
            draw.Kind == DrawResolutionKind.Slot && draw.Status == DrawStatus.Published);

        var cupSfSummary = list.Single(c => c.Name.Value.Contains("SF (running)", StringComparison.Ordinal));
        var cupSf = await competitions.GetByIdForUpdateAsync(cupSfSummary.Id);
        cupSf.Should().NotBeNull();
        cupSf.Status.Should().Be(CompetitionStatus.Running);
        var semi = await stages.GetByIdForUpdateAsync(cupSf.StageIds[1]);
        semi.Should().NotBeNull();
        semi.Status.Should().Be(StageStatus.Running);
        var sfMatches = await matches.ListByStageForUpdateAsync(semi.Id);
        sfMatches.Should().NotBeEmpty();
        sfMatches.Should().Contain(m => m.Status == MatchStatus.Finished);
        sfMatches.Should().Contain(m => m.Status == MatchStatus.Scheduled);
    }

    [Fact]
    public async Task Qual_auto_place_and_hybrid_draw_mid_scenariosAsync()
    {
        await fixture.ResetAndRunAsync(
        [
            SeedSpec.Parse("qual-auto-place-mid"),
            SeedSpec.Parse("qual-hybrid-auto-draw-mid"),
            SeedSpec.Parse("prog-auto-place-mid")
        ]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var list = await competitions.ListAsync();
        list.Should().HaveCount(3);

        var autoSummary = list.Single(c => c.Name.Value.Contains("Qual Auto Place", StringComparison.Ordinal));
        var autoComp = await competitions.GetByIdForUpdateAsync(autoSummary.Id);
        autoComp.Should().NotBeNull();
        var autoQf = await stages.GetByIdForUpdateAsync(autoComp.StageIds[1]);
        autoQf.Should().NotBeNull();
        autoQf.Status.Should().Be(StageStatus.Draft);
        autoQf.CompositionEntries.Should().HaveCount(4);
        autoQf.Slots.Count(slot => slot.EntryId is not null).Should().Be(4);
        var autoDraws = await scope.LoadDrawsAsync([autoQf]);
        autoDraws.For(autoQf.Id).Draws.Should().BeEmpty();
        var autoOccupants = autoQf.Slots
            .SelectMany(slot => slot.EntryId is { } entryId ? new[] { entryId } : [])
            .ToArray();
        autoOccupants.Should().OnlyHaveUniqueItems();
        autoOccupants.Should().BeSubsetOf(autoQf.CompositionEntries.Select(entry => entry.EntryId));

        var hybridSummary = list.Single(c => c.Name.Value.Contains("hybride", StringComparison.Ordinal));
        var hybridComp = await competitions.GetByIdForUpdateAsync(hybridSummary.Id);
        hybridComp.Should().NotBeNull();
        var hybridQf = await stages.GetByIdForUpdateAsync(hybridComp.StageIds[1]);
        hybridQf.Should().NotBeNull();
        hybridQf.CompositionEntries.Should().HaveCount(4);
        hybridQf.Slots.Count(slot => slot.EntryId is not null).Should().Be(4);
        var hybridDraws = await scope.LoadDrawsAsync([hybridQf]);
        hybridDraws.For(hybridQf.Id).Draws.Should().ContainSingle(draw =>
            draw.Kind == DrawResolutionKind.Slot && draw.Status == DrawStatus.Published);
        hybridDraws.For(hybridQf.Id).Draws.Single().Inputs!.Entries.Should().HaveCount(2);
        hybridQf.Slots
            .SelectMany(slot => slot.EntryId is { } entryId ? new[] { entryId } : [])
            .Should().BeSubsetOf(hybridQf.CompositionEntries.Select(entry => entry.EntryId));

        var progSummary = list.Single(c => c.Name.Value.Contains("Prog Auto Place", StringComparison.Ordinal));
        var progComp = await competitions.GetByIdForUpdateAsync(progSummary.Id);
        progComp.Should().NotBeNull();
        var progSf = await stages.GetByIdForUpdateAsync(progComp.StageIds[1]);
        progSf.Should().NotBeNull();
        progSf.Status.Should().Be(StageStatus.Draft);
        progSf.CompositionEntries.Should().HaveCount(4);
        progSf.Slots.Count(slot => slot.EntryId is not null).Should().Be(4);
        var progDraws = await scope.LoadDrawsAsync([progSf]);
        progDraws.For(progSf.Id).Draws.Should().BeEmpty();
        progSf.Slots
            .SelectMany(slot => slot.EntryId is { } entryId ? new[] { entryId } : [])
            .Should().BeSubsetOf(progSf.CompositionEntries.Select(entry => entry.EntryId));
    }

    [Fact]
    public async Task Flux_qualif_draft_wires_auto_place_intentsAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("flux-qualif-draft")]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        var groups = await stages.GetByIdForUpdateAsync(competition.StageIds[0]);
        var quarter = await stages.GetByIdForUpdateAsync(competition.StageIds[1]);
        groups.Should().NotBeNull();
        quarter.Should().NotBeNull();
        groups.Regulation.QualificationRules.Should().NotBeNull();
        groups.Regulation.QualificationRules.Intents.Should().ContainSingle();
        groups.Regulation.QualificationRules.Intents.Should().OnlyContain(intent => !intent.TargetsPopulation);
        groups.Regulation.QualificationRules.Intents[0].DestinationSlotKeys.Should().HaveCount(4);
        groups.Regulation.QualificationRules.Paths.Should().OnlyContain(path => !path.Destination.TargetsPopulation);
        quarter.Slots.Should().HaveCount(4);
    }

    [Fact]
    public async Task Flux_qual_form_draft_wires_for_form_intentsAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("flux-qual-form-draft")]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        competition.Entries.Should().HaveCount(6);
        competition.StageIds.Should().HaveCount(2);

        var groups = await stages.GetByIdForUpdateAsync(competition.StageIds[0]);
        var champ = await stages.GetByIdForUpdateAsync(competition.StageIds[1]);
        groups.Should().NotBeNull();
        champ.Should().NotBeNull();
        groups.Groups.Should().HaveCount(2);
        groups.Regulation.QualificationRules.Should().NotBeNull();
        groups.Regulation.QualificationRules.Intents.Should().ContainSingle(intent => intent.TargetsForm);
        groups.Regulation.QualificationRules.Paths.Should().HaveCount(2);
        groups.Regulation.QualificationRules.Paths.Should().OnlyContain(path => path.Destination.TargetsForm);
        champ.CompositionEntries.Should().HaveCount(2);
        champ.FormPathResolutions.Should().BeEmpty();
        champ.Slots.Should().BeEmpty();
        champ.Groups.Should().BeEmpty();
    }

    [Fact]
    public async Task Flux_prog_group_draft_wires_for_group_progressionAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("flux-prog-group-draft")]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        competition.StageIds.Should().HaveCount(2);

        var semi = await stages.GetByIdForUpdateAsync(competition.StageIds[0]);
        var groups = await stages.GetByIdForUpdateAsync(competition.StageIds[1]);
        semi.Should().NotBeNull();
        groups.Should().NotBeNull();
        groups.Groups.Should().HaveCount(2);
        semi.Regulation.ProgressionRules.Should().NotBeNull();
        semi.Regulation.ProgressionRules.Paths.Should().HaveCount(2);
        semi.Regulation.ProgressionRules.Paths.Should().OnlyContain(path =>
            path.Destination.TargetsGroup && path.Outcome == ProgressionOutcome.Winner);
        groups.CompositionEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task Qual_form_champ_ready_partial_projects_lifecycle_and_materialize_gatesAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("qual-form-champ-ready-partial")]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        var allStages = await stages.GetByIdsForUpdateAsync(competition.StageIds);
        var champ = allStages.Single(s => s.Name.Value == "Championnat");

        champ.Status.Should().Be(StageStatus.Ready);
        champ.CompositionEntries.Should().HaveCount(2);

        var drawsByStage = await scope.LoadDrawsAsync(allStages);
        var view = StructureViewAssembler.Assemble(competition, allStages, drawsByStage, new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Single(s => s.StageId == champ.Id.Value);
        hub.MatchdayCount.Should().Be(0);
        hub.MatchCount.Should().Be(0);
        hub.Materialize.Should().NotBeNull();
        hub.Materialize!.CommandEnabled.Should().BeFalse();
        hub.Materialize.DisabledReason.Should().Be(StructureMaterializeDisabledReasons.PhaseRosterIncomplete);
        hub.Lifecycle!.Transition.Code.Should().Be(OverviewAssembler.ActionStartStage);
        hub.Lifecycle.Transition.Enabled.Should().BeFalse();
        hub.Lifecycle.Transition.DisabledReasonCode.Should()
            .Be(StructureStageLifecycleAssembler.DisabledPhaseRosterIncomplete);
    }

    [Fact]
    public async Task Qual_form_champ_ready_full_allows_materialize_blocks_startAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("qual-form-champ-ready-full")]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        competition.Status.Should().Be(CompetitionStatus.Ready);
        var allStages = await stages.GetByIdsForUpdateAsync(competition.StageIds);
        var champ = allStages.Single(s => s.Name.Value == "Championnat");

        champ.CompositionEntries.Should().HaveCount(4);

        var drawsByStage = await scope.LoadDrawsAsync(allStages);
        var view = StructureViewAssembler.Assemble(competition, allStages, drawsByStage, new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Single(s => s.StageId == champ.Id.Value);
        hub.Materialize!.CommandEnabled.Should().BeTrue();
        hub.Materialize.DeterminedCount.Should().Be(6);
        hub.Lifecycle!.Transition.Enabled.Should().BeFalse();
    }

    [Fact]
    public async Task Qual_form_champ_running_has_materialized_matchesAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("qual-form-champ-running")]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        var allStages = await stages.GetByIdsForUpdateAsync(competition!.StageIds);
        var champ = allStages.Single(s => s.Name.Value == "Championnat");

        champ.Status.Should().Be(StageStatus.Running);
        competition.Status.Should().Be(CompetitionStatus.Running);

        var stageMatches = await matches.ListByStageForUpdateAsync(champ.Id);
        stageMatches.Should().HaveCount(6);

        var matchRows = stageMatches
            .Select(match => new MatchSummaryRow(
                match.Id,
                match.StageId,
                match.Status,
                match.HomeEntryId,
                match.AwayEntryId,
                match.Result,
                match.HasObservedLive))
            .ToList();
        var drawsByStage = await scope.LoadDrawsAsync(allStages);
        var view = StructureViewAssembler.Assemble(
            competition,
            allStages,
            drawsByStage,
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> { [champ.Id] = matchRows });
        var hub = view.Stages.Single(s => s.StageId == champ.Id.Value);
        hub.MatchCount.Should().Be(6);
        hub.MatchdayCount.Should().BeGreaterThan(0);
        hub.Materialize!.CommandEnabled.Should().BeFalse();
        hub.Lifecycle!.Transition.Code.Should().Be(OverviewAssembler.ActionCompleteStage);
    }

    [Fact]
    public async Task Qual_form_to_champ_mid_records_form_path_resolutionsAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("qual-form-to-champ-mid")]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();

        var groups = await stages.GetByIdForUpdateAsync(competition.StageIds[0]);
        var champ = await stages.GetByIdForUpdateAsync(competition.StageIds[1]);
        groups.Should().NotBeNull();
        champ.Should().NotBeNull();
        groups.Status.Should().Be(StageStatus.Completed);
        champ.Status.Should().Be(StageStatus.Draft);
        champ.CompositionEntries.Should().HaveCount(4);
        champ.FormPathResolutions.Should().HaveCount(2);
        groups.Regulation.QualificationRules!.Paths.Should().OnlyContain(path => path.Destination.TargetsForm);
    }

    [Fact]
    public async Task Flux_form_and_group_draft_scenarios_seed_draftAsync()
    {
        await fixture.ResetAndRunAsync(
        [
            SeedSpec.Parse("flux-qual-form-draft"),
            SeedSpec.Parse("flux-prog-group-draft")
        ]);

        using var scope = fixture.Services.CreateScope();
        var list = await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().ListAsync();
        list.Should().HaveCount(2);
        list.Should().OnlyContain(c => c.Status == CompetitionStatus.Draft);
    }

    [Fact]
    public async Task Structure_qa_scenario_matrix_seeds_statusesAsync()
    {
        await fixture.ResetAndRunAsync(
        [
            SeedSpec.Parse("championship-ready"),
            SeedSpec.Parse("groups-suspended"),
            SeedSpec.Parse("championship-archived"),
            SeedSpec.Parse("swiss-ready"),
            SeedSpec.Parse("championship-structure-draft"),
            SeedSpec.Parse("groups-draw-pending"),
            SeedSpec.Parse("cup-draw-pending"),
            SeedSpec.Parse("registration-withdrawn"),
            SeedSpec.Parse("groups-to-ko-mid"),
            SeedSpec.Parse("cup-sf-running")
        ]);

        using var scope = fixture.Services.CreateScope();
        var list = await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().ListAsync();
        list.Should().HaveCount(10);
        list.Should().Contain(c => c.Status == CompetitionStatus.Ready);
        list.Should().Contain(c => c.Status == CompetitionStatus.Suspended);
        list.Should().Contain(c => c.Status == CompetitionStatus.Archived);
        list.Should().Contain(c => c.Status == CompetitionStatus.Running);
        list.Should().Contain(c => c.Status == CompetitionStatus.Draft);
    }

    [Fact]
    public async Task Cup_qf_sf_fills_semi_slots_and_projects_from_slots_overview_actionAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("cup-qf-sf")]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        competition.Status.Should().Be(CompetitionStatus.Running);
        competition.StageIds.Should().HaveCount(2);

        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var quarter = await stages.GetByIdForUpdateAsync(competition.StageIds[0]);
        var semi = await stages.GetByIdForUpdateAsync(competition.StageIds[1]);
        quarter.Should().NotBeNull();
        semi.Should().NotBeNull();
        quarter.Regulation.DrawRules.Should().NotBeNull(
            "QF seed must engage DrawRules when a Slot Draw is applied");
        quarter.CompositionEntries.Should().HaveCount(8);
        var drawsByStage = await scope.LoadDrawsAsync([quarter, semi]);
        drawsByStage.For(quarter.Id).Draws.Should().NotBeEmpty();
        drawsByStage.For(quarter.Id).Draws.Should().OnlyContain(draw => draw.Status != DrawStatus.Cancelled);
        semi.Status.Should().Be(StageStatus.Draft);
        semi.Slots.Count(slot => slot.EntryId is not null).Should().Be(4);
        semi.Rounds[0].Fixtures.Should().BeEmpty();
        quarter.Regulation.ProgressionRules!.Paths.Should().OnlyContain(path =>
            path.Destination.TargetsSlot && path.Destination.StageId.Equals(semi.Id));

        var schematic = StageSchematicAssembler.Assemble(semi, drawsByStage.For(semi.Id), competition, [quarter, semi], new Dictionary<StageId, StageStandingPenalties>());
        schematic.Cases.Should().HaveCount(4);
        schematic.Cases.Should().OnlyContain(c =>
            c.FeedOrigin != null
            && c.FeedOrigin.Kind == FeedKind.Progression
            && c.FeedOrigin.SourceStageName == quarter.Name.Value);

        var matchesByStage = new Dictionary<StageId, IReadOnlyList<Match>>();
        foreach (var stageId in competition.StageIds)
        {
            var list = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
                .ListByStageForUpdateAsync(stageId);
            matchesByStage[stageId] = list;
        }

        var overview = OverviewAssembler.Assemble(
            competition,
            [quarter, semi],
            drawsByStage,
            matchesByStage,
            new Dictionary<StageId, StageSchedule>(),
            new Dictionary<StageId, StageStandingPenalties>());
        overview.AvailableActions.Should().Contain(action =>
            action.Code == OverviewAssembler.ActionMaterializeFromOccupiedSlots
            && action.StageId == semi.Id.Value);
    }

    [Fact]
    public async Task Coupe_de_france_completes_with_final_placement_outcomeAsync()
    {
        await fixture.ResetAndRunTemplatesAsync([SeedSpec.Parse("coupe-de-france")]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        competition.Status.Should().Be(CompetitionStatus.Completed);
        competition.StageIds.Should().HaveCount(5);

        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var loaded = new List<Stage>(5);
        foreach (var stageId in competition.StageIds)
        {
            var stage = await stages.GetByIdForUpdateAsync(stageId);
            stage.Should().NotBeNull();
            loaded.Add(stage);
        }

        var roundOf32 = loaded[0];
        roundOf32.Regulation.DrawRules.Should().NotBeNull();
        roundOf32.Regulation.ProgressionRules.Should().NotBeNull();
        roundOf32.Regulation.ProgressionRules.Intents.Should().ContainSingle();
        roundOf32.Regulation.ProgressionRules.Intents[0].TargetsPopulation.Should().BeTrue();
        var drawsByStage = await scope.LoadDrawsAsync(loaded);
        drawsByStage.For(roundOf32.Id).Draws.Should().Contain(draw => draw.Kind == DrawResolutionKind.Slot);

        var roundOf16 = loaded[1];
        roundOf16.Regulation.DrawRules.Should().NotBeNull();
        drawsByStage.For(roundOf16.Id).Draws.Should().Contain(draw => draw.Kind == DrawResolutionKind.Slot);

        var final = loaded[^1];
        final.Status.Should().Be(StageStatus.Completed);
        final.Regulation.PlacementAwardRules.Should().NotBeNull();
        final.Regulation.PlacementAwardRules.Paths.Should().HaveCount(2);

        var matchesByStage = new Dictionary<StageId, IReadOnlyList<Match>>();
        foreach (var stage in loaded)
        {
            matchesByStage[stage.Id] = await scope.ServiceProvider
                .GetRequiredService<IMatchRepository>()
                .ListByStageForUpdateAsync(stage.Id);
        }

        matchesByStage[loaded[0].Id].Should().HaveCount(16);
        matchesByStage[loaded[1].Id].Should().HaveCount(8);
        matchesByStage[loaded[2].Id].Should().HaveCount(4);
        matchesByStage[loaded[3].Id].Should().HaveCount(2);
        matchesByStage[final.Id].Should().HaveCount(1);
        matchesByStage[final.Id].Should().OnlyContain(m => m.Status == MatchStatus.Finished);

        // Downstream Places filled via Slot Draw after Winner→Population (WhoFeeds = Draw).
        foreach (var knockout in loaded.Skip(1))
        {
            StageSchematicAssembler.Assemble(knockout, drawsByStage.For(knockout.Id), competition, loaded, new Dictionary<StageId, StageStandingPenalties>()).Cases
                .Should().OnlyContain(c =>
                    c.FeedOrigin != null && c.FeedOrigin.Kind == FeedKind.Draw);
        }

        var overview = OverviewAssembler.Assemble(competition, loaded, drawsByStage, matchesByStage, new Dictionary<StageId, StageSchedule>(), new Dictionary<StageId, StageStandingPenalties>());
        overview.CompetitionOutcome.Should().NotBeNull();
        overview.CompetitionOutcome.Presentation.Should().Be(OverviewAssembler.OutcomePresentationWinner);
        overview.CompetitionOutcome.Places.Should().HaveCount(2);
        overview.CompetitionOutcome.Places.Select(p => p.Rank).Should().BeEquivalentTo([1, 2]);
    }

    [Fact]
    public async Task Euro_across_groups_completes_with_across_groups_qualification_and_outcomeAsync()
    {
        await fixture.ResetAndRunTemplatesAsync([SeedSpec.Parse("euro-across-groups")]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        competition.Status.Should().Be(CompetitionStatus.Completed);
        competition.Entries.Should().HaveCount(24);
        competition.StageIds.Should().HaveCount(5);

        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var loaded = new List<Stage>(5);
        foreach (var stageId in competition.StageIds)
        {
            var stage = await stages.GetByIdForUpdateAsync(stageId);
            stage.Should().NotBeNull();
            loaded.Add(stage);
        }

        var groups = loaded[0];
        groups.Groups.Should().HaveCount(6);
        groups.Regulation.QualificationRules.Should().NotBeNull();
        groups.Regulation.QualificationRules.Intents.Should().HaveCount(2);
        groups.Regulation.QualificationRules.Intents.Should().Contain(intent =>
            intent.SourceKind == QualificationIntentSourceKind.EachGroup
            && intent.PositionFrom == 1
            && intent.PositionTo == 2);
        groups.Regulation.QualificationRules.Intents.Should().Contain(intent =>
            intent.SourceKind == QualificationIntentSourceKind.AcrossGroups
            && intent.AcrossGroupsPosition == 3
            && intent.PositionFrom == 1
            && intent.PositionTo == 4);
        groups.Regulation.QualificationRules.Paths.Should().HaveCount(16);

        var roundOf16 = loaded[1];
        roundOf16.Regulation.DrawRules.Should().NotBeNull();
        var drawsByStage = await scope.LoadDrawsAsync(loaded);
        drawsByStage.For(roundOf16.Id).Draws.Should().Contain(draw => draw.Kind == DrawResolutionKind.Slot);
        roundOf16.Slots.Should().OnlyContain(slot => slot.EntryId != null);

        var final = loaded[^1];
        final.Status.Should().Be(StageStatus.Completed);
        final.Regulation.PlacementAwardRules.Should().NotBeNull();
        final.Regulation.PlacementAwardRules.Paths.Should().HaveCount(2);

        var matchesByStage = new Dictionary<StageId, IReadOnlyList<Match>>();
        foreach (var stage in loaded)
        {
            matchesByStage[stage.Id] = await scope.ServiceProvider
                .GetRequiredService<IMatchRepository>()
                .ListByStageForUpdateAsync(stage.Id);
        }

        var overview = OverviewAssembler.Assemble(competition, loaded, drawsByStage, matchesByStage, new Dictionary<StageId, StageSchedule>(), new Dictionary<StageId, StageStandingPenalties>());
        overview.CompetitionOutcome.Should().NotBeNull();
        overview.CompetitionOutcome.Presentation.Should().Be(OverviewAssembler.OutcomePresentationWinner);
        overview.CompetitionOutcome.Places.Should().HaveCount(2);

        // R16 = Qual→Population→Draw; QF+ = Prog Auto Place (WhoFeeds = Progression).
        StageSchematicAssembler.Assemble(roundOf16, drawsByStage.For(roundOf16.Id), competition, loaded, new Dictionary<StageId, StageStandingPenalties>()).Cases
            .Should().OnlyContain(c =>
                c.FeedOrigin != null && c.FeedOrigin.Kind == FeedKind.Draw);
        foreach (var knockout in loaded.Skip(2))
        {
            StageSchematicAssembler.Assemble(knockout, drawsByStage.For(knockout.Id), competition, loaded, new Dictionary<StageId, StageStandingPenalties>()).Cases
                .Should().OnlyContain(c =>
                    c.FeedOrigin != null && c.FeedOrigin.Kind == FeedKind.Progression);
        }
    }

    [Fact]
    public async Task World_cup_completes_with_final_and_bronze_placement_outcomeAsync()
    {
        await fixture.ResetAndRunTemplatesAsync([SeedSpec.Parse("world-cup")]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        competition.Status.Should().Be(CompetitionStatus.Completed);
        competition.StageIds.Should().HaveCount(6);

        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var loaded = new List<Stage>(6);
        foreach (var stageId in competition.StageIds)
        {
            var stage = await stages.GetByIdForUpdateAsync(stageId);
            stage.Should().NotBeNull();
            loaded.Add(stage);
        }

        var groups = loaded[0];
        var roundOf16 = loaded[1];
        var quarter = loaded[2];
        var semi = loaded[3];
        var final = loaded[4];
        var bronze = loaded[5];

        groups.Groups.Should().HaveCount(8);
        loaded.Should().OnlyContain(stage => stage.Status == StageStatus.Completed);
        final.Regulation.PlacementAwardRules.Should().NotBeNull();
        bronze.Regulation.PlacementAwardRules.Should().NotBeNull();

        var matchesByStage = new Dictionary<StageId, IReadOnlyList<Match>>();
        foreach (var stage in loaded)
        {
            matchesByStage[stage.Id] = await scope.ServiceProvider
                .GetRequiredService<IMatchRepository>()
                .ListByStageForUpdateAsync(stage.Id);
        }

        matchesByStage[roundOf16.Id].Should().HaveCount(8);
        matchesByStage[quarter.Id].Should().HaveCount(4);
        matchesByStage[semi.Id].Should().HaveCount(2);
        matchesByStage[final.Id].Should().HaveCount(1);
        matchesByStage[bronze.Id].Should().HaveCount(1);
        matchesByStage[final.Id].Should().OnlyContain(m => m.Status == MatchStatus.Finished);
        matchesByStage[bronze.Id].Should().OnlyContain(m => m.Status == MatchStatus.Finished);

        var drawsByStage = await scope.LoadDrawsAsync(loaded);

        // R16 = Qual→Population→Draw; QF+ = Prog Auto Place (WhoFeeds = Progression).
        StageSchematicAssembler.Assemble(roundOf16, drawsByStage.For(roundOf16.Id), competition, loaded, new Dictionary<StageId, StageStandingPenalties>()).Cases
            .Should().OnlyContain(c =>
                c.FeedOrigin != null && c.FeedOrigin.Kind == FeedKind.Draw);
        foreach (var knockout in new[] { quarter, semi, final, bronze })
        {
            StageSchematicAssembler.Assemble(knockout, drawsByStage.For(knockout.Id), competition, loaded, new Dictionary<StageId, StageStandingPenalties>()).Cases
                .Should().OnlyContain(c =>
                    c.FeedOrigin != null && c.FeedOrigin.Kind == FeedKind.Progression);
        }

        var overview = OverviewAssembler.Assemble(competition, loaded, drawsByStage, matchesByStage, new Dictionary<StageId, StageSchedule>(), new Dictionary<StageId, StageStandingPenalties>());
        overview.CompetitionOutcome.Should().NotBeNull();
        overview.CompetitionOutcome.Presentation.Should().Be(OverviewAssembler.OutcomePresentationPodium);
        overview.CompetitionOutcome.Places.Should().HaveCount(4);
        overview.CompetitionOutcome.Places.Select(p => p.Rank).Should().BeEquivalentTo([1, 2, 3, 4]);
        overview.CompetitionOutcome.Places.Select(p => p.EntryId).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task Swiss_8x3_prepared_running_finished_progressAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("swiss-8x3:prepared")]);
        using (var scope = fixture.Services.CreateScope())
        {
            var (competition, stage, matches) = await LoadPrimaryAsync(scope);
            competition.Status.Should().Be(CompetitionStatus.Running);
            stage.IsSwiss.Should().BeTrue();
            stage.Status.Should().Be(StageStatus.Running);
            stage.SwissSettings!.RoundCount.Should().Be(3);
            stage.SwissSettings.TeamCount.Should().Be(8);
            stage.Matchdays.Should().ContainSingle().Which.Number.Should().Be(1);
            stage.Slots.Should().HaveCount(8);
            matches.Should().HaveCount(4);
            matches.Should().OnlyContain(match => match.Status == MatchStatus.Scheduled);

            var drawsByStage = await scope.LoadDrawsAsync([stage]);
            var overview = OverviewAssembler.Assemble(
                competition,
                [stage],
                drawsByStage,
                new Dictionary<StageId, IReadOnlyList<Match>> { [stage.Id] = matches },
                new Dictionary<StageId, StageSchedule>(),
                new Dictionary<StageId, StageStandingPenalties>());
            overview.AvailableActions.Should().NotContain(action =>
                action.Code == OverviewAssembler.ActionGenerateNextRound);
            overview.NaturalProgression.Should().BeNull();
            var generate = overview.ConstructionDimensions.Regulation.TransitionReadiness
                .Should().ContainSingle(item => item.Transition == OverviewAssembler.TransitionGenerateNextRound)
                .Subject;
            generate.Ready.Should().BeFalse();
            generate.BlockerCodes.Should().Contain(OverviewAssembler.BlockerSwissAwaitingRoundResults);
        }

        await fixture.ResetAndRunAsync([SeedSpec.Parse("swiss-8x3:running")]);
        using (var scope = fixture.Services.CreateScope())
        {
            var (competition, stage, matches) = await LoadPrimaryAsync(scope);
            competition.Status.Should().Be(CompetitionStatus.Running);
            stage.Matchdays.Should().HaveCount(2);
            matches.Should().HaveCount(8); // 4+4 for 8 teams
            matches.Count(match => match.Status == MatchStatus.Finished).Should().BeGreaterThan(0);
            matches.Count(match => match.Status == MatchStatus.Scheduled).Should().BeGreaterThan(0);
        }

        await fixture.ResetAndRunAsync([SeedSpec.Parse("swiss-8x3:finished")]);
        using (var scope = fixture.Services.CreateScope())
        {
            var (competition, stage, matches) = await LoadPrimaryAsync(scope);
            competition.Status.Should().Be(CompetitionStatus.Completed);
            stage.Matchdays.Should().HaveCount(3);
            matches.Should().HaveCount(12);
            matches.Should().OnlyContain(match => match.Status == MatchStatus.Finished);
        }
    }

    private static async Task<(Competition Competition, Stage Stage, IReadOnlyList<Match> Matches)>
        LoadPrimaryAsync(IServiceScope scope)
    {
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(competition.StageIds[0]);
        stage.Should().NotBeNull();
        var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
            .ListByStageForUpdateAsync(stage.Id);
        return (competition, stage, matches);
    }

    [Fact]
    public async Task Double_run_groups_running_is_deterministicAsync()
    {
        var runner = fixture.Services.GetRequiredService<ScenarioRunner>();
        await runner.ResetAndRunAsync([SeedSpec.Parse("groups:running")]);
        var first = await CaptureAsync();
        await runner.ResetAndRunAsync([SeedSpec.Parse("groups:running")]);
        var second = await CaptureAsync();
        second.Should().BeEquivalentTo(first);
    }

    private async Task AssertPartialAsync()
    {
        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var summary = (await competitions.ListAsync()).Single();
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(competition.StageIds[0]);
        var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
            .ListByStageForUpdateAsync(stage!.Id);
        matches.Count(m => m.Status == MatchStatus.Finished).Should().Be(matches.Count / 2);
    }

    private async Task AssertAllFinishedAsync()
    {
        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var summary = (await competitions.ListAsync()).Single();
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        competition.Status.Should().Be(CompetitionStatus.Completed);
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(competition.StageIds[0]);
        var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
            .ListByStageForUpdateAsync(stage!.Id);
        matches.Should().OnlyContain(m => m.Status == MatchStatus.Finished);
    }

    private async Task AssertMatchSplitAsync(int finished, bool requireScheduled)
    {
        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var summary = (await competitions.ListAsync()).Single();
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(competition.StageIds[0]);
        var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
            .ListByStageForUpdateAsync(stage!.Id);
        matches.Count(m => m.Status == MatchStatus.Finished).Should().Be(finished);
        if (requireScheduled)
        {
            matches.Should().OnlyContain(m => m.Status == MatchStatus.Scheduled);
        }
    }

    private async Task<object> CaptureAsync()
    {
        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var summary = (await competitions.ListAsync()).Single();
        var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
        competition.Should().NotBeNull();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(competition.StageIds[0]);
        var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
            .ListByStageForUpdateAsync(stage!.Id);

        // The identity port makes competition, team, entry and member ids stable; stage and match ids are
        // created inside aggregates (UUID v7) and vary between runs, so matches are keyed by their teams.
        var names = competition.Entries.ToDictionary(e => e.Id, e => e.DisplayName);
        return new
        {
            CompetitionId = competition.Id.Value,
            EntryIds = competition.Entries.Select(e => e.Id.Value).Order().ToArray(),
            Names = competition.Entries.Select(e => e.DisplayName).Order().ToArray(),
            Matches = matches
                .Select(m =>
                    $"{names[m.HomeEntryId!.Value]}-{names[m.AwayEntryId!.Value]}:{m.Status}:{m.Result?.Score.HomeGoals}-{m.Result?.Score.AwayGoals}")
                .Order(StringComparer.Ordinal)
                .ToArray()
        };
    }
}
