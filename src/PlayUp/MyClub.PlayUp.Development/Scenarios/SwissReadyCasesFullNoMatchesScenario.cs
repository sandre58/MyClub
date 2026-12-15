// -----------------------------------------------------------------------
// <copyright file="SwissReadyCasesFullNoMatchesScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Orchestration;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Swiss Ready — toutes les cases remplies, aucun match créé.
/// </summary>
public sealed class SwissReadyCasesFullNoMatchesScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "swiss-ready-cases-full";

    /// <inheritdoc />
    public string Name => "Suisse cases pleines sans matchs";

    /// <inheritdoc />
    public string Description => "Suisse 8×3 Prête : toutes les cases S1–S8 occupées, tour 1 sans matchs matérialisés.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Construction;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public Recipes.CompetitionRecipe? Recipe { get; }

    /// <inheritdoc />
    public Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default) =>
        ScenarioOrchestration.BuildSwissReadyCasesFullNoMatchesAsync(context, cancellationToken);
}
