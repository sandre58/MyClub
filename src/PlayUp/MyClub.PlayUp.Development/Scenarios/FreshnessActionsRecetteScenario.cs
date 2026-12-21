// -----------------------------------------------------------------------
// <copyright file="FreshnessActionsRecetteScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// One competition for the freshness corrective actions: upstream link, each indeterminate motif, and the attention
/// drawer.
/// </summary>
public sealed class FreshnessActionsRecetteScenario : IScenario
{
    /// <inheritdoc />
    public string Id => FreshnessActionsRecetteNames.ScenarioId;

    /// <inheritdoc />
    public string Name => "RECETTE — Actions de fraîcheur";

    /// <inheritdoc />
    public string Description =>
        "Stale qualification with an upstream-stale progression, then empty selection, unmet points condition and drawn tie, with their attention rows.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Operational;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public CompetitionRecipe? Recipe => null;

    /// <inheritdoc />
    public Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default) =>
        QaSeeds.BuildFreshnessActionsAsync(context, cancellationToken);
}
