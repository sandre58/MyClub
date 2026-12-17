// -----------------------------------------------------------------------
// <copyright file="PlayUpDevelopmentServiceCollectionExtensions.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Development.Datasets;
using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Scenarios;
using MyClub.PlayUp.Development.Templates;

namespace MyClub.PlayUp.Development.Runtime;

/// <summary>
/// DI registration for Development Workspace catalogs and runners.
/// </summary>
public static class PlayUpDevelopmentServiceCollectionExtensions
{
    /// <summary>
    /// Registers datasets, scenarios, templates, catalogs, and runners.
    /// Requires <see cref="IWorkspaceStore"/> and Application ports already registered.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="options">Workspace options.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddPlayUpDevelopmentWorkspace(
        this IServiceCollection services,
        DevelopmentWorkspaceOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);

        services.AddSingleton(options);
        services.AddSingleton(_ => DatasetCatalog.LoadFromAssembly(typeof(DatasetCatalog).Assembly));
        services.AddScoped<SeedLogoImporter>();
        services.TryAddScoped<IMediaReferenceChecker, SeedMediaReferenceChecker>();

        services.AddSingleton<IScenario, EmptyWorkspaceScenario>();
        services.AddSingleton<IScenario, DraftEmptyScenario>();
        services.AddSingleton<IScenario, RegistrationOpenScenario>();
        services.AddSingleton<IScenario, RegistrationWithdrawnScenario>();
        services.AddSingleton<IScenario, ChampionshipScenario>();
        services.AddSingleton<IScenario, ChampionshipReadyScenario>();
        services.AddSingleton<IScenario, ChampionshipArchivedScenario>();
        services.AddSingleton<IScenario, ChampionshipStructureDraftScenario>();
        services.AddSingleton<IScenario, StructureGraphInvalidScenario>();
        services.AddSingleton<IScenario, InvariantsFeedMissingScenario>();
        services.AddSingleton<IScenario, InvariantsExecUndecidableScenario>();
        services.AddSingleton<IScenario, InvariantsFlowCycleScenario>();
        services.AddSingleton<IScenario, InvariantsFlowRoutingScenario>();
        services.AddSingleton<IScenario, InvariantsNumOverCapacityScenario>();
        services.AddSingleton<IScenario, InvariantsNumOverExtractionScenario>();
        services.AddSingleton<IScenario, InvariantsResultUnreachableScenario>();
        services.AddSingleton<IScenario, GroupsScenario>();
        services.AddSingleton<IScenario, GroupsSuspendedScenario>();
        services.AddSingleton<IScenario, GroupsDrawPendingScenario>();
        services.AddSingleton<IScenario, GroupsManualPlacementScenario>();
        services.AddSingleton<IScenario, GroupsToKoMidScenario>();
        services.AddSingleton<IScenario, QualAutoPlaceMidScenario>();
        services.AddSingleton<IScenario, QualHybridAutoDrawMidScenario>();
        services.AddSingleton<IScenario, ProgAutoPlaceMidScenario>();
        services.AddSingleton<IScenario, FluxQualifDraftScenario>();
        services.AddSingleton<IScenario, FluxQualFormDraftScenario>();
        services.AddSingleton<IScenario, FluxProgGroupDraftScenario>();
        services.AddSingleton<IScenario, FluxProgPlacementDraftScenario>();
        services.AddSingleton<IScenario, FluxEmptyRelationsDraftScenario>();
        services.AddSingleton<IScenario, FluxFullGraphDraftScenario>();
        services.AddSingleton<IScenario, QualFormToChampMidScenario>();
        services.AddSingleton<IScenario, QualFormChampReadyPartialScenario>();
        services.AddSingleton<IScenario, QualFormChampReadyFullScenario>();
        services.AddSingleton<IScenario, QualFormChampRunningScenario>();
        services.AddSingleton<IScenario, RegulationDemoScenario>();
        services.AddSingleton<IScenario, RegulationTieHomogeneousScenario>();
        services.AddSingleton<IScenario, ConfrontationMultiRoundScenario>();
        services.AddSingleton<IScenario, CupScenario>();
        services.AddSingleton<IScenario, CupDrawPendingScenario>();
        services.AddSingleton<IScenario, CupCompositionPartialScenario>();
        services.AddSingleton<IScenario, CupCompositionCompleteScenario>();
        services.AddSingleton<IScenario, CupQfSfScenario>();
        services.AddSingleton<IScenario, CupSfRunningScenario>();
        services.AddSingleton<IScenario, CtrlO3MatRecetteScenario>();
        services.AddSingleton<IScenario, StructureMaterializeRecetteScenario>();
        services.AddSingleton<IScenario, Swiss8X3Scenario>();
        services.AddSingleton<IScenario, SwissReadyScenario>();
        services.AddSingleton<IScenario, SwissDraftEmptyScenario>();
        services.AddSingleton<IScenario, SwissReadyOddSevenScenario>();
        services.AddSingleton<IScenario, SwissReadyManualPartialScenario>();
        services.AddSingleton<IScenario, SwissReadyCasesFullNoMatchesScenario>();
        services.AddSingleton<IScenario, SwissReadyPartialMatchesScenario>();
        services.AddSingleton<IScenario, SwissReadyRoundOneCompleteScenario>();
        services.AddSingleton<IScenario, SwissRunningRoundOneUnplayedScenario>();
        services.AddSingleton<IScenario, SwissRunningRoundOneCompleteScenario>();
        services.AddSingleton<IScenario, SwissSuspendedScenario>();
        services.AddSingleton<IScenario, RandomScenario>();
        services.AddSingleton<IScenario, ResolutionFreshnessQualSlotScenario>();
        services.AddSingleton<IScenario, ResolutionVisualRecetteScenario>();
        services.AddSingleton<IScenario, DeferredParticipantsRecetteScenario>();
        services.AddSingleton<IScenario, CascadeReplaceRecetteScenario>();
        services.AddSingleton<IScenario, FreshnessActionsRecetteScenario>();

        // Pipeline-first prototype (UseCaseExecutor only) — see Pipeline/CompetitionSeed.
        services.AddSingleton<IScenario, PipelineChampionshipScenario>();
        services.AddSingleton<IScenario, PipelineGroupsScenario>();
        services.AddSingleton(static sp => new ScenarioCatalog(sp.GetServices<IScenario>()));

        // Templates = inspired competitions only (datasets / capacity demos). Situations → IScenario.
        services.AddSingleton<ICompetitionTemplate, Ligue1Template>();
        services.AddSingleton<ICompetitionTemplate, ChampionsLeagueTemplate>();
        services.AddSingleton<ICompetitionTemplate, WorldCupTemplate>();
        services.AddSingleton<ICompetitionTemplate, CoupeDeFranceTemplate>();
        services.AddSingleton<ICompetitionTemplate, EuroAcrossGroupsTemplate>();
        services.AddSingleton(static sp => new TemplateCatalog(sp.GetServices<ICompetitionTemplate>()));

        services.AddSingleton(sp => new ScenarioRunner(
            sp.GetRequiredService<IServiceScopeFactory>(),
            sp.GetRequiredService<ScenarioCatalog>(),
            sp.GetRequiredService<IWorkspaceStore>(),
            sp.GetRequiredService<DatasetCatalog>(),
            options.Seed));
        services.AddSingleton(sp => new TemplateRunner(
            sp.GetRequiredService<IServiceScopeFactory>(),
            sp.GetRequiredService<TemplateCatalog>(),
            sp.GetRequiredService<IWorkspaceStore>(),
            sp.GetRequiredService<DatasetCatalog>(),
            options.Seed));

        return services;
    }
}
