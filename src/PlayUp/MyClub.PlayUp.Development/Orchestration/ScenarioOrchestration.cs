// -----------------------------------------------------------------------
// <copyright file="ScenarioOrchestration.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Development.Generators;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;
using MyClub.PlayUp.TestKit;

namespace MyClub.PlayUp.Development.Orchestration;

/// <summary>
/// Internal helpers that orchestrate Domain / Application operations for scenarios (not a fluent builder).
/// </summary>
internal static partial class ScenarioOrchestration
{
    public static async Task<Competition> CreateCompetitionAsync(
        ScenarioContext context,
        string name,
        Regulation? regulation = null,
        string? shortName = null,
        string? logoAsset = null,
        DateTimeOffset? scheduledStart = null,
        DateTimeOffset? scheduledEnd = null,
        string competitionLocalKey = "competition",
        CancellationToken cancellationToken = default)
    {
        // Birth via TestKit (RegulationPacks + optional deterministic id); DevSeed adds presentation / logos.
        var situation = TestCompetition.Create(
            name,
            context.Clock,
            MatchEnrichment.WithDiscipline(regulation ?? RegulationPacks.Standard()),
            context.Ids.Competition(competitionLocalKey));
        var competition = situation.Competition;
        var logoMediaId = await context.Logos.GetOrImportAsync(logoAsset, cancellationToken).ConfigureAwait(false);
        if (shortName is not null || logoMediaId is not null)
        {
            competition.UpdatePresentation(ShortName.Create(shortName), logoMediaId, context.Clock);
        }

        MatchEnrichment.ApplyRandomCompetitionSchedule(context, competition, scheduledStart, scheduledEnd);

        context.Competitions.Add(competition);
        return competition;
    }

