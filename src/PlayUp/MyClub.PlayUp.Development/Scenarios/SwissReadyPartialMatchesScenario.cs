// -----------------------------------------------------------------------
// <copyright file="SwissReadyPartialMatchesScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Orchestration;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Swiss Ready — une paire P1 matérialisée, autres cases vides.
/// </summary>
public sealed class SwissReadyPartialMatchesScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "swiss-ready-partial-matches";

    /// <inheritdoc />
    public string Name => "Suisse match partiel tour 1";

    /// <inheritdoc />
    public string Description =>
        "Suisse 8×3 Prête : paire P1 complète avec son match, autres cases d'entrée vides.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Construction;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public Recipes.CompetitionRecipe? Recipe { get; }

    /// <inheritdoc />
    public Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default) =>
        ScenarioOrchestration.BuildSwissReadyPartialMatchesAsync(context, cancellationToken);
}
