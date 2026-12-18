// -----------------------------------------------------------------------
// <copyright file="ChampionshipStructureDraftScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Championship structure with full composition, stays Draft (Structure edit + Regulation schematic).
/// </summary>
public sealed class ChampionshipStructureDraftScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "championship-structure-draft";

    /// <inheritdoc />
    public string Name => "Championship structure Draft";

    /// <inheritdoc />
    public string Description =>
        "8-team championship with full composition, no matches yet, stays Draft (Structure E4 + Règlement championnat).";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Construction;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public CompetitionRecipe? Recipe => null;

    /// <inheritdoc />
    public Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default) =>
        DraftSeeds.BuildChampionshipStructureDraftAsync(context, cancellationToken);
}