    private static async Task<Competition> CreateCompetitionFromRecipeAsync(
        ScenarioContext context,
        CompetitionRecipe recipe,
        CancellationToken cancellationToken,
        Regulation? regulation = null,
        string competitionLocalKey = "competition")
    {
        if (recipe.TeamNames != TeamNameSource.Dataset
            || string.IsNullOrWhiteSpace(recipe.DatasetCompetitionKey))
        {
            return await CreateCompetitionAsync(
                    context,
                    recipe.DisplayName,
                    regulation: regulation,
                    competitionLocalKey: competitionLocalKey,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        var dataset = context.Datasets.Get(recipe.DatasetCompetitionKey);
        return await CreateCompetitionAsync(
            context,
            recipe.DisplayName,
            regulation: regulation,
            shortName: dataset.ShortName,
            logoAsset: dataset.LogoAsset,
            scheduledStart: dataset.ScheduledStart,
            scheduledEnd: dataset.ScheduledEnd,
            competitionLocalKey: competitionLocalKey,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public static async Task<IReadOnlyList<CompetitionEntry>> RegisterTeamsAsync(
        ScenarioContext context,
        Competition competition,
        CompetitionRecipe recipe,
        int? countOverride = null,
        string? identityScope = null,
        CancellationToken cancellationToken = default)
    {
        var count = countOverride ?? recipe.TeamCount;
        var situation = TestCompetition.For(competition, context.Clock);
        var entries = new List<CompetitionEntry>(count);
        var scopePrefix = string.IsNullOrEmpty(identityScope) ? string.Empty : $"{identityScope}-";
        for (var i = 0; i < count; i++)
        {
            context.Clock.Advance(TimeSpan.FromHours(2) + TimeSpan.FromMinutes(i));
            var logoAsset = TeamNameGenerator.ResolveLogoAsset(
                recipe.TeamNames,
                recipe.DatasetCompetitionKey,
                context.Datasets,
                i);
            var logoMediaId = await context.Logos.GetOrImportAsync(logoAsset, cancellationToken).ConfigureAwait(false);
            var (displayName, presentation) = TeamNameGenerator.CreatePresentation(i,
                recipe.TeamNames,
                recipe.DatasetCompetitionKey,
                context.Datasets,
                logoMediaId);
            situation.WithTeam(
                displayName,
                context.Ids.Team($"{scopePrefix}team-{i}"),
                context.Ids.Entry($"{scopePrefix}entry-{i}"),
                presentation);
            entries.Add(competition.Entries[^1]);
        }

        MatchEnrichment.SeedRosters(context, competition);
        return entries;
    }

    /// <summary>
    /// Seeds Affectation authoring on a root (or B2) stage from registered teams.
    /// Syncs runtime <see cref="Stage.CompositionEntries"/> by diff — never seeds mid-round Apply membership as Affectation.
    /// </summary>
    /// <param name="stage">Stage receiving Affectation authoring.</param>
    /// <param name="entries">Competition entries (Active preferred).</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="take">Optional partial take (first N Active) for incomplete Affectation QA.</param>
    public static void AssignRootComposition(
        Stage stage,
        IReadOnlyList<CompetitionEntry> entries,
        IClock clock,
        int? take = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(clock);

        var active = entries.Where(entry => entry.Status == EntryStatus.Active);
        var selected = take is { } limit ? active.Take(limit) : active;
        stage.ReplaceAffectationAuthoring([.. selected.Select(entry => entry.Id)], clock);
    }

    public static Stage ConfigurePrimaryStage(
        ScenarioContext context,
        Competition competition,
        CompetitionRecipe recipe,
        string stageLocalKey = "stage")
    {
        var intent = CompetitionRecipeValidator.ToStructureIntent(recipe);
        var situation = TestCompetition.For(competition, context.Clock)
            .WithStructure(intent, context.Ids.Stage(stageLocalKey));
        var stage = situation.RequirePrimaryStage();
        context.Stages.Add(stage);
        return stage;
    }

    public static void PlayMatches(
        ScenarioContext context,
        Competition competition,
        IReadOnlyList<Match> matches,
        int count) =>
        MatchEnrichment.PlayMatches(context, competition, matches, count, decisive: false);

    /// <summary>
    /// Plays all matches with a decisive (non-draw) score — required for single-leg KO progression.
    /// </summary>
    public static void PlayDecisiveMatches(
        ScenarioContext context,
        Competition competition,
        IReadOnlyList<Match> matches) =>
        MatchEnrichment.PlayMatches(context, competition, matches, matches.Count, decisive: true);

    /// <summary>
    /// Builds a structured competition (register → configure → materialize → lifecycle).
    /// </summary>
    /// <remarks>
    /// Swiss skips upfront materialize: Ready/Progressive Prepare(/Start) first, then progressive
    /// <see cref="GenerateNextRound"/> according to <see cref="SeedProgress"/> when lifecycle is Progressive.
    /// </remarks>
    public static async Task BuildStructuredAsync(
        ScenarioContext context,
        CompetitionRecipe recipe,
        StructuredSeedLifecycle lifecycle = StructuredSeedLifecycle.Progressive,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(recipe);
        cancellationToken.ThrowIfCancellationRequested();

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var stage = ConfigurePrimaryStage(context, competition, recipe);
        AssignRootComposition(stage, entries, context.Clock);

        if (recipe.Format == RecipeFormat.Swiss)
        {
            SeedLifecycle.ApplyStructuredLifecycleSwiss(context, competition, stage, lifecycle);
        }
        else
        {
            if (recipe.Format == RecipeFormat.Cup)
            {
                SeedSlotDraw.EngageRandomDrawRules(stage, context.Clock);
            }

            var matches = SeedMaterialization.MaterializeForFormat(context, competition, stage, recipe, entries);
            SeedLifecycle.ApplyStructuredLifecycle(context, competition, stage, matches, lifecycle);
        }

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Groups stage with pot DrawRules and empty groups — Structure “draw pending”, stays Draft.
    /// </summary>
    public static async Task BuildGroupsDrawPendingAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Groupes — tirage en attente",
            Format = RecipeFormat.Groups,
            TeamCount = 16,
            GroupCount = 4,
            PlacesPerGroup = 4,
            StageName = "Phase de groupes",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var stage = ConfigurePrimaryStage(context, competition, recipe);
        AssignRootComposition(stage, entries, context.Clock);
        stage.ReplaceDrawRules(
            new DrawRules(DrawMode.Random, potRules: new PotRules(4)),
            context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Cup bracket structured, entries registered, composition <strong>empty</strong>, draw not created —
    /// Draft E0 (build entries) + draw pending.
    /// </summary>
    public static async Task BuildCupDrawPendingAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Coupe — tirage en attente",
            Format = RecipeFormat.Cup,
            TeamCount = 16,
            BracketSize = 16,
            StageName = "Tour à élimination",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var stage = ConfigurePrimaryStage(context, competition, recipe);

        // DrawRules are not seeded by ConfigureStructure — engage draw for this scenario.
        stage.ReplaceDrawRules(new DrawRules(DrawMode.Random), context.Clock);

        // Intentionally no AssignRootComposition — Structure Entries E0 (0 / 16).
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Cup 16 with partial composition (10 / 16) — Draft E1 complete entries.
    /// </summary>
    public static Task BuildCupCompositionPartialAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default) =>
        BuildCupCompositionAsync(
            context,
            displayName: "Coupe — composition partielle",
            compositionTake: 10,
            engageDrawRules: false,
            cancellationToken);

    /// <summary>
    /// Cup 16 with full composition (16 / 16) — Draft E2 edit entries + draw pending.
    /// </summary>
    public static Task BuildCupCompositionCompleteAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default) =>
        BuildCupCompositionAsync(
            context,
            displayName: "Coupe — composition complète",
            compositionTake: null,
            engageDrawRules: true,
            cancellationToken);

    private static async Task BuildCupCompositionAsync(
        ScenarioContext context,
        string displayName,
        int? compositionTake,
        bool engageDrawRules,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = displayName,
            Format = RecipeFormat.Cup,
            TeamCount = 16,
            BracketSize = 16,
            StageName = "Tour à élimination",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var stage = ConfigurePrimaryStage(context, competition, recipe);
        AssignRootComposition(stage, entries, context.Clock, take: compositionTake);
        if (engageDrawRules)
        {
            stage.ReplaceDrawRules(new DrawRules(DrawMode.Random), context.Clock);
        }

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Championship Running mid-state then one withdrawal (forfait) — Domain allows Withdraw only when Running/Suspended.
    /// </summary>
    public static async Task BuildRegistrationWithdrawnAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Championnat — forfait",
            Format = RecipeFormat.Championship,
            TeamCount = 8,
            StageName = "Championnat",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var stage = ConfigurePrimaryStage(context, competition, recipe);
        AssignRootComposition(stage, entries, context.Clock);
        var matches = SeedMaterialization.MaterializeForFormat(context, competition, stage, recipe, entries);
        SeedLifecycle.PrepareAndStart(context, competition, stage, [stage], []);
        SeedLifecycle.ApplyProgress(context, competition, stage, matches, SeedProgress.Running);

        var withdrawn = entries.OrderBy(entry => entry.Id.Value).First();
        competition.WithdrawEntry(withdrawn.Id, context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Case 1 mid-state: Groups 2×4 finished → Top2 → QF population → Slot Draw; KO stays Draft.
    /// Structure UX — root Affectation + inbound Qualif (population) then Draw placement.
    /// WhoFeeds on QF Places = Draw (not Qual). Auto Place / hybrid = dedicated scenarios.
    /// </summary>
    public static async Task BuildGroupsToKoMidAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Groupes → QF (mi-parcours)",
            Format = RecipeFormat.Groups,
            TeamCount = 8,
            GroupCount = 2,
            PlacesPerGroup = 4,
            StageName = "Phase de groupes",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);

        var qfSlotKeys = PairSlotKeys("QF", pairCount: 2);
        var quarter = CreateKnockoutStage(
            context, competition, "qf", "Quarts de finale", "Quarts de finale", qfSlotKeys);
        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(quarter, context.Clock);

        WireEachGroupQualificationToPopulation(
            context.Ids, groups, quarter, positionFrom: 1, positionTo: 2, context.Clock);

        var groupMatches = SeedMaterialization.AssignThenMaterializeGroups(context, competition, groups, entries);
        SeedLifecycle.PrepareAndStart(context, competition, groups, [groups, quarter], []);
        PlayMatches(context, competition, groupMatches, count: groupMatches.Count);

        var groupStandings = new Dictionary<GroupId, Standing>();
        foreach (var group in groups.Groups)
        {
            groupStandings[group.Id] = CalculateStanding.Execute(
                group.EntryIds,
                groupMatches,
                groups.Regulation.StandingRules ?? BootstrapRegulation.Standard().StandingRules);
        }

        ApplyQualification.Execute(
            groups,
            overallStanding: null,
            groupStandings,
            [groups, quarter],
            context.Clock);

        SeedSlotDraw.PlacePopulationIntoSlotsViaDraw(context, competition, quarter, qfSlotKeys);

        groups.Complete(context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Case 2 mid-state: Groups 2×4 finished → Top2 Qual Auto Place into QF slots (dual-write);
    /// no Slot Draw. KO stays Draft. WhoFeeds on QF Places = Qual.
    /// </summary>
    public static async Task BuildQualAutoPlaceMidAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Qual Auto Place → QF",
            Format = RecipeFormat.Groups,
            TeamCount = 8,
            GroupCount = 2,
            PlacesPerGroup = 4,
            StageName = "Phase de groupes",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);

        var qfSlotKeys = PairSlotKeys("QF", pairCount: 2);
        var quarter = CreateKnockoutStage(
            context, competition, "qf", "Quarts de finale", "Quarts de finale", qfSlotKeys);
        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(quarter, context.Clock);

        WireEachGroupQualificationToSlots(
            context.Ids, groups, quarter, positionFrom: 1, positionTo: 2, qfSlotKeys, context.Clock);

        var groupMatches = SeedMaterialization.AssignThenMaterializeGroups(context, competition, groups, entries);
        SeedLifecycle.PrepareAndStart(context, competition, groups, [groups, quarter], []);
        PlayMatches(context, competition, groupMatches, count: groupMatches.Count);

        var groupStandings = new Dictionary<GroupId, Standing>();
        foreach (var group in groups.Groups)
        {
            groupStandings[group.Id] = CalculateStanding.Execute(
                group.EntryIds,
                groupMatches,
                groups.Regulation.StandingRules ?? BootstrapRegulation.Standard().StandingRules);
        }

        ApplyQualification.Execute(
            groups,
            overallStanding: null,
            groupStandings,
            [groups, quarter],
            context.Clock);

        groups.Complete(context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Groups 2×2 finished → Top1 Qual ForForm → Championship Composition + provenance.
    /// Directs stay on Champ; FormPathResolutions recorded. Champ stays Draft.
    /// </summary>
    public static async Task BuildQualFormToChampMidAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Qual Forme → Championnat",
            Format = RecipeFormat.Groups,
            TeamCount = 4,
            GroupCount = 2,
            PlacesPerGroup = 2,
            StageName = "Phase de groupes",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);

        // 4 in groups + 2 directs on Championship (recipe TeamCount stays 4 for Groups skeleton).
        var entries = await RegisterTeamsAsync(
                context, competition, recipe, countOverride: 6, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);
        groups.ReplaceDrawRules(null, context.Clock);

        var ordered = entries.OrderBy(entry => entry.Id.Value).ToList();
        var groupPool = ordered.Take(4).ToList();
        var directs = ordered.Skip(4).Take(2).ToList();
        SeedMaterialization.AssignGroupsRoundRobin(groups, groupPool);
        AssignRootComposition(groups, groupPool, context.Clock);

        var champ = CreateChampionshipStage(context, competition, "champ", "Championnat");
        AssignRootComposition(champ, directs, context.Clock);

        WireEachGroupQualificationToForm(
            context.Ids, groups, champ, positionFrom: 1, positionTo: 1, context.Clock);

        var groupMatches = SeedMaterialization.MaterializeGroupsMatches(context, competition, groups);
        SeedLifecycle.PrepareAndStart(context, competition, groups, [groups, champ], []);
        PlayMatches(context, competition, groupMatches, count: groupMatches.Count);

        var groupStandings = new Dictionary<GroupId, Standing>();
        foreach (var group in groups.Groups)
        {
            groupStandings[group.Id] = CalculateStanding.Execute(
                group.EntryIds,
                groupMatches,
                groups.Regulation.StandingRules ?? BootstrapRegulation.Standard().StandingRules);
        }

        ApplyQualification.Execute(
            groups,
            overallStanding: null,
            groupStandings,
            [groups, champ],
            context.Clock);

        groups.Complete(context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Flux Qual→Forme: Championnat <see cref="StageStatus.Ready"/> with partial composition (2 directs, qualifiés en attente).
    /// Recette colonne Matchs — <c>PhaseRosterIncomplete</c>, Start bloqué.
    /// </summary>
    public static async Task BuildQualFormChampReadyPartialAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        var (_, groups, champ) = await SeedQualFormSixTeamDraftGraphAsync(context, cancellationToken)
            .ConfigureAwait(false);

        PrepareStage.Execute(champ, [groups, champ], context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Qual appliquée, composition complète (4), Prêt sans matérialisation — recette Materialize + Start bloqué.
    /// </summary>
    public static async Task BuildQualFormChampReadyFullAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        var (competition, groups, champ) = await SeedQualFormSixTeamDraftGraphAsync(context, cancellationToken)
            .ConfigureAwait(false);

        await FinishGroupsAndApplyQualFormAsync(context, competition, groups, champ)
            .ConfigureAwait(false);

        SeedLifecycle.PrepareOnly(context, competition, champ, [groups, champ]);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Championnat matérialisé et démarré après flux Qual→Forme (poules terminées).
    /// </summary>
    public static async Task BuildQualFormChampRunningAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        var (competition, groups, champ) = await SeedQualFormSixTeamDraftGraphAsync(context, cancellationToken)
            .ConfigureAwait(false);

        await FinishGroupsAndApplyQualFormAsync(context, competition, groups, champ)
            .ConfigureAwait(false);

        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            competition, champ, [groups, champ], context.Clock);
        var materialized = MaterializeMatches.Execute(
            competition,
            champ,
            [],
            context.Clock,
            [groups, champ]);
        foreach (var match in materialized.CreatedMatches)
        {
            context.Matches.Add(match);
        }

        PrepareCompetition.Execute(competition, context.Clock);
        StartStage.ExecuteForLoadedMatches(champ, context.Clock, materialized.CreatedMatches);
        StartCompetition.Execute(competition, context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Competition Competition, Stage Groups, Stage Champ)> SeedQualFormSixTeamDraftGraphAsync(
        ScenarioContext context,
        CancellationToken cancellationToken,
        string competitionLocalKey = "competition",
        string groupsStageLocalKey = "stage",
        string champStageLocalKey = "champ")
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Qual Forme → Championnat",
            Format = RecipeFormat.Groups,
            TeamCount = 4,
            GroupCount = 2,
            PlacesPerGroup = 2,
            StageName = "Phase de groupes",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(
                context,
                recipe,
                cancellationToken,
                competitionLocalKey: competitionLocalKey)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(
                context,
                competition,
                recipe,
                countOverride: 6,
                identityScope: competitionLocalKey,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(
            context,
            competition,
            recipe,
            stageLocalKey: groupsStageLocalKey);
        groups.ReplaceDrawRules(null, context.Clock);

        var ordered = entries.OrderBy(entry => entry.Id.Value).ToList();
        var groupPool = ordered.Take(4).ToList();
        var directs = ordered.Skip(4).Take(2).ToList();
        SeedMaterialization.AssignGroupsRoundRobin(groups, groupPool);
        AssignRootComposition(groups, groupPool, context.Clock);

        var champ = CreateChampionshipStage(context, competition, champStageLocalKey, "Championnat");
        AssignRootComposition(champ, directs, context.Clock);

        WireEachGroupQualificationToForm(
            context.Ids, groups, champ, positionFrom: 1, positionTo: 1, context.Clock);

        return (competition, groups, champ);
    }

    private static async Task FinishGroupsAndApplyQualFormAsync(
        ScenarioContext context,
        Competition competition,
        Stage groups,
        Stage champ)
    {
        var groupMatches = SeedMaterialization.MaterializeGroupsMatches(context, competition, groups);
        SeedLifecycle.PrepareAndStartStageOnly(context, competition, groups, [groups, champ], []);
        PlayMatches(context, competition, groupMatches, count: groupMatches.Count);

        var groupStandings = new Dictionary<GroupId, Standing>();
        foreach (var group in groups.Groups)
        {
            groupStandings[group.Id] = CalculateStanding.Execute(
                group.EntryIds,
                groupMatches,
                groups.Regulation.StandingRules ?? BootstrapRegulation.Standard().StandingRules);
        }

        ApplyQualification.Execute(
            groups,
            overallStanding: null,
            groupStandings,
            [groups, champ],
            context.Clock);

        groups.Complete(context.Clock);
        await Task.CompletedTask.ConfigureAwait(false);
    }

    /// <summary>
    /// Case 7 hybrid mid-state: Groups 2×4 finished → Top1 Auto Place + Top2 Population;
    /// remaining QF Places filled by Slot Draw from leftover Population pool. KO Draft.
    /// WhoFeeds: Auto slots = Qual; drawn slots = Draw.
    /// </summary>
    public static async Task BuildQualHybridAutoDrawMidAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Qual hybride Auto + Tirage",
            Format = RecipeFormat.Groups,
            TeamCount = 8,
            GroupCount = 2,
            PlacesPerGroup = 4,
            StageName = "Phase de groupes",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);

        var qfSlotKeys = PairSlotKeys("QF", pairCount: 2);
        var quarter = CreateKnockoutStage(
            context, competition, "qf", "Quarts de finale", "Quarts de finale", qfSlotKeys);
        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(quarter, context.Clock);

        // Top1 → QF-1-A / QF-2-A (Auto Place); Top2 → Population; Draw fills QF-*-B.
        WireHybridQualificationTop1PlaceTop2Population(
            context.Ids,
            groups,
            quarter,
            autoSlotKeys: [qfSlotKeys[0], qfSlotKeys[2]],
            context.Clock);

        var groupMatches = SeedMaterialization.AssignThenMaterializeGroups(context, competition, groups, entries);
        SeedLifecycle.PrepareAndStart(context, competition, groups, [groups, quarter], []);
        PlayMatches(context, competition, groupMatches, count: groupMatches.Count);

        var groupStandings = new Dictionary<GroupId, Standing>();
        foreach (var group in groups.Groups)
        {
            groupStandings[group.Id] = CalculateStanding.Execute(
                group.EntryIds,
                groupMatches,
                groups.Regulation.StandingRules ?? BootstrapRegulation.Standard().StandingRules);
        }

        ApplyQualification.Execute(
            groups,
            overallStanding: null,
            groupStandings,
            [groups, quarter],
            context.Clock);

        SeedSlotDraw.PlaceRemainingPopulationIntoEmptySlotsViaDraw(context, competition, quarter);

        groups.Complete(context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Case 3 mid-state: Cup QF played → winners Prog Auto Place into SF slots (dual-write);
    /// no orchestration PlacePopulation helper. SF Draft for materialize-from-slots.
    /// WhoFeeds on SF Places = Prog.
    /// </summary>
    public static async Task BuildProgAutoPlaceMidAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Prog Auto Place → SF",
            Format = RecipeFormat.Cup,
            TeamCount = 8,
            BracketSize = 8,
            StageName = "Quart de finale",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var quarter = ConfigurePrimaryStage(context, competition, recipe);
        AssignRootComposition(quarter, entries, context.Clock);
        quarter.ReplaceRoundTieFormat(
            quarter.Rounds[0].Id,
            new TieFormat(TieFormat.SingleLeg, aggregateScoring: false),
            context.Clock);
        SeedSlotDraw.EngageRandomDrawRules(quarter, context.Clock);
        SeedSlotDraw.ApplyCupSlotDrawDeterministic(context, quarter);

        var destinationKeys = new[] { "SF1-A", "SF1-B", "SF2-A", "SF2-B" };
        var situation = TestCompetition.For(competition, context.Clock, quarter);
        var semi = situation.AddKnockoutStage(
            "Demi-finale",
            "Demi-finales",
            destinationKeys,
            context.Ids.Stage("sf"));
        context.Stages.Add(semi);

        WireWinnerProgressionToSlotsPreMaterialize(
            context.Ids, quarter, semi, destinationKeys, context.Clock);

        var qfMatches = SeedMaterialization.MaterializeFromSlots(
            context, competition, quarter, pairKeys: null, situation.Stages);

        var qfFixtures = quarter.Rounds[0].Fixtures
            .OrderBy(fixture => fixture.Id.Value)
            .Take(4)
            .ToArray();
        if (qfFixtures.Length != 4)
        {
            throw new InvalidOperationException(
                $"Expected 4 QF fixtures for prog-auto-place-mid, found {qfFixtures.Length}.");
        }

        SeedLifecycle.RegisterMaterializedMatches(situation, qfMatches);
        situation
            .PrepareCompetition()
            .StartPrimaryStage()
            .StartCompetition();

        PlayDecisiveMatches(context, competition, qfMatches);
        ApplyAllProgressions(context, quarter, qfFixtures, qfMatches, situation.Stages);

        quarter.Complete(context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Structure flux QA — root Affectation + Qualification Auto Place exits, stays Draft.
    /// Groups 2×4 → QF (Top1/Top2 → Places); no matches played.
    /// WhoFeeds on QF Places = Qual paths (jump / edit on source).
    /// </summary>
    public static async Task BuildFluxQualifDraftAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Flux — Qualification Draft",
            Format = RecipeFormat.Groups,
            TeamCount = 8,
            GroupCount = 2,
            PlacesPerGroup = 4,
            StageName = "Phase de groupes",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);
        groups.ReplaceDrawRules(null, context.Clock);
        AssignRootComposition(groups, entries, context.Clock);

        var qfSlotKeys = PairSlotKeys("QF", pairCount: 2);
        var quarter = CreateKnockoutStage(
            context, competition, "qf", "Quarts de finale", "Quarts de finale", qfSlotKeys);

        WireEachGroupQualificationToSlots(
            context.Ids, groups, quarter, positionFrom: 1, positionTo: 2, qfSlotKeys, context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Structure flux QA — Qual Place → Championship Form (ForForm), stays Draft.
    /// Groups 2×2 (4) + 2 directs sur Championnat ; Top1 EachGroup → ForForm.
    /// Schematic Champ = sac ExpectedFormParticipants (2 resolved + 2 pending).
    /// </summary>
    public static async Task BuildFluxQualFormDraftAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Flux — Qual Forme Championnat",
            Format = RecipeFormat.Groups,
            TeamCount = 4,
            GroupCount = 2,
            PlacesPerGroup = 2,
            StageName = "Phase de groupes",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);

        // 4 in groups + 2 directs on Championship (recipe TeamCount stays 4 for Groups skeleton).
        var entries = await RegisterTeamsAsync(
                context, competition, recipe, countOverride: 6, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);
        groups.ReplaceDrawRules(null, context.Clock);

        var ordered = entries.OrderBy(entry => entry.Id.Value).ToList();
        var groupPool = ordered.Take(4).ToList();
        var directs = ordered.Skip(4).Take(2).ToList();
        SeedMaterialization.AssignGroupsRoundRobin(groups, groupPool);
        AssignRootComposition(groups, groupPool, context.Clock);

        var champ = CreateChampionshipStage(context, competition, "champ", "Championnat");
        AssignRootComposition(champ, directs, context.Clock);

        WireEachGroupQualificationToForm(
            context.Ids, groups, champ, positionFrom: 1, positionTo: 1, context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Structure flux QA — Prog Place → Groups pools (ForGroup), stays Draft.
    /// Cup 4 (Affectation) → Winner Prog ForGroup into 2 downstream groups.
    /// </summary>
    public static async Task BuildFluxProgGroupDraftAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Flux — Prog Groupe",
            Format = RecipeFormat.Cup,
            TeamCount = 4,
            BracketSize = 4,
            StageName = "Demi-finales",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var semi = ConfigurePrimaryStage(context, competition, recipe);
        AssignRootComposition(semi, entries, context.Clock);
        var sfFixtures = AddRoundFixtures(semi, count: 2, context.Clock);

        // Secondary Groups stage — ConfigureStructure is primary-only; seed skeleton via Domain APIs.
        var groups = Stage.Create(
            competition.Id,
            new StageName("Poules"),
            competition.Regulation,
            context.Ids.Stage("groups-aval"),
            context.Clock);
        competition.AddStage(groups.Id, context.Clock);
        groups.AddGroup("A", context.Clock);
        groups.AddGroup("B", context.Clock);
        groups.AddMatchday(1, context.Clock);
        groups.SetPlacesPerGroup(2);
        groups.SeedStandingRules(
            competition.Regulation.StandingRules,
            context.Clock);
        groups.SetMatchGenerationFormat(MatchGenerationFormat.SingleRoundRobin);
        groups.ReplaceDrawRules(null, context.Clock);
        context.Stages.Add(groups);

        var orderedGroups = groups.Groups.OrderBy(group => group.Name, StringComparer.Ordinal).ToArray();
        if (orderedGroups.Length != 2 || sfFixtures.Length != 2)
        {
            throw new InvalidOperationException("Prog → Group draft expects 2 SF fixtures and 2 destination groups.");
        }

        semi.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(
                    ToSourcePairKey(sfFixtures[0]),
                    ProgressionOutcome.Winner,
                    ProgressionDestination.ForGroup(groups.Id, orderedGroups[0].Id)),
                new ProgressionPath(
                    ToSourcePairKey(sfFixtures[1]),
                    ProgressionOutcome.Winner,
                    ProgressionDestination.ForGroup(groups.Id, orderedGroups[1].Id))
            ]),
            context.Clock,
            [semi, groups]);
        EnsureDecisiveRoundTieFormats(semi, context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Structure flux QA — Progression Auto Place exits (Winner/Loser) + Attribution 1–4, stays Draft.
    /// Semi (Affectation 4) → Final + Bronze Places; fixtures created to link paths.
    /// WhoFeeds on Final/Bronze Places = Prog paths.
    /// </summary>
    public static async Task BuildFluxProgPlacementDraftAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Flux — Progression + Attribution Draft",
            Format = RecipeFormat.Cup,
            TeamCount = 4,
            BracketSize = 4,
            StageName = "Demi-finales",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var sfSlotKeys = PairSlotKeys("SF", pairCount: 2);
        var semi = CreateKnockoutStage(
            context, competition, "sf", "Demi-finales", "Demi-finales", sfSlotKeys);
        AssignRootComposition(semi, entries, context.Clock);
        var sfFixtures = AddRoundFixtures(semi, count: 2, context.Clock);

        var final = CreateKnockoutStage(
            context, competition, "final", "Finale", "Finale", ["F-A", "F-B"]);
        var bronze = CreateKnockoutStage(
            context, competition, "bronze", "Match pour la 3e place", "Match pour la 3e place", ["B-A", "B-B"]);

        WireSemiToFinalAndBronzeAutoPlace(
            semi, final, bronze, sfFixtures, ["F-A", "F-B"], ["B-A", "B-B"], context.Clock);
        EnsureDecisiveRoundTieFormats(semi, context.Clock);

        var finalFixture = AddRoundFixtures(final, count: 1, context.Clock)[0];
        var bronzeFixture = AddRoundFixtures(bronze, count: 1, context.Clock)[0];
        WireFinalAndBronzePlacementAwards(final, finalFixture, bronze, bronzeFixture, context.Clock);
        EnsureDecisiveRoundTieFormats(final, context.Clock);
        EnsureDecisiveRoundTieFormats(bronze, context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Structure flux QA — multi-stage with empty edges (exits / Attribution empty).
    /// Overflow "Add an exit" / "Add an attribution" from the stage card.
    /// </summary>
    public static async Task BuildFluxEmptyRelationsDraftAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Flux — Relations vides Draft",
            Format = RecipeFormat.Groups,
            TeamCount = 8,
            GroupCount = 2,
            PlacesPerGroup = 4,
            StageName = "Phase de groupes",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);
        groups.ReplaceDrawRules(null, context.Clock);
        AssignRootComposition(groups, entries, context.Clock);

        var qf = CreateKnockoutStage(
            context,
            competition,
            "qf",
            "Quarts de finale",
            "Quarts de finale",
            PairSlotKeys("QF", pairCount: 2));

        // Fixtures so Progression Sorties can be authored on QF (empty rules).
        AddRoundFixtures(qf, count: 2, context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Structure flux QA — full Draft graph: Qual Auto Place + Progression Auto Place + Attribution.
    /// Groups → Semi Places (Top2) → Final/Bronze Places; root Affectation; no matches played.
    /// </summary>
    public static async Task BuildFluxFullGraphDraftAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Flux — Graphe complet Draft",
            Format = RecipeFormat.Groups,
            TeamCount = 8,
            GroupCount = 2,
            PlacesPerGroup = 4,
            StageName = "Phase de groupes",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);
        groups.ReplaceDrawRules(null, context.Clock);
        AssignRootComposition(groups, entries, context.Clock);

        var sfSlotKeys = PairSlotKeys("SF", pairCount: 2);
        var semi = CreateKnockoutStage(
            context, competition, "sf", "Demi-finales", "Demi-finales", sfSlotKeys);
        var sfFixtures = AddRoundFixtures(semi, count: 2, context.Clock);

        var final = CreateKnockoutStage(
            context, competition, "final", "Finale", "Finale", ["F-A", "F-B"]);
        var bronze = CreateKnockoutStage(
            context, competition, "bronze", "Match pour la 3e place", "Match pour la 3e place", ["B-A", "B-B"]);
        var finalFixture = AddRoundFixtures(final, count: 1, context.Clock)[0];
        var bronzeFixture = AddRoundFixtures(bronze, count: 1, context.Clock)[0];

        WireEachGroupQualificationToSlots(
            context.Ids, groups, semi, positionFrom: 1, positionTo: 2, sfSlotKeys, context.Clock);

        WireSemiToFinalAndBronzeAutoPlace(
            semi, final, bronze, sfFixtures, ["F-A", "F-B"], ["B-A", "B-B"], context.Clock);
        WireFinalAndBronzePlacementAwards(final, finalFixture, bronze, bronzeFixture, context.Clock);
        EnsureDecisiveRoundTieFormats(semi, context.Clock);
        EnsureDecisiveRoundTieFormats(final, context.Clock);
        EnsureDecisiveRoundTieFormats(bronze, context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Multi-stage Cup Running: QF Prog Auto Place → SF slots filled → SF materialized ~half played.
    /// </summary>
    public static async Task BuildCupSfRunningAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Coupe QF → SF (running)",
            Format = RecipeFormat.Cup,
            TeamCount = 8,
            BracketSize = 8,
            StageName = "Quart de finale",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var quarter = ConfigurePrimaryStage(context, competition, recipe);
        AssignRootComposition(quarter, entries, context.Clock);
        quarter.ReplaceRoundTieFormat(
            quarter.Rounds[0].Id,
            new TieFormat(TieFormat.SingleLeg, aggregateScoring: false),
            context.Clock);
        SeedSlotDraw.EngageRandomDrawRules(quarter, context.Clock);
        SeedSlotDraw.ApplyCupSlotDrawDeterministic(context, quarter);

        var situation = TestCompetition.For(competition, context.Clock, quarter);
        var semi = situation.AddKnockoutStage(
            "Demi-finale",
            "Demi-finales",
            ["SF1-A", "SF1-B", "SF2-A", "SF2-B"],
            context.Ids.Stage("sf"));
        context.Stages.Add(semi);

        var destinationKeys = new[] { "SF1-A", "SF1-B", "SF2-A", "SF2-B" };
        WireWinnerProgressionToSlotsPreMaterialize(
            context.Ids, quarter, semi, destinationKeys, context.Clock);

        var qfMatches = SeedMaterialization.MaterializeFromSlots(
            context, competition, quarter, pairKeys: null, situation.Stages);

        var qfFixtures = quarter.Rounds[0].Fixtures
            .OrderBy(fixture => fixture.Id.Value)
            .Take(4)
            .ToArray();
        if (qfFixtures.Length != 4)
        {
            throw new InvalidOperationException(
                $"Expected 4 QF fixtures for cup-sf-running, found {qfFixtures.Length}.");
        }

        SeedLifecycle.RegisterMaterializedMatches(situation, qfMatches);
        situation
            .PrepareCompetition()
            .StartPrimaryStage()
            .StartCompetition();

        PlayDecisiveMatches(context, competition, qfMatches);
        ApplyAllProgressions(context, quarter, qfFixtures, qfMatches, situation.Stages);

        quarter.Complete(context.Clock);
        semi.Prepare(context.Clock);

        var sfMatches = SeedMaterialization.MaterializeFromSlots(
            context,
            competition,
            semi,
            AdjacentPairKeys(pairCount: 2),
            situation.Stages,
            crossStageMatches: qfMatches);
        SeedLifecycle.RegisterMaterializedMatches(situation, sfMatches);
        SeedLifecycle.PrepareAndStartStage(context, competition, semi, situation.Stages, sfMatches);
        PlayMatches(context, competition, sfMatches, count: Math.Max(1, sfMatches.Count / 2));

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Championship structure assigned + materialize, stays Draft (healthy Structure edit surface).
    /// </summary>
    public static async Task BuildChampionshipStructureDraftAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Championnat — structure Draft",
            Format = RecipeFormat.Championship,
            TeamCount = 8,
            StageName = "Championnat",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var stage = ConfigurePrimaryStage(context, competition, recipe);
        AssignRootComposition(stage, entries, context.Clock);
        _ = SeedMaterialization.MaterializeForFormat(context, competition, stage, recipe, entries);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Draft multi-phase graph with intentional Structure validity issues (dangling Qual population
    /// targets) and a multi-destination progression — Topology / anomaly QA, stays Draft.
    /// </summary>
    public static async Task BuildStructureGraphInvalidAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Structure — graphe invalide",
            Format = RecipeFormat.Groups,
            TeamCount = 8,
            GroupCount = 2,
            PlacesPerGroup = 4,
            StageName = "Poules",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);
        groups.ReplaceDrawRules(null, context.Clock);

        var barrages = CreateKnockoutStage(
            context,
            competition,
            "barrages",
            "Barrages",
            "Barrages",
            ["BR-1-A", "BR-1-B"]);
        var finale = CreateKnockoutStage(
            context,
            competition,
            "final",
            "Finale",
            "Finale",
            ["F-A", "F-B"]);
        var bronze = CreateKnockoutStage(
            context,
            competition,
            "bronze",
            "Match pour la 3e place",
            "Match pour la 3e place",
            ["BRZ-A", "BRZ-B"]);

        // Two valid population destinations + two dangling stage targets → DanglingQualificationTarget.
        var ghostStageId = StageId.New();
        var orderedGroups = groups.Groups.OrderBy(group => group.Name, StringComparer.Ordinal).ToArray();
        if (orderedGroups.Length != 2)
        {
            throw new InvalidOperationException(
                $"Expected 2 groups for structure-graph-invalid, found {orderedGroups.Length}.");
        }

        var groupOrder = orderedGroups.Select(group => group.Id).ToArray();
        groups.ReplaceQualificationRules(
            QualificationRules.FromIntents(
                [
                    new QualificationIntent(
                        context.Ids.Intent("qual-br-g0-p1"),
                        order: 1,
                        QualificationIntentSourceKind.SingleGroup,
                        positionFrom: 1,
                        positionTo: 1,
                        barrages.Id,
                        groupId: orderedGroups[0].Id),
                    new QualificationIntent(
                        context.Ids.Intent("qual-br-g1-p1"),
                        order: 2,
                        QualificationIntentSourceKind.SingleGroup,
                        positionFrom: 1,
                        positionTo: 1,
                        barrages.Id,
                        groupId: orderedGroups[1].Id),
                    new QualificationIntent(
                        context.Ids.Intent("qual-ghost-g0-p2"),
                        order: 3,
                        QualificationIntentSourceKind.SingleGroup,
                        positionFrom: 2,
                        positionTo: 2,
                        ghostStageId,
                        groupId: orderedGroups[0].Id),
                    new QualificationIntent(
                        context.Ids.Intent("qual-ghost-g1-p2"),
                        order: 4,
                        QualificationIntentSourceKind.SingleGroup,
                        positionFrom: 2,
                        positionTo: 2,
                        ghostStageId,
                        groupId: orderedGroups[1].Id)
                ],
                groupOrder),
            context.Clock);

        var barragesFixture = AddCupRoundFixture(barrages, barrages.Rounds[0].Id, context.Clock);
        barrages.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(
                    ToSourcePairKey(barragesFixture),
                    ProgressionOutcome.Winner,
                    ProgressionDestination.ForPopulation(finale.Id)),
                new ProgressionPath(
                    ToSourcePairKey(barragesFixture),
                    ProgressionOutcome.Loser,
                    ProgressionDestination.ForPopulation(bronze.Id))
            ]),
            context.Clock,
            [barrages, finale, bronze]);
        EnsureDecisiveRoundTieFormats(barrages, context.Clock);

        SeedMaterialization.AssignGroupsRoundRobin(groups, entries);
        _ = SeedMaterialization.MaterializeGroupsMatches(context, competition, groups);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Invariants QA — SlotFeedMissing (Incomplete Signal) + PopulationShortfall on KO Places.
    /// Groups root fed; QF places empty — Draft persistable, not StructureGraphInvalid.
    /// </summary>
    public static async Task BuildInvariantsFeedMissingAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Invariants — SlotFeedMissing",
            Format = RecipeFormat.Groups,
            TeamCount = 8,
            GroupCount = 2,
            PlacesPerGroup = 4,
            StageName = "Poules",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);
        groups.ReplaceDrawRules(null, context.Clock);
        AssignRootComposition(groups, entries, context.Clock);

        _ = CreateKnockoutStage(
            context,
            competition,
            "qf",
            "Quarts",
            "Quarts",
            PairSlotKeys("QF", pairCount: 2));

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Invariants QA — EXEC-001 ConfrontationUndecidable (Prepare Gate).
    /// Necessary Prog without TAB — Draft persistable; Prepare must refuse.
    /// </summary>
    public static async Task BuildInvariantsExecUndecidableAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Invariants — ConfrontationUndecidable",
            Format = RecipeFormat.Cup,
            TeamCount = 4,
            BracketSize = 4,
            StageName = "Demi-finales",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var sfSlotKeys = PairSlotKeys("SF", pairCount: 2);
        var semi = CreateKnockoutStage(
            context, competition, "sf", "Demi-finales", "Demi-finales", sfSlotKeys);
        AssignRootComposition(semi, entries, context.Clock);
        var sfFixtures = AddRoundFixtures(semi, count: 2, context.Clock);

        var final = CreateKnockoutStage(
            context, competition, "final", "Finale", "Finale", ["F-A", "F-B"]);

        // Intentionally no TAB — EXEC-001 on necessary Progression.
        WireWinnerProgressionToSlots(
            context.Ids,
            semi,
            final,
            sfFixtures,
            ["F-A", "F-B"],
            context.Clock,
            "prog-exec-undecidable");

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Invariants QA — FLOW-001 CycleDetected (Prepare Gate, Draft Signal).
    /// </summary>
    public static async Task BuildInvariantsFlowCycleAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Invariants — CycleDetected",
            Format = RecipeFormat.Groups,
            TeamCount = 8,
            GroupCount = 2,
            PlacesPerGroup = 4,
            StageName = "Phase A",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var phaseA = ConfigurePrimaryStage(context, competition, recipe);
        phaseA.ReplaceDrawRules(null, context.Clock);
        AssignRootComposition(phaseA, entries, context.Clock);

        var phaseB = Stage.Create(
            competition.Id,
            new StageName("Phase B"),
            StageRegulation.MaterializeFrom(competition.Regulation, isClassifyingPhase: true),
            context.Ids.Stage("phase-b"),
            context.Clock);
        phaseB.AddGroup("B1", context.Clock);
        phaseB.AddGroup("B2", context.Clock);
        phaseB.SetPlacesPerGroup(4);
        phaseB.AddMatchday(1, context.Clock);
        competition.AddStage(phaseB.Id, context.Clock);
        context.Stages.Add(phaseB);

        phaseA.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Top, 2),
                    QualificationDestination.ForPopulation(phaseB.Id))
            ]),
            context.Clock);
        phaseB.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Top, 2),
                    QualificationDestination.ForPopulation(phaseA.Id))
            ]),
            context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Invariants QA — FLOW-004 RoutingNondeterminism (duplicate Qual source → two Population destinations).
    /// </summary>
    public static async Task BuildInvariantsFlowRoutingAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Invariants — RoutingNondeterminism",
            Format = RecipeFormat.Groups,
            TeamCount = 8,
            GroupCount = 2,
            PlacesPerGroup = 4,
            StageName = "Poules",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);
        groups.ReplaceDrawRules(null, context.Clock);
        AssignRootComposition(groups, entries, context.Clock);

        var destA = CreateChampionshipStage(context, competition, "dest-a", "Destination A");
        var destB = CreateChampionshipStage(context, competition, "dest-b", "Destination B");

        groups.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    QualificationDestination.ForPopulation(destA.Id)),
                new QualificationPath(
                    2,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    QualificationDestination.ForPopulation(destB.Id))
            ]),
            context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Invariants QA — NUM-001 OverCapacityEdge (Prepare Gate) on Cup Places.
    /// </summary>
    public static async Task BuildInvariantsNumOverCapacityAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Invariants — OverCapacityEdge",
            Format = RecipeFormat.Groups,
            TeamCount = 8,
            GroupCount = 2,
            PlacesPerGroup = 4,
            StageName = "Poules",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);
        groups.ReplaceDrawRules(null, context.Clock);
        AssignRootComposition(groups, entries, context.Clock);

        // Destination capacity = 2 Places; Qual Top 4 → OverCapacityEdge on KO.
        var ko = CreateKnockoutStage(
            context, competition, "ko", "Barrages", "Barrages", ["KO-A", "KO-B"]);
        groups.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Top, 4),
                    QualificationDestination.ForPopulation(ko.Id))
            ]),
            context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Invariants QA — NUM-002a OverExtraction (Prepare Gate): EachGroup Top 1–3
    /// from PlacesPerGroup 2 (2×3 = 6 &gt; capacity 4).
    /// </summary>
    public static async Task BuildInvariantsNumOverExtractionAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Invariants — OverExtraction",
            Format = RecipeFormat.Groups,
            TeamCount = 4,
            GroupCount = 2,
            PlacesPerGroup = 2,
            StageName = "Poules",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);
        groups.ReplaceDrawRules(null, context.Clock);
        AssignRootComposition(groups, entries, context.Clock);

        var next = CreateChampionshipStage(context, competition, "next", "Phase suivante");

        // EachGroup positions 1–3 on groups of 2 → 6 extracted vs capacity 4.
        WireEachGroupQualificationToPopulation(
            context.Ids, groups, next, positionFrom: 1, positionTo: 3, context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Invariants QA — AuthoredAwardUnreachable outside Ready: award source pair missing.
    /// </summary>
    public static async Task BuildInvariantsResultUnreachableAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Invariants — AuthoredAwardUnreachable",
            Format = RecipeFormat.Cup,
            TeamCount = 2,
            BracketSize = 2,
            StageName = "Finale",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var final = ConfigurePrimaryStage(context, competition, recipe);
        AssignRootComposition(final, entries, context.Clock);
        EnsureDecisiveRoundTieFormats(final, context.Clock);

        // Domain rejects award paths whose source is already missing; seed a reachable
        // path then drop the confrontation so Analyzer reports AuthoredAwardUnreachable.
        var pairKey = final.BracketPairs.Count > 0
            ? final.BracketPairs[0].PairKey
            : throw new InvalidOperationException("Finale seed expects a structural BracketPair.");
        final.ReplacePlacementAwardRules(
            new PlacementAwardRules(
            [
                new PlacementAwardPath(pairKey, ProgressionOutcome.Winner, rank: 1)
            ]),
            context.Clock);
        final.ClearBracketPairs();

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Multi-stage Cup demo: QF played → Prog Auto Place into SF slots (WhoFeeds = Prog);
    /// does <strong>not</strong> call materialize-from-slots (Overview / Stage UI owns that step).
    /// </summary>
    /// <remarks>
    /// Birth / KO topology / gated Prepare·Start via TestKit. Slot draw apply, play, and
    /// ApplyProgression stay DevSeed (MatchEnrichment / SeedSlotDraw) — not TestKit surface.
    /// </remarks>
    public static async Task BuildCupQfSfAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Coupe QF → SF",
            Format = RecipeFormat.Cup,
            TeamCount = 8,
            BracketSize = 8,
            StageName = "Quart de finale",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var quarter = ConfigurePrimaryStage(context, competition, recipe);
        AssignRootComposition(quarter, entries, context.Clock);
        quarter.ReplaceRoundTieFormat(
            quarter.Rounds[0].Id,
            new TieFormat(TieFormat.SingleLeg, aggregateScoring: false),
            context.Clock);

        // Engage DrawRules so Structure chrome (badge + CTA) matches the seeded Slot draw execution.
        quarter.ReplaceDrawRules(new DrawRules(DrawMode.Random), context.Clock);
        SeedSlotDraw.ApplyCupSlotDrawDeterministic(context, quarter);

        var situation = TestCompetition.For(competition, context.Clock, quarter);
        var semi = situation.AddKnockoutStage(
            "Demi-finale",
            "Demi-finales",
            ["SF1-A", "SF1-B", "SF2-A", "SF2-B"],
            context.Ids.Stage("sf"));
        context.Stages.Add(semi);

        var destinationKeys = new[] { "SF1-A", "SF1-B", "SF2-A", "SF2-B" };

        // Prog Auto Place → SF Places (WhoFeeds = Progression). Intent expand stays DevSeed helper.
        WireWinnerProgressionToSlotsPreMaterialize(
            context.Ids, quarter, semi, destinationKeys, context.Clock);

        var qfMatches = SeedMaterialization.MaterializeFromSlots(
            context, competition, quarter, pairKeys: null, situation.Stages);

        var qfFixtures = quarter.Rounds[0].Fixtures
            .OrderBy(fixture => fixture.Id.Value)
            .Take(4)
            .ToArray();
        if (qfFixtures.Length != 4)
        {
            throw new InvalidOperationException(
                $"Expected 4 QF fixtures for cup-qf-sf, found {qfFixtures.Length}.");
        }

        // SF stays Draft (from-slots opportunity). PrepareStage gates over situation.Stages.
        SeedLifecycle.RegisterMaterializedMatches(situation, qfMatches);
        situation
            .PrepareCompetition()
            .StartPrimaryStage()
            .StartCompetition();

        PlayDecisiveMatches(context, competition, qfMatches);
        ApplyAllProgressions(context, quarter, qfFixtures, qfMatches, situation.Stages);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Coupe de France multi-stage: R32 Slot draw → Winner→Population intents → Slot Draw placement
    /// through Final; PlacementAwards 1–2; Completed + Outcome.
    /// Ignores <see cref="ScenarioContext.Progress"/> (fixed seed). Mid-bracket from-slots demo = <c>cup-qf-sf</c>.
    /// </summary>
    public static async Task BuildCoupeDeFranceMultiStageAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Coupe de France",
            Format = RecipeFormat.Cup,
            TeamCount = 32,
            BracketSize = 32,
            StageName = "32es de finale",
            TeamNames = TeamNameSource.Dataset,
            DatasetCompetitionKey = "coupe-de-france"
        };

        var competition = await CreateCompetitionFromRecipeAsync(
                context,
                recipe,
                cancellationToken,
                BootstrapRegulation.Standard())
            .ConfigureAwait(false);
        await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var roundOf32 = ConfigurePrimaryStage(context, competition, recipe);
        AssignRootComposition(roundOf32, [.. competition.Entries], context.Clock);
        roundOf32.ReplaceRoundTieFormat(
            roundOf32.Rounds[0].Id,
            new TieFormat(TieFormat.SingleLeg, aggregateScoring: false),
            context.Clock);
        roundOf32.ReplaceDrawRules(new DrawRules(DrawMode.Random), context.Clock);
        SeedSlotDraw.ApplyCupSlotDrawDeterministic(context, roundOf32);

        var r16SlotKeys = PairSlotKeys("R16", pairCount: 8);
        var qfSlotKeys = PairSlotKeys("QF", pairCount: 4);
        var sfSlotKeys = PairSlotKeys("SF", pairCount: 2);
        var finalSlotKeys = new[] { "F-A", "F-B" };

        var roundOf16 = CreateKnockoutStage(
            context, competition, "r16", "16es de finale", "16es de finale", r16SlotKeys);
        var quarter = CreateKnockoutStage(
            context, competition, "qf", "Quarts de finale", "Quarts de finale", qfSlotKeys);
        var semi = CreateKnockoutStage(
            context, competition, "sf", "Demis de finale", "Demis de finale", sfSlotKeys);
        var final = CreateKnockoutStage(
            context, competition, "final", "Finale", "Finale", finalSlotKeys);

        roundOf16.ReplaceDrawRules(new DrawRules(DrawMode.Random), context.Clock);
        quarter.ReplaceDrawRules(new DrawRules(DrawMode.Random), context.Clock);
        semi.ReplaceDrawRules(new DrawRules(DrawMode.Random), context.Clock);
        final.ReplaceDrawRules(new DrawRules(DrawMode.Random), context.Clock);

        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(semi, context.Clock);
        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(final, context.Clock);

        Stage[] allStages = [roundOf32, roundOf16, quarter, semi, final];

        WireWinnerProgressionToPopulationPreMaterialize(
            context.Ids, roundOf32, roundOf16, context.Clock, intentKey: "prog-cdf-r32");

        var r32Matches = SeedMaterialization.MaterializeFromSlots(
            context, competition, roundOf32, pairKeys: null, allStages);

        var r32Fixtures = roundOf32.Rounds[0].Fixtures
            .OrderBy(fixture => fixture.Id.Value)
            .Take(16)
            .ToArray();
        if (r32Fixtures.Length != 16)
        {
            throw new InvalidOperationException(
                $"Expected 16 R32 fixtures for coupe-de-france, found {r32Fixtures.Length}.");
        }

        SeedLifecycle.PrepareAndStart(context, competition, roundOf32, allStages, r32Matches);

        PlayDecisiveMatches(context, competition, r32Matches);
        ApplyAllProgressions(context, roundOf32, r32Fixtures, r32Matches, allStages);
        SeedSlotDraw.PlacePopulationIntoSlotsViaDraw(context, competition, roundOf16, r16SlotKeys);

        var r16Matches = PlayKnockoutRound(
            context,
            competition,
            roundOf16,
            AdjacentPairKeys(pairCount: 8),
            expectedFixtures: 8,
            nextStage: quarter,
            nextSlotKeys: qfSlotKeys,
            allStages,
            placeViaSlotDraw: true,
            intentKey: "prog-cdf-r16");
        PlayKnockoutRound(
            context,
            competition,
            quarter,
            AdjacentPairKeys(pairCount: 4),
            expectedFixtures: 4,
            nextStage: semi,
            nextSlotKeys: sfSlotKeys,
            allStages,
            crossStageMatches: r16Matches,
            placeViaSlotDraw: true,
            intentKey: "prog-cdf-qf");
        var semiMatches = PlayKnockoutRound(
            context,
            competition,
            semi,
            AdjacentPairKeys(pairCount: 2),
            expectedFixtures: 2,
            nextStage: final,
            nextSlotKeys: finalSlotKeys,
            allStages,
            placeViaSlotDraw: true,
            intentKey: "prog-cdf-sf");

        WireFinalPlacementAwardsPreMaterialize(final, context.Clock);
        var finalMatches = SeedMaterialization.MaterializeFromSlots(
            context,
            competition,
            final,
            AdjacentPairKeys(pairCount: 1),
            allStages,
            crossStageMatches: semiMatches);
        SeedLifecycle.PrepareAndStartStage(context, competition, final, allStages, finalMatches);
        PlayDecisiveMatches(context, competition, finalMatches);

        SeedLifecycle.CompleteAllRunning(context, competition, allStages);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Euro: Groups 6×4 → EachGroup Top2 + AcrossGroups best 4 thirds → R16 population → Slot Draw
    /// → QF→SF→Final; PlacementAwards 1–2; Completed + Outcome. No bronze. Ignores progress.
    /// </summary>
    public static async Task BuildEuroAcrossGroupsAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "UEFA European Championship",
            Format = RecipeFormat.Groups,
            TeamCount = 24,
            GroupCount = 6,
            PlacesPerGroup = 4,
            StageName = "Phase de groupes",
            TeamNames = TeamNameSource.Dataset,
            DatasetCompetitionKey = "euro"
        };

        var competition = await CreateCompetitionFromRecipeAsync(
                context,
                recipe,
                cancellationToken,
                BootstrapRegulation.Standard())
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);
        AssignRootComposition(groups, entries, context.Clock);

        var r16SlotKeys = PairSlotKeys("R16", pairCount: 8);
        var qfSlotKeys = PairSlotKeys("QF", pairCount: 4);
        var sfSlotKeys = PairSlotKeys("SF", pairCount: 2);
        var finalSlotKeys = new[] { "F-A", "F-B" };

        var roundOf16 = CreateKnockoutStage(
            context, competition, "r16", "Huitièmes de finale", "Huitièmes de finale", r16SlotKeys);
        var quarter = CreateKnockoutStage(
            context, competition, "qf", "Quarts de finale", "Quarts de finale", qfSlotKeys);
        var semi = CreateKnockoutStage(
            context, competition, "sf", "Demis de finale", "Demis de finale", sfSlotKeys);
        var final = CreateKnockoutStage(
            context, competition, "final", "Finale", "Finale", finalSlotKeys);

        roundOf16.ReplaceDrawRules(new DrawRules(DrawMode.Random), context.Clock);
        quarter.ReplaceDrawRules(new DrawRules(DrawMode.Random), context.Clock);
        semi.ReplaceDrawRules(new DrawRules(DrawMode.Random), context.Clock);
        final.ReplaceDrawRules(new DrawRules(DrawMode.Random), context.Clock);

        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(roundOf16, context.Clock);
        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(quarter, context.Clock);
        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(semi, context.Clock);
        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(final, context.Clock);

        WireEuroQualification(context.Ids, groups, roundOf16, context.Clock);

        Stage[] allStages = [groups, roundOf16, quarter, semi, final];
        var groupMatches = SeedMaterialization.AssignThenMaterializeGroups(context, competition, groups, entries);
        SeedLifecycle.PrepareAndStart(context, competition, groups, allStages, []);
        PlayMatches(context, competition, groupMatches, count: groupMatches.Count);

        var groupStandings = new Dictionary<GroupId, Standing>();
        foreach (var group in groups.Groups)
        {
            groupStandings[group.Id] = CalculateStanding.Execute(
                group.EntryIds,
                groupMatches,
                groups.Regulation.StandingRules ?? BootstrapRegulation.Standard().StandingRules);
        }

        ApplyQualification.Execute(
            groups,
            overallStanding: null,
            groupStandings,
            groupMatches,
            allStages,
            context.Clock);

        SeedSlotDraw.PlacePopulationIntoSlotsViaDraw(context, competition, roundOf16, r16SlotKeys);

        var r16Matches = PlayKnockoutRound(
            context,
            competition,
            roundOf16,
            AdjacentPairKeys(pairCount: 8),
            expectedFixtures: 8,
            nextStage: quarter,
            nextSlotKeys: qfSlotKeys,
            allStages,
            placeViaSlotDraw: true,
            intentKey: "prog-euro-r16");
        var qfMatches = PlayKnockoutRound(
            context,
            competition,
            quarter,
            AdjacentPairKeys(pairCount: 4),
            expectedFixtures: 4,
            nextStage: semi,
            nextSlotKeys: sfSlotKeys,
            allStages,
            crossStageMatches: r16Matches,
            placeViaSlotDraw: true,
            intentKey: "prog-euro-qf");
        var semiMatches = PlayKnockoutRound(
            context,
            competition,
            semi,
            AdjacentPairKeys(pairCount: 2),
            expectedFixtures: 2,
            nextStage: final,
            nextSlotKeys: finalSlotKeys,
            allStages,
            crossStageMatches: qfMatches,
            placeViaSlotDraw: true,
            intentKey: "prog-euro-sf");

        WireFinalPlacementAwardsPreMaterialize(final, context.Clock);
        var finalMatches = SeedMaterialization.MaterializeFromSlots(
            context,
            competition,
            final,
            AdjacentPairKeys(pairCount: 1),
            allStages,
            crossStageMatches: semiMatches);
        SeedLifecycle.PrepareAndStartStage(context, competition, final, allStages, finalMatches);
        PlayDecisiveMatches(context, competition, finalMatches);

        SeedLifecycle.CompleteAllRunning(context, competition, allStages);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// World Cup Case 1: Groups 8×4 → Top2 → R16 population → Slot Draw;
    /// then Prog Auto Place QF→SF→Final+Bronze (WhoFeeds = Prog); PlacementAwards 1–4; Completed.
    /// Groups→R16 product choice = Qual→Population→Draw (not Auto bracket). Auto Place / hybrid = dedicated scenarios.
    /// Ignores progress (fixed seed). Mid-bracket from-slots demo = <c>cup-qf-sf</c>.
    /// </summary>
    public static async Task BuildWorldCupAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "FIFA World Cup",
            Format = RecipeFormat.Groups,
            TeamCount = 32,
            GroupCount = 8,
            PlacesPerGroup = 4,
            StageName = "Phase de groupes",
            TeamNames = TeamNameSource.Dataset,
            DatasetCompetitionKey = "world-cup"
        };

        var competition = await CreateCompetitionFromRecipeAsync(
                context,
                recipe,
                cancellationToken,
                BootstrapRegulation.Standard())
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);
        AssignRootComposition(groups, entries, context.Clock);

        var r16SlotKeys = WorldCupR16SlotKeys;
        var qfSlotKeys = PairSlotKeys("QF", pairCount: 4);
        var sfSlotKeys = PairSlotKeys("SF", pairCount: 2);
        var finalSlotKeys = new[] { "F-A", "F-B" };
        var bronzeSlotKeys = new[] { "B-A", "B-B" };

        var roundOf16 = CreateKnockoutStage(
            context, competition, "r16", "Huitièmes de finale", "Huitièmes de finale", r16SlotKeys);
        var quarter = CreateKnockoutStage(
            context, competition, "qf", "Quarts de finale", "Quarts de finale", qfSlotKeys);
        var semi = CreateKnockoutStage(
            context, competition, "sf", "Demis de finale", "Demis de finale", sfSlotKeys);
        var final = CreateKnockoutStage(
            context, competition, "final", "Finale", "Finale", finalSlotKeys);
        var bronze = CreateKnockoutStage(
            context, competition, "bronze", "Match pour la 3e place", "Match pour la 3e place", bronzeSlotKeys);

        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(roundOf16, context.Clock);
        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(quarter, context.Clock);
        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(semi, context.Clock);
        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(final, context.Clock);
        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(bronze, context.Clock);

        WireWorldCupQualification(context.Ids, groups, roundOf16, context.Clock);

        Stage[] allStages = [groups, roundOf16, quarter, semi, final, bronze];
        var groupMatches = SeedMaterialization.AssignThenMaterializeGroups(context, competition, groups, entries);
        SeedLifecycle.PrepareAndStart(context, competition, groups, allStages, []);
        PlayMatches(context, competition, groupMatches, count: groupMatches.Count);

        var groupStandings = new Dictionary<GroupId, Standing>();
        foreach (var group in groups.Groups)
        {
            groupStandings[group.Id] = CalculateStanding.Execute(
                group.EntryIds,
                groupMatches,
                groups.Regulation.StandingRules ?? BootstrapRegulation.Standard().StandingRules);
        }

        ApplyQualification.Execute(
            groups,
            overallStanding: null,
            groupStandings,
            allStages,
            context.Clock);

        SeedSlotDraw.PlacePopulationIntoSlotsViaDraw(context, competition, roundOf16, r16SlotKeys);

        var r16Matches = PlayKnockoutRound(
            context,
            competition,
            roundOf16,
            AdjacentPairKeys(pairCount: 8),
            expectedFixtures: 8,
            nextStage: quarter,
            nextSlotKeys: qfSlotKeys,
            allStages);
        var qfMatches = PlayKnockoutRound(
            context,
            competition,
            quarter,
            AdjacentPairKeys(pairCount: 4),
            expectedFixtures: 4,
            nextStage: semi,
            nextSlotKeys: sfSlotKeys,
            allStages,
            crossStageMatches: r16Matches);

        WireSemiToFinalAndBronzeAutoPlacePreMaterialize(
            semi, final, bronze, finalSlotKeys, bronzeSlotKeys, context.Clock);
        WireFinalAndBronzePlacementAwardsPreMaterialize(final, bronze, context.Clock);
        var sfMatches = SeedMaterialization.MaterializeFromSlots(
            context,
            competition,
            semi,
            AdjacentPairKeys(pairCount: 2),
            allStages,
            crossStageMatches: qfMatches);
        var sfFixtures = OrderedFixtures(semi, expectedCount: 2);
        SeedLifecycle.PrepareAndStartStage(context, competition, semi, allStages, sfMatches);
        PlayDecisiveMatches(context, competition, sfMatches);
        ApplyAllProgressions(context, semi, sfFixtures, sfMatches, allStages);

        var finalMatches = SeedMaterialization.MaterializeFromSlots(
            context,
            competition,
            final,
            AdjacentPairKeys(pairCount: 1),
            allStages,
            crossStageMatches: sfMatches);
        var bronzeMatches = SeedMaterialization.MaterializeFromSlots(
            context,
            competition,
            bronze,
            AdjacentPairKeys(pairCount: 1),
            allStages,
            crossStageMatches: sfMatches);
        SeedLifecycle.PrepareAndStartStage(context, competition, final, allStages, finalMatches);
        SeedLifecycle.PrepareAndStartStage(context, competition, bronze, allStages, bronzeMatches);
        PlayDecisiveMatches(context, competition, finalMatches);
        PlayDecisiveMatches(context, competition, bronzeMatches);

        SeedLifecycle.CompleteAllRunning(context, competition, allStages);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Regulation hub QA seed: classifying groups + multi-round final phase (QF/SF two-legs · single Final),
    /// ET+TAB MatchRules, remains <see cref="CompetitionStatus.Draft"/> so <c>ReplaceRegulation</c> stays available.
    /// </summary>
    public static async Task BuildRegulationHubDemoAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Démo Règlement",
            Format = RecipeFormat.Groups,
            TeamCount = 8,
            GroupCount = 2,
            PlacesPerGroup = 4,
            StageName = "Groupes",
            TeamNames = TeamNameSource.Generated
        };

        var baseline = BootstrapRegulation.Standard();
        var regulation = new Regulation(
            new EntryRules(minimumTeams: 8, maximumTeams: 16),
            baseline.MatchRules,
            baseline.StandingRules);

        var competition = await CreateCompetitionAsync(
                context,
                recipe.DisplayName,
                regulation: regulation,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(
                context,
                competition,
                recipe,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);
        groups.ReplaceStandingRules(
            new StandingRules(
                new PointsPolicy(winPoints: 3, drawPoints: 1, lossPoints: 0),
                [
                    RankingCriterion.Points,
                    RankingCriterion.Wins,
                    RankingCriterion.GoalDifference,
                    RankingCriterion.GoalsFor,
                    RankingCriterion.HeadToHead
                ]),
            context.Clock);
        groups.ReplaceDrawRules(
            new DrawRules(DrawMode.Random, potRules: new PotRules(4)),
            context.Clock);
        SeedMaterialization.AssignGroupsRoundRobin(groups, entries);
        _ = SeedMaterialization.MaterializeGroupsMatches(context, competition, groups);

        var richTie = new TieFormat(
            TieFormat.TwoLegs,
            aggregateScoring: true,
            awayGoalsRule: new AwayGoalsRule(),
            extraTimeRule: new ExtraTimeRule(),
            penaltyShootoutRule: new PenaltyShootoutRule());
        var finalTie = new TieFormat(TieFormat.SingleLeg, aggregateScoring: false);

        var knockout = Stage.Create(
            competition.Id,
            new StageName("Phase finale"),
            StageRegulation.MaterializeFrom(competition.Regulation, isClassifyingPhase: false),
            context.Ids.Stage("final"),
            context.Clock);
        knockout.ReplaceDefaultTieFormat(richTie, context.Clock);
        var quarterRound = knockout.AddRound("Quarts de finale", richTie, context.Clock);
        var semiRound = knockout.AddRound("Demis de finale", richTie, context.Clock);
        var finalRound = knockout.AddRound("Finale", finalTie, context.Clock);
        knockout.ArrangeRounds([quarterRound.Id, semiRound.Id, finalRound.Id]);
        knockout.AddSlot("QF-1-A");
        knockout.AddSlot("QF-1-B");
        knockout.AddSlot("F-A");
        knockout.AddSlot("F-B");
        knockout.ReplaceBracketPairs([new BracketPair("P1", "F-A", "F-B")]);
        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(knockout, context.Clock);
        competition.AddStage(knockout.Id, context.Clock);
        context.Stages.Add(knockout);

        var finalFixture = knockout.AddFixture(finalRound.Id, context.Clock, "F-A", "F-B", "P1");
        WireFinalPlacementAwards(knockout, finalFixture, context.Clock);

        WireEachGroupQualificationToPopulation(
            context.Ids, groups, knockout, positionFrom: 1, positionTo: 1, context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Regulation hub QA seed: single KO round with a rich TwoLegs TieFormat (homogeneous tokens),
    /// remains <see cref="CompetitionStatus.Draft"/>.
    /// </summary>
    public static async Task BuildRegulationTieHomogeneousDemoAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Démo Confrontation homogène",
            Format = RecipeFormat.Cup,
            TeamCount = 2,
            BracketSize = 2,
            StageName = "Finale",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var richTie = new TieFormat(
            TieFormat.TwoLegs,
            aggregateScoring: true,
            awayGoalsRule: new AwayGoalsRule(),
            extraTimeRule: new ExtraTimeRule(),
            penaltyShootoutRule: new PenaltyShootoutRule());

        var final = CreateKnockoutStage(
            context,
            competition,
            "final",
            "Finale",
            "Finale",
            ["F-A", "F-B"]);
        MatchEnrichment.SpecializeWithExtraTimeAndPenalties(final, context.Clock);
        final.ReplaceDefaultTieFormat(richTie, context.Clock);
        final.ReplaceRoundTieFormat(final.Rounds[0].Id, richTie, context.Clock);
        var finalFixture = AddCupRoundFixture(final, final.Rounds[0].Id, context.Clock);
        WireFinalPlacementAwards(final, finalFixture, context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Structure / Confrontation QA: one Cup phase Draft with three rounds, each a distinct TieFormat.
    /// </summary>
    public static async Task BuildConfrontationMultiRoundDemoAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Démo Confrontation multi-tours",
            Format = RecipeFormat.Cup,
            TeamCount = 8,
            BracketSize = 8,
            StageName = "Tableau",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(
                context,
                competition,
                recipe,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        // Default ≠ any round — makes the "default format" section visibly distinct.
        var defaultTie = new TieFormat(
            TieFormat.TwoLegs,
            aggregateScoring: true,
            awayGoalsRule: new AwayGoalsRule());
        var quarterTie = new TieFormat(TieFormat.SingleLeg, aggregateScoring: false);
        var semiTie = new TieFormat(
            TieFormat.TwoLegs,
            aggregateScoring: true,
            awayGoalsRule: new AwayGoalsRule(),
            extraTimeRule: new ExtraTimeRule());
        var finalTie = new TieFormat(
            TieFormat.SingleLeg,
            aggregateScoring: false,
            extraTimeRule: new ExtraTimeRule(),
            penaltyShootoutRule: new PenaltyShootoutRule());

        const int firstRoundConfrontations = 4;
        const int competitiveRoundCount = 3;
        var treeIntent = StructureIntent.CupTree(
            firstRoundConfrontations,
            competitiveRoundCount,
            thirdPlaceEnabled: false,
            stageName: "Tableau");
        var situation = TestCompetition.For(competition, context.Clock)
            .WithStructure(treeIntent, context.Ids.Stage("tableau"));
        var stage = situation.RequirePrimaryStage();

        var quarterRound = CupBracketRoundMapping.ResolveRoundByCupTreeNumber(stage.Rounds, 1)
            ?? throw new InvalidOperationException("Cup tree round 1 is missing after materialization.");
        var semiRound = CupBracketRoundMapping.ResolveRoundByCupTreeNumber(stage.Rounds, 2)
            ?? throw new InvalidOperationException("Cup tree round 2 is missing after materialization.");
        var finalRound = CupBracketRoundMapping.ResolveRoundByCupTreeNumber(stage.Rounds, 3)
            ?? throw new InvalidOperationException("Cup tree round 3 is missing after materialization.");

        stage.ReplaceDefaultTieFormat(defaultTie, context.Clock);
        stage.ReplaceRoundTieFormat(quarterRound.Id, quarterTie, context.Clock);
        stage.ReplaceRoundTieFormat(semiRound.Id, semiTie, context.Clock);
        stage.ReplaceRoundTieFormat(finalRound.Id, finalTie, context.Clock);

        // Fixtures required for Progression Expand / Tour × Outcome authoring.
        AddFixturesToRound(stage, quarterRound.Id, count: 4, context.Clock);
        AddFixturesToRound(stage, semiRound.Id, count: 2, context.Clock);
        AddFixturesToRound(stage, finalRound.Id, count: 1, context.Clock);

        AssignRootComposition(stage, entries, context.Clock);
        context.Stages.Add(stage);

        // Aval peer — empty Sorties so the Progression dialog can be authored end-to-end.
        _ = CreateKnockoutStage(
            context,
            competition,
            "aval",
            "Phase aval",
            "Tour principal",
            PairSlotKeys("A", pairCount: 2));

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Materialize → wire Winner progression → start → play → apply → fill next Places.
    /// <paramref name="placeViaSlotDraw"/> true = Winner→Population then Slot Draw (WhoFeeds = Draw);
    /// false = Prog Auto Place into Places (WhoFeeds = Progression).
    /// </summary>
    private static IReadOnlyList<Match> PlayKnockoutRound(
        ScenarioContext context,
        Competition competition,
        Stage stage,
        IReadOnlyList<string>? pairKeys,
        int expectedFixtures,
        Stage nextStage,
        string[] nextSlotKeys,
        IReadOnlyList<Stage> allStages,
        IReadOnlyList<Match>? crossStageMatches = null,
        bool placeViaSlotDraw = false,
        string intentKey = "prog-winner")
    {
        if (placeViaSlotDraw)
        {
            WireWinnerProgressionToPopulationPreMaterialize(
                context.Ids, stage, nextStage, context.Clock, intentKey);
        }
        else
        {
            WireWinnerProgressionToSlotsPreMaterialize(
                context.Ids, stage, nextStage, nextSlotKeys, context.Clock, intentKey);
        }

        var matches = SeedMaterialization.MaterializeFromSlots(
            context,
            competition,
            stage,
            pairKeys,
            allStages,
            crossStageMatches);
        var fixtures = OrderedFixtures(stage, expectedFixtures);

        SeedLifecycle.PrepareAndStartStage(context, competition, stage, allStages, matches);
        PlayDecisiveMatches(context, competition, matches);
        ApplyAllProgressions(context, stage, fixtures, matches, allStages);
        if (placeViaSlotDraw)
        {
            SeedSlotDraw.PlacePopulationIntoSlotsViaDraw(context, competition, nextStage, nextSlotKeys);
        }

        return matches;
    }

    private static string PrimaryBracketPairKey(Stage stage) =>
        stage.BracketPairs.OrderBy(pair => pair.PairKey, StringComparer.Ordinal).First().PairKey;

    private static void WireFinalPlacementAwardsPreMaterialize(Stage final, IClock clock)
    {
        var pairKey = PrimaryBracketPairKey(final);
        final.ReplacePlacementAwardRules(
            new PlacementAwardRules(
            [
                new PlacementAwardPath(pairKey, ProgressionOutcome.Winner, rank: 1),
                new PlacementAwardPath(pairKey, ProgressionOutcome.Loser, rank: 2)
            ]),
            clock);
        EnsureDecisiveRoundTieFormats(final, clock);
    }

    private static void WireFinalAndBronzePlacementAwardsPreMaterialize(
        Stage final,
        Stage bronze,
        IClock clock)
    {
        WireFinalPlacementAwardsPreMaterialize(final, clock);
        var bronzePairKey = PrimaryBracketPairKey(bronze);
        bronze.ReplacePlacementAwardRules(
            new PlacementAwardRules(
            [
                new PlacementAwardPath(bronzePairKey, ProgressionOutcome.Winner, rank: 3),
                new PlacementAwardPath(bronzePairKey, ProgressionOutcome.Loser, rank: 4)
            ]),
            clock);
        EnsureDecisiveRoundTieFormats(bronze, clock);
    }

    private static void WireFinalPlacementAwards(Stage final, Fixture finalFixture, IClock clock)
    {
        final.ReplacePlacementAwardRules(
            new PlacementAwardRules(
            [
                new PlacementAwardPath(ToSourcePairKey(finalFixture), ProgressionOutcome.Winner, rank: 1),
                new PlacementAwardPath(ToSourcePairKey(finalFixture), ProgressionOutcome.Loser, rank: 2)
            ]),
            clock);
        EnsureDecisiveRoundTieFormats(final, clock);
    }

    private static void WireFinalAndBronzePlacementAwards(
        Stage final,
        Fixture finalFixture,
        Stage bronze,
        Fixture bronzeFixture,
        IClock clock)
    {
        WireFinalPlacementAwards(final, finalFixture, clock);
        bronze.ReplacePlacementAwardRules(
            new PlacementAwardRules(
            [
                new PlacementAwardPath(ToSourcePairKey(bronzeFixture), ProgressionOutcome.Winner, rank: 3),
                new PlacementAwardPath(ToSourcePairKey(bronzeFixture), ProgressionOutcome.Loser, rank: 4)
            ]),
            clock);
        EnsureDecisiveRoundTieFormats(bronze, clock);
    }

    private static Stage CreateKnockoutStage(
        ScenarioContext context,
        Competition competition,
        string stageKey,
        string stageName,
        string roundName,
        IReadOnlyList<string> slotKeys)
    {
        // Topology via TestKit (non-classifying KO). Persist through DevSeed stage port.
        var stage = TestCompetition.For(competition, context.Clock)
            .AddKnockoutStage(stageName, roundName, slotKeys, context.Ids.Stage(stageKey));
        context.Stages.Add(stage);
        return stage;
    }

    private static Stage CreateChampionshipStage(
        ScenarioContext context,
        Competition competition,
        string stageKey,
        string stageName)
    {
        var stage = Stage.Create(
            competition.Id,
            new StageName(stageName),
            competition.Regulation,
            context.Ids.Stage(stageKey),
            context.Clock);
        stage.AddMatchday(1, context.Clock);
        competition.AddStage(stage.Id, context.Clock);
        context.Stages.Add(stage);
        return stage;
    }

    private static string[] PairSlotKeys(string prefix, int pairCount)
    {
        var keys = new string[pairCount * 2];
        for (var i = 0; i < pairCount; i++)
        {
            keys[i * 2] = $"{prefix}-{i + 1}-A";
            keys[(i * 2) + 1] = $"{prefix}-{i + 1}-B";
        }

        return keys;
    }

    private static string[] AdjacentPairKeys(int pairCount)
    {
        if (pairCount <= 0)
        {
            throw new InvalidOperationException("Pair count must be positive for from-slots materialization.");
        }

        var keys = new string[pairCount];
        for (var i = 0; i < pairCount; i++)
        {
            keys[i] = $"P{i + 1}";
        }

        return keys;
    }

    /// <summary>Classic WC R16 matrix (Top2): A1–B2, C1–D2, then B1–A2, and so on.</summary>
    private static readonly string[] WorldCupR16SlotKeys =
    [
        "A1", "B2", "C1", "D2", "E1", "F2", "G1", "H2",
        "B1", "A2", "D1", "C2", "F1", "E2", "H1", "G2"
    ];

    private static Fixture[] AddRoundFixtures(Stage stage, int count, IClock clock) => stage.Rounds.Count == 0
        ? throw new InvalidOperationException($"Stage '{stage.Name.Value}' has no rounds for fixtures.")
        : AddFixturesToRound(stage, stage.Rounds[0].Id, count, clock);

    private static Fixture[] AddFixturesToRound(Stage stage, RoundId roundId, int count, IClock clock)
    {
        if (!stage.HasRound(roundId))
        {
            throw new InvalidOperationException(
                $"Stage '{stage.Name.Value}' does not contain round '{roundId}'.");
        }

        var fixtures = new Fixture[count];
        for (var i = 0; i < count; i++)
        {
            fixtures[i] = AddCupRoundFixture(stage, roundId, clock);
        }

        return fixtures;
    }

    private static Fixture AddCupRoundFixture(Stage stage, RoundId roundId, IClock clock)
    {
        if (stage.BracketPairs.Count == 0)
        {
            return stage.AddFixture(roundId, clock);
        }

        var pair = stage.BracketPairs.FirstOrDefault(p => stage.FindFixtureByBracketPairKey(p.PairKey) is null)
                   ?? throw new InvalidOperationException(
                       $"Stage '{stage.Name.Value}' has no free BracketPair for a new fixture.");
        return stage.AddFixture(roundId, clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
    }

    private static void WireWorldCupQualification(
        DeterministicIdFactory ids,
        Stage groups,
        Stage roundOf16,
        IClock clock) =>
        WireEachGroupQualificationToPopulation(
            ids, groups, roundOf16, positionFrom: 1, positionTo: 2, clock, intentKey: "qual-wc-top2");

    /// <summary>
    /// Euro Qual: EachGroup Top1–2 + AcrossGroups(P=3) ranks 1–4 → R16 population (12 + 4 = 16).
    /// </summary>
    private static void WireEuroQualification(
        DeterministicIdFactory ids,
        Stage groups,
        Stage roundOf16,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(roundOf16);
        ArgumentNullException.ThrowIfNull(clock);

        var groupOrder = groups.Groups
            .OrderBy(group => group.Name, StringComparer.Ordinal)
            .Select(group => group.Id)
            .ToArray();
        if (groupOrder.Length != 6)
        {
            throw new InvalidOperationException(
                $"Euro qualification expects 6 groups, found {groupOrder.Length}.");
        }

        groups.ReplaceQualificationRules(
            QualificationRules.FromIntents(
                [
                    new QualificationIntent(
                        ids.Intent("qual-euro-top2"),
                        order: 1,
                        QualificationIntentSourceKind.EachGroup,
                        positionFrom: 1,
                        positionTo: 2,
                        roundOf16.Id),
                    new QualificationIntent(
                        ids.Intent("qual-euro-best-thirds"),
                        order: 2,
                        QualificationIntentSourceKind.AcrossGroups,
                        positionFrom: 1,
                        positionTo: 4,
                        roundOf16.Id,
                        acrossGroupsPosition: 3)
                ],
                groupOrder),
            clock);
    }

    /// <summary>
    /// Qual authoring: EachGroup positions → destination stage population (Intents SoT). Case 1 / Case 4-style.
    /// </summary>
    private static void WireEachGroupQualificationToPopulation(
        DeterministicIdFactory ids,
        Stage source,
        Stage destination,
        int positionFrom,
        int positionTo,
        IClock clock,
        string intentKey = "qual-each")
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(clock);

        var groupOrder = source.Groups
            .OrderBy(group => group.Name, StringComparer.Ordinal)
            .Select(group => group.Id)
            .ToArray();
        if (groupOrder.Length == 0)
        {
            throw new InvalidOperationException(
                $"Stage '{source.Name.Value}' has no groups for EachGroup qualification.");
        }

        source.ReplaceQualificationRules(
            QualificationRules.FromIntents(
                [
                    new QualificationIntent(
                        ids.Intent(intentKey),
                        order: 1,
                        QualificationIntentSourceKind.EachGroup,
                        positionFrom,
                        positionTo,
                        destination.Id)
                ],
                groupOrder),
            clock);
    }

    /// <summary>
    /// Qual Place → Championship / Swiss Forme (ForForm). Expand → ForForm(DestinationStageId) per path.
    /// </summary>
    private static void WireEachGroupQualificationToForm(
        DeterministicIdFactory ids,
        Stage source,
        Stage destination,
        int positionFrom,
        int positionTo,
        IClock clock,
        string intentKey = "qual-form")
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(clock);

        var groupOrder = source.Groups
            .OrderBy(group => group.Name, StringComparer.Ordinal)
            .Select(group => group.Id)
            .ToArray();
        if (groupOrder.Length == 0)
        {
            throw new InvalidOperationException(
                $"Stage '{source.Name.Value}' has no groups for Form Place qualification.");
        }

        source.ReplaceQualificationRules(
            QualificationRules.FromIntents(
                [
                    new QualificationIntent(
                        ids.Intent(intentKey),
                        order: 1,
                        QualificationIntentSourceKind.EachGroup,
                        positionFrom,
                        positionTo,
                        destination.Id,
                        destinationForm: true)
                ],
                groupOrder),
            clock);
    }

    /// <summary>
    /// Qual Auto Place: EachGroup positions → destination Places (N→N zip via DestinationSlotKeys).
    /// Slot keys ordered by group name then position (matches Expand order).
    /// </summary>
    private static void WireEachGroupQualificationToSlots(
        DeterministicIdFactory ids,
        Stage source,
        Stage destination,
        int positionFrom,
        int positionTo,
        string[] slotKeys,
        IClock clock,
        string intentKeyPrefix = "qual-place")
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(slotKeys);
        ArgumentNullException.ThrowIfNull(clock);

        var groups = source.Groups
            .OrderBy(group => group.Name, StringComparer.Ordinal)
            .ToArray();
        if (groups.Length == 0)
        {
            throw new InvalidOperationException(
                $"Stage '{source.Name.Value}' has no groups for Auto Place qualification.");
        }

        var expected = groups.Length * (positionTo - positionFrom + 1);
        if (slotKeys.Length != expected)
        {
            throw new InvalidOperationException(
                $"Expected {expected} slot keys for Auto Place wiring, found {slotKeys.Length}.");
        }

        source.ReplaceQualificationRules(
            QualificationRules.FromIntents(
                [
                    new QualificationIntent(
                        ids.Intent(intentKeyPrefix),
                        order: 1,
                        QualificationIntentSourceKind.EachGroup,
                        positionFrom,
                        positionTo,
                        destination.Id,
                        destinationSlotKeys: slotKeys)
                ],
                [.. groups.Select(group => group.Id)]),
            clock);
    }

    /// <summary>
    /// Case 7 authoring: Top1 EachGroup → Auto Place (N→N); Top2 EachGroup → Population (Draw fills rest).
    /// </summary>
    private static void WireHybridQualificationTop1PlaceTop2Population(
        DeterministicIdFactory ids,
        Stage source,
        Stage destination,
        string[] autoSlotKeys,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(autoSlotKeys);
        ArgumentNullException.ThrowIfNull(clock);

        var groups = source.Groups
            .OrderBy(group => group.Name, StringComparer.Ordinal)
            .ToArray();
        if (groups.Length == 0)
        {
            throw new InvalidOperationException(
                $"Stage '{source.Name.Value}' has no groups for hybrid qualification.");
        }

        if (autoSlotKeys.Length != groups.Length)
        {
            throw new InvalidOperationException(
                $"Hybrid Auto Place requires one slot per group ({groups.Length}), found {autoSlotKeys.Length}.");
        }

        source.ReplaceQualificationRules(
            QualificationRules.FromIntents(
                [
                    new QualificationIntent(
                        ids.Intent("qual-hybrid-p1-place"),
                        order: 1,
                        QualificationIntentSourceKind.EachGroup,
                        positionFrom: 1,
                        positionTo: 1,
                        destination.Id,
                        destinationSlotKeys: autoSlotKeys),
                    new QualificationIntent(
                        ids.Intent("qual-hybrid-p2-pop"),
                        order: 2,
                        QualificationIntentSourceKind.EachGroup,
                        positionFrom: 2,
                        positionTo: 2,
                        destination.Id)
                ],
                [.. groups.Select(group => group.Id)]),
            clock);
    }

    /// <summary>
    /// Winner→Population authoring while the source stage is still Draft (before cup materialize).
    /// </summary>
    private static void WireWinnerProgressionToPopulationPreMaterialize(
        DeterministicIdFactory ids,
        Stage source,
        Stage destination,
        IClock clock,
        string intentKey = "prog-winner")
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(clock);

        var round = source.Rounds[0];
        source.ReplaceProgressionRules(
            ProgressionRules.FromIntents(
                [
                    new ProgressionIntent(
                        ids.Intent(intentKey),
                        order: 1,
                        round.Id,
                        ProgressionOutcome.Winner,
                        destination.Id)
                ],
                source.Rounds,
                source.BracketPairs),
            clock,
            [source, destination]);
        EnsureDecisiveRoundTieFormats(source, clock);
    }

    /// <summary>
    /// Prog Auto Place authoring while the source stage is still Draft (before cup materialize).
    /// </summary>
    private static void WireWinnerProgressionToSlotsPreMaterialize(
        DeterministicIdFactory ids,
        Stage source,
        Stage destination,
        string[] slotKeys,
        IClock clock,
        string intentKey = "prog-winner")
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(slotKeys);
        ArgumentNullException.ThrowIfNull(clock);

        if (slotKeys.Length == 0)
        {
            throw new InvalidOperationException("Prog Auto Place requires at least one destination slot key.");
        }

        var round = source.Rounds[0];
        source.ReplaceProgressionRules(
            ProgressionRules.FromIntents(
                [
                    new ProgressionIntent(
                        ids.Intent(intentKey),
                        order: 1,
                        round.Id,
                        ProgressionOutcome.Winner,
                        destination.Id,
                        slotKeys)
                ],
                source.Rounds,
                source.BracketPairs),
            clock,
            [source, destination]);
        EnsureDecisiveRoundTieFormats(source, clock);
    }

    /// <summary>
    /// Prog Auto Place: Winner of each fixture → destination Place (dual-write on Apply).
    /// Authoring SoT = one intent with N DestinationSlotKeys (fixture order ↔ keys).
    /// </summary>
    private static void WireWinnerProgressionToSlots(
        DeterministicIdFactory ids,
        Stage source,
        Stage destination,
        Fixture[] fixtures,
        string[] slotKeys,
        IClock clock,
        string intentKey = "prog-place")
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(fixtures);
        ArgumentNullException.ThrowIfNull(slotKeys);
        ArgumentNullException.ThrowIfNull(clock);

        if (fixtures.Length != slotKeys.Length)
        {
            throw new InvalidOperationException(
                $"Prog Auto Place requires fixture count ({fixtures.Length}) to match slot count ({slotKeys.Length}).");
        }

        if (fixtures.Length == 0)
        {
            throw new InvalidOperationException("Prog Auto Place requires at least one fixture.");
        }

        var round = source.Rounds.FirstOrDefault(candidate =>
            fixtures.All(fixture => candidate.Fixtures.Any(rf => rf.Id.Equals(fixture.Id))));
        if (round is null || round.Fixtures.Count != fixtures.Length)
        {
            throw new InvalidOperationException(
                "Prog Auto Place fixtures must be exactly the fixtures of one source round.");
        }

        // Align slot keys to Expand fixture order (round storage), not caller array order.
        var keyByFixture = fixtures
            .Zip(slotKeys, (fixture, key) => (fixture.Id, key))
            .ToDictionary(pair => pair.Id, pair => pair.key);
        var orderedKeys = round.Fixtures.Select(fixture => keyByFixture[fixture.Id]).ToArray();

        source.ReplaceProgressionRules(
            ProgressionRules.FromIntents(
                [
                    new ProgressionIntent(
                        ids.Intent(intentKey),
                        order: 1,
                        round.Id,
                        ProgressionOutcome.Winner,
                        destination.Id,
                        orderedKeys)
                ],
                source.Rounds,
                source.BracketPairs),
            clock,
            [source, destination]);
        EnsureDecisiveRoundTieFormats(source, clock);
    }

    /// <summary>
    /// SF→Final/Bronze Auto Place authoring while the semi stage is still Draft (before cup materialize).
    /// </summary>
    private static void WireSemiToFinalAndBronzeAutoPlacePreMaterialize(
        Stage semi,
        Stage final,
        Stage bronze,
        string[] finalSlotKeys,
        string[] bronzeSlotKeys,
        IClock clock)
    {
        if (finalSlotKeys.Length != 2 || bronzeSlotKeys.Length != 2)
        {
            throw new InvalidOperationException(
                "Final and Bronze Auto Place each require exactly 2 slot keys.");
        }

        var pairKeys = semi.BracketPairs
            .OrderBy(pair => pair.PairKey, StringComparer.Ordinal)
            .Select(pair => pair.PairKey)
            .Take(2)
            .ToArray();
        if (pairKeys.Length != 2)
        {
            throw new InvalidOperationException(
                $"Expected 2 semi bracket pairs for Final+Bronze Auto Place, found {pairKeys.Length}.");
        }

        var paths = new ProgressionPath[]
        {
            new(pairKeys[0], ProgressionOutcome.Winner, ProgressionDestination.ForSlot(final.Id, finalSlotKeys[0])),
            new(pairKeys[1], ProgressionOutcome.Winner, ProgressionDestination.ForSlot(final.Id, finalSlotKeys[1])),
            new(pairKeys[0], ProgressionOutcome.Loser, ProgressionDestination.ForSlot(bronze.Id, bronzeSlotKeys[0])),
            new(pairKeys[1], ProgressionOutcome.Loser, ProgressionDestination.ForSlot(bronze.Id, bronzeSlotKeys[1]))
        };
        semi.ReplaceProgressionRules(new ProgressionRules(paths), clock, [semi, final, bronze]);
        EnsureDecisiveRoundTieFormats(semi, clock);
    }

    /// <summary>
    /// Prog Auto Place: SF Winner/Loser → Final/Bronze Places (dual-write on Apply). WhoFeeds = Prog.
    /// </summary>
    private static void WireSemiToFinalAndBronzeAutoPlace(
        Stage semi,
        Stage final,
        Stage bronze,
        Fixture[] sfFixtures,
        string[] finalSlotKeys,
        string[] bronzeSlotKeys,
        IClock clock)
    {
        if (sfFixtures.Length != 2)
        {
            throw new InvalidOperationException(
                $"Expected 2 SF fixtures for Final+Bronze Auto Place, found {sfFixtures.Length}.");
        }

        if (finalSlotKeys.Length != 2 || bronzeSlotKeys.Length != 2)
        {
            throw new InvalidOperationException(
                "Final and Bronze Auto Place each require exactly 2 slot keys.");
        }

        var paths = new ProgressionPath[]
        {
            new(ToSourcePairKey(sfFixtures[0]), ProgressionOutcome.Winner, ProgressionDestination.ForSlot(final.Id, finalSlotKeys[0])),
            new(ToSourcePairKey(sfFixtures[1]), ProgressionOutcome.Winner, ProgressionDestination.ForSlot(final.Id, finalSlotKeys[1])),
            new(ToSourcePairKey(sfFixtures[0]), ProgressionOutcome.Loser, ProgressionDestination.ForSlot(bronze.Id, bronzeSlotKeys[0])),
            new(ToSourcePairKey(sfFixtures[1]), ProgressionOutcome.Loser, ProgressionDestination.ForSlot(bronze.Id, bronzeSlotKeys[1]))
        };
        semi.ReplaceProgressionRules(new ProgressionRules(paths), clock, [semi, final, bronze]);
        EnsureDecisiveRoundTieFormats(semi, clock);
    }

    /// <summary>
    /// Cup: structural Path identity is Fixture.BracketPairKey (PairKey).
    /// </summary>
    private static string ToSourcePairKey(Fixture fixture) =>
        !string.IsNullOrWhiteSpace(fixture.BracketPairKey)
            ? fixture.BracketPairKey
            : throw new InvalidOperationException(
                $"Fixture '{fixture.Id}' has no BracketPairKey; cannot author Progression Path.");

    /// <summary>
    /// Ensures every round can always decide a draw (TAB) when Progression / Placement makes the confrontation necessary.
    /// Preserves legs / aggregate / away goals / ET when already authored.
    /// </summary>
    private static void EnsureDecisiveRoundTieFormats(Stage stage, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);

        foreach (var round in stage.Rounds)
        {
            var current = Stage.ResolveEffectiveTieFormat(round, stage.Regulation);
            if (current.CanAlwaysDecideDraw())
            {
                continue;
            }

            var decisive = new TieFormat(
                current.NumberOfLegs,
                current.AggregateScoring,
                current.AwayGoalsRule is null ? null : new AwayGoalsRule(),
                current.ExtraTimeRule is null ? null : new ExtraTimeRule(),
                new PenaltyShootoutRule());
            stage.ReplaceRoundTieFormat(round.Id, decisive, clock);
        }
    }

    private static Fixture[] OrderedFixtures(Stage stage, int expectedCount)
    {
        var fixtures = stage.Rounds[0].Fixtures
            .OrderBy(fixture => fixture.Id.Value)
            .Take(expectedCount)
            .ToArray();
        return fixtures.Length != expectedCount
            ? throw new InvalidOperationException(
                $"Expected {expectedCount} fixtures on stage '{stage.Name.Value}', found {fixtures.Length}.")
            : fixtures;
    }

    private static void ApplyAllProgressions(
        ScenarioContext context,
        Stage source,
        IReadOnlyList<Fixture> fixtures,
        IReadOnlyList<Match> matches,
        IReadOnlyList<Stage> competitionStages)
    {
        foreach (var fixture in fixtures)
        {
            var legMatches = matches
                .Where(match => fixture.MatchIds.Contains(match.Id))
                .ToArray();
            ApplyProgressionOutcome.Execute(
                source,
                fixture.Id,
                legMatches,
                competitionStages,
                context.Clock);
        }
    }

    /// <summary>
    /// Seeds Structure Materialize UI recette competitions (see <c>structure-materialize-recette</c> scenario).
    /// </summary>
    public static async Task BuildStructureMaterializeRecetteAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        await BuildRecetteGroupsG1Async(context, cancellationToken).ConfigureAwait(false);
        await BuildRecetteGroupsG2Async(context, cancellationToken).ConfigureAwait(false);
        await BuildRecetteGroupsG3Async(context, cancellationToken).ConfigureAwait(false);
        await BuildRecetteCupC1Async(context, cancellationToken).ConfigureAwait(false);
        await BuildRecetteCupC2Async(context, cancellationToken).ConfigureAwait(false);
        await BuildRecetteCupC3Async(context, cancellationToken).ConfigureAwait(false);
        await BuildRecetteGroupsR1Async(context, cancellationToken).ConfigureAwait(false);
        await BuildRecetteGroupsR2Async(context, cancellationToken).ConfigureAwait(false);
        await BuildRecetteGroupsR3Async(context, cancellationToken).ConfigureAwait(false);
    }

    private static async Task BuildRecetteGroupsG1Async(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var (competition, stage, _) = await CreateRecetteGroups2X3Async(
                context,
                "RECETTE G1 — Groups 0/6 actionable",
                "recette-g1",
                cancellationToken)
            .ConfigureAwait(false);
        SeedLifecycle.PrepareOnly(context, competition, stage, [stage]);
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task BuildRecetteGroupsG2Async(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var (competition, stage, _) = await CreateRecetteGroups2X3Async(
                context,
                "RECETTE G2 — Groups 3/6 actionable",
                "recette-g2",
                cancellationToken)
            .ConfigureAwait(false);
        _ = SeedMaterialization.MaterializeGroupsMatchesUpTo(
            context,
            competition,
            stage,
            maxMatches: 3,
            matchIdentityScope: "recette-g2");
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task BuildRecetteGroupsG3Async(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var (competition, stage, _) = await CreateRecetteGroups2X3Async(
                context,
                "RECETTE G3 — Groups 6/6 terminal",
                "recette-g3",
                cancellationToken)
            .ConfigureAwait(false);
        _ = SeedMaterialization.MaterializeGroupsMatches(
            context,
            competition,
            stage,
            matchIdentityScope: "recette-g3");
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task BuildRecetteCupC1Async(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var (competition, stage, entries) = await CreateRecetteCup8Async(
                context,
                "RECETTE C1 — Cup 0/1 actionable",
                "recette-c1",
                cancellationToken)
            .ConfigureAwait(false);
        PlaceRecetteCupBracketPairsViaSlotDraw(context, stage, entries, pairCount: 1);
        _ = competition;
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task BuildRecetteCupC2Async(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var (competition, stage, entries) = await CreateRecetteCup8Async(
                context,
                "RECETTE C2 — Cup 1/2 partial",
                "recette-c2",
                cancellationToken)
            .ConfigureAwait(false);
        var firstPairKey = PlaceRecetteCupBracketPairsViaSlotDraw(
            context,
            stage,
            entries,
            pairCount: 2)[0];
        _ = SeedMaterialization.MaterializeFromSlots(
            context,
            competition,
            stage,
            [firstPairKey],
            [stage],
            domainPrepareForPartialSlotDrawRecette: true);
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task BuildRecetteCupC3Async(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var (competition, stage, entries) = await CreateRecetteCup8Async(
                context,
                "RECETTE C3 — Cup 4/4 terminal",
                "recette-c3",
                cancellationToken)
            .ConfigureAwait(false);
        AssignRootComposition(stage, entries, context.Clock);
        _ = SeedSlotDraw.ApplyCupSlotDrawAndMaterialize(context, competition, stage);
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task BuildRecetteGroupsR1Async(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var (competition, stage, _) = await CreateRecetteGroups2X3Async(
                context,
                "RECETTE R1 — Running 3/6 frozen",
                "recette-r1",
                cancellationToken)
            .ConfigureAwait(false);
        _ = SeedMaterialization.MaterializeGroupsMatchesUpTo(
            context,
            competition,
            stage,
            maxMatches: 3,
            matchIdentityScope: "recette-r1");
        SeedLifecycle.PrepareAndStart(context, competition, stage, [stage], []);
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task BuildRecetteGroupsR2Async(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var (competition, stage, _) = await CreateRecetteGroups2X3Async(
                context,
                "RECETTE R2 — Running 0/6 blocked",
                "recette-r2",
                cancellationToken)
            .ConfigureAwait(false);
        SeedLifecycle.PrepareAndStart(context, competition, stage, [stage], []);
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task BuildRecetteGroupsR3Async(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var (competition, stage, _) = await CreateRecetteGroups2X3Async(
                context,
                "RECETTE R3 — Running 6/6 terminal",
                "recette-r3",
                cancellationToken)
            .ConfigureAwait(false);
        _ = SeedMaterialization.MaterializeGroupsMatches(
            context,
            competition,
            stage,
            matchIdentityScope: "recette-r3");
        SeedLifecycle.PrepareAndStart(context, competition, stage, [stage], []);
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Competition Competition, Stage Stage, IReadOnlyList<CompetitionEntry> Entries)>
        CreateRecetteGroups2X3Async(
            ScenarioContext context,
            string displayName,
            string identityScope,
            CancellationToken cancellationToken)
    {
        var recipe = new CompetitionRecipe
        {
            DisplayName = displayName,
            Format = RecipeFormat.Groups,
            TeamCount = 6,
            GroupCount = 2,
            PlacesPerGroup = 3,
            StageName = "Groupes",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(
                context,
                recipe,
                cancellationToken,
                competitionLocalKey: identityScope)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(
                context,
                competition,
                recipe,
                identityScope: identityScope,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var stage = ConfigurePrimaryStage(
            context,
            competition,
            recipe,
            stageLocalKey: $"{identityScope}-stage");
        AssignRootComposition(stage, entries, context.Clock);
        SeedMaterialization.AssignGroupsRoundRobin(stage, entries);
        return (competition, stage, entries);
    }

    private static async Task<(Competition Competition, Stage Stage, IReadOnlyList<CompetitionEntry> Entries)>
        CreateRecetteCup8Async(
            ScenarioContext context,
            string displayName,
            string identityScope,
            CancellationToken cancellationToken)
    {
        var recipe = new CompetitionRecipe
        {
            DisplayName = displayName,
            Format = RecipeFormat.Cup,
            TeamCount = 8,
            BracketSize = 8,
            StageName = "Coupe",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(
                context,
                recipe,
                cancellationToken,
                competitionLocalKey: identityScope)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(
                context,
                competition,
                recipe,
                identityScope: identityScope,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var stage = ConfigurePrimaryStage(
            context,
            competition,
            recipe,
            stageLocalKey: $"{identityScope}-stage");
        AssignRootComposition(stage, entries, context.Clock);
        SeedSlotDraw.EngageRandomDrawRules(stage, context.Clock);
        EnsureRecetteCupTieFormat(stage, context.Clock);
        return (competition, stage, entries);
    }

    private static void EnsureRecetteCupTieFormat(Stage stage, IClock clock)
    {
        var tie = new TieFormat(TieFormat.SingleLeg, aggregateScoring: false);
        stage.ReplaceDefaultTieFormat(tie, clock);
        if (stage.Rounds.Count > 0)
        {
            stage.ReplaceRoundTieFormat(stage.Rounds[0].Id, tie, clock);
        }
    }

    /// <summary>
    /// Fills the first <paramref name="pairCount"/> bracket pairs via a published slot draw (recette QA story).
    /// </summary>
    private static IReadOnlyList<string> PlaceRecetteCupBracketPairsViaSlotDraw(
        ScenarioContext context,
        Stage stage,
        IReadOnlyList<CompetitionEntry> entries,
        int pairCount)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(entries);

        var pairs = stage.BracketPairs
            .OrderBy(item => item.PairKey, StringComparer.Ordinal)
            .Take(pairCount)
            .ToArray();
        if (pairs.Length != pairCount)
        {
            throw new InvalidOperationException(
                $"Recette cup stage '{stage.Name.Value}' expected at least {pairCount} bracket pairs (got {pairs.Length}).");
        }

        var slotKeys = pairs
            .SelectMany(pair => new[] { pair.SlotAKey, pair.SlotBKey })
            .ToArray();
        var pool = entries
            .Take(slotKeys.Length)
            .Select(entry => entry.Id)
            .ToArray();
        if (pool.Length != slotKeys.Length)
        {
            throw new InvalidOperationException(
                $"Recette cup placement requires {slotKeys.Length} composition entries (got {pool.Length}).");
        }

        SeedSlotDraw.RecordAndApplySlotDraw(context, stage, pool, slotKeys);
        return [.. pairs.Select(pair => pair.PairKey)];
    }

    /// <summary>
    /// Seeds suspended-phase production UI recette competitions (<c>ctrl-o3-mat-recette</c>).
    /// </summary>
    public static async Task BuildCtrlO3MatRecetteAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        await BuildCtrlO3MatS1GroupsCompAndStageSuspendedAsync(context, cancellationToken)
            .ConfigureAwait(false);
        await BuildCtrlO3MatS2GroupsStageOnlySuspendedAsync(context, cancellationToken)
            .ConfigureAwait(false);
        await BuildCtrlO3MatS3ChampStageSuspendedAsync(context, cancellationToken)
            .ConfigureAwait(false);
        await BuildCtrlO3MatS4SwissSuspendedAsync(context, cancellationToken)
            .ConfigureAwait(false);
        await BuildCtrlO3MatS5CupReadyEmptyPlacementAsync(context, cancellationToken)
            .ConfigureAwait(false);
        await BuildCtrlO3MatS6CupReadyPartialPlacementAsync(context, cancellationToken)
            .ConfigureAwait(false);
        await BuildCtrlO3MatS7CupReadyPopulationShortfallAsync(context, cancellationToken)
            .ConfigureAwait(false);
        await BuildCtrlO3MatS8CupSuspendedCompleteEntryAsync(context, cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task BuildCtrlO3MatS1GroupsCompAndStageSuspendedAsync(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var (competition, stage) = await CreateCtrlO3MatGroupsPartialRunningAsync(
                context,
                "CTRL-O3-MAT S1 — Groups suspendu (comp+phase)",
                "ctrl-o3-s1",
                cancellationToken)
            .ConfigureAwait(false);
        stage.Suspend(context.Clock);
        competition.Suspend(context.Clock);
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task BuildCtrlO3MatS2GroupsStageOnlySuspendedAsync(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var (competition, stage) = await CreateCtrlO3MatGroupsPartialRunningAsync(
                context,
                "CTRL-O3-MAT S2 — Groups phase suspendue (comp Running)",
                "ctrl-o3-s2",
                cancellationToken)
            .ConfigureAwait(false);
        _ = competition;
        stage.Suspend(context.Clock);
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Competition Competition, Stage Stage)> CreateCtrlO3MatGroupsPartialRunningAsync(
        ScenarioContext context,
        string displayName,
        string identityScope,
        CancellationToken cancellationToken)
    {
        var (competition, stage, _) = await CreateRecetteGroups2X3Async(
                context,
                displayName,
                identityScope,
                cancellationToken)
            .ConfigureAwait(false);
        _ = SeedMaterialization.MaterializeGroupsMatchesUpTo(
            context,
            competition,
            stage,
            maxMatches: 3,
            matchIdentityScope: identityScope);
        SeedLifecycle.PrepareAndStart(context, competition, stage, [stage], []);
        return (competition, stage);
    }

    private static async Task BuildCtrlO3MatS3ChampStageSuspendedAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        var (competition, groups, champ) = await SeedQualFormSixTeamDraftGraphAsync(
                context,
                cancellationToken,
                competitionLocalKey: "ctrl-o3-s3",
                groupsStageLocalKey: "ctrl-o3-s3-groups",
                champStageLocalKey: "ctrl-o3-s3-champ")
            .ConfigureAwait(false);
        competition.Rename(new CompetitionName("CTRL-O3-MAT S3 — Championnat suspendu"), context.Clock);

        await FinishGroupsAndApplyQualFormAsync(context, competition, groups, champ)
            .ConfigureAwait(false);

        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            competition, champ, [groups, champ], context.Clock);
        var materialized = MaterializeMatches.Execute(
            competition,
            champ,
            [],
            context.Clock,
            [groups, champ]);
        foreach (var match in materialized.CreatedMatches)
        {
            context.Matches.Add(match);
        }

        PrepareCompetition.Execute(competition, context.Clock);
        StartStage.ExecuteForLoadedMatches(champ, context.Clock, materialized.CreatedMatches);
        StartCompetition.Execute(competition, context.Clock);
        champ.Suspend(context.Clock);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task BuildCtrlO3MatS4SwissSuspendedAsync(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var recipe = new CompetitionRecipe
        {
            DisplayName = "CTRL-O3-MAT S4 — Swiss suspendu",
            Format = RecipeFormat.Swiss,
            TeamCount = 8,
            SwissRoundCount = 3,
            StageName = "Swiss"
        };

        var competition = await CreateCompetitionFromRecipeAsync(
                context,
                recipe,
                cancellationToken,
                competitionLocalKey: "ctrl-o3-s4")
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(
                context,
                competition,
                recipe,
                identityScope: "ctrl-o3-s4",
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var stage = ConfigurePrimaryStage(
            context,
            competition,
            recipe,
            stageLocalKey: "ctrl-o3-s4-stage");
        AssignRootComposition(stage, entries, context.Clock);
        SeedLifecycle.ApplyStructuredLifecycleSwiss(
            context,
            competition,
            stage,
            StructuredSeedLifecycle.Suspended);
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Ready cup, full composition, no bracket occupancy (0 / N) — Δ-O3-1 placement gauge (not started).
    /// </summary>
    private static async Task BuildCtrlO3MatS5CupReadyEmptyPlacementAsync(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var (competition, stage, _) = await CreateRecetteCup8Async(
                context,
                "CTRL-O3-MAT S5 — Cup Ready places vides (comp Ready)",
                "ctrl-o3-s5",
                cancellationToken)
            .ConfigureAwait(false);
        SeedLifecycle.PrepareOnly(context, competition, stage, [stage]);
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Ready cup, partial bracket occupancy (2 / 8) via slot draw — not started.
    /// </summary>
    private static async Task BuildCtrlO3MatS6CupReadyPartialPlacementAsync(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var (competition, stage, entries) = await CreateRecetteCup8Async(
                context,
                "CTRL-O3-MAT S6 — Cup Ready places partielles (comp Ready)",
                "ctrl-o3-s6",
                cancellationToken)
            .ConfigureAwait(false);
        _ = PlaceRecetteCupBracketPairsViaSlotDraw(context, stage, entries, pairCount: 1);
        SeedLifecycle.PrepareOnly(context, competition, stage, [stage]);
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Ready cup, population shortfall on entries rail (5 / 8) — not started.
    /// </summary>
    private static async Task BuildCtrlO3MatS7CupReadyPopulationShortfallAsync(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var (competition, stage, entries) = await CreateRecetteCup8Async(
                context,
                "CTRL-O3-MAT S7 — Cup Ready déficit population (comp Ready)",
                "ctrl-o3-s7",
                cancellationToken)
            .ConfigureAwait(false);
        AssignRootComposition(stage, entries, context.Clock, take: 5);
        SeedLifecycle.PrepareOnly(context, competition, stage, [stage]);
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Suspended cup after lawful start: entry round fully placed and entry matches materialized with both teams.
    /// </summary>
    private static async Task BuildCtrlO3MatS8CupSuspendedCompleteEntryAsync(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var (competition, stage, _) = await CreateRecetteCup8Async(
                context,
                "CTRL-O3-MAT S8 — Cup suspendu entrée complète (comp Running)",
                "ctrl-o3-s8",
                cancellationToken)
            .ConfigureAwait(false);
        var matches = SeedSlotDraw.ApplyCupSlotDrawAndMaterialize(context, competition, stage);
        SeedLifecycle.PrepareAndStart(context, competition, stage, [stage], matches);
        stage.Suspend(context.Clock);
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Finished league match, qualification applied into a cup slot — resolution occupants start current.
    /// </summary>
    public static async Task BuildResolutionFreshnessQualSlotAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        await SeedResolutionFreshnessQualSlotAsync(
                context,
                "RECETTE T3 — Qual slot fraîcheur",
                "freshness-qual",
                cancellationToken)
            .ConfigureAwait(false);
        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await SeedResolutionFreshnessQualSlotAsync(
                context,
                "RECETTE T3 — Score upstream fraîcheur",
                "freshness-score",
                cancellationToken)
            .ConfigureAwait(false);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task SeedResolutionFreshnessQualSlotAsync(
        ScenarioContext context,
        string competitionName,
        string competitionLocalKey,
        CancellationToken cancellationToken)
    {
        var competition = await CreateCompetitionAsync(
                context,
                competitionName,
                competitionLocalKey: competitionLocalKey,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var home = competition.AddEntry(TeamId.New(), "Alpha", context.Clock);
        var away = competition.AddEntry(TeamId.New(), "Beta", context.Clock);

        var league = Stage.Create(
            competition.Id,
            new StageName("League"),
            RegulationPacks.Standard(),
            context.Clock);
        league.AddMatchday(1, context.Clock);
        competition.AddStage(league.Id, context.Clock);

        var terminal = Stage.Create(
            competition.Id,
            new StageName("Terminal"),
            RegulationPacks.Standard(),
            context.Clock);
        terminal.AddSlot("Champ");
        competition.AddStage(terminal.Id, context.Clock);

        var match = Match.Create(competition.Id, league.Id, home.Id, away.Id, context.Clock);
        match.Start(context.Clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), context.Clock);

        var standing = CalculateStanding.Execute(
            [home.Id, away.Id],
            [match],
            league.Regulation.StandingRules!);

        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    QualificationDestination.ForSlot(terminal.Id, "Champ"))
            ]),
            context.Clock);

        ApplyQualification.Execute(league, standing, [league, terminal], context.Clock);

        SeedLifecycle.PrepareAndStart(context, competition, league, [league, terminal], []);

        context.Stages.Add(league);
        context.Stages.Add(terminal);
        context.Matches.Add(match);
    }
}
