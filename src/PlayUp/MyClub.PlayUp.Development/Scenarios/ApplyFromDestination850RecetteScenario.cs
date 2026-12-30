// -----------------------------------------------------------------------
// <copyright file="ApplyFromDestination850RecetteScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Visual recette for #850: qualification and progression apply opportunities from destination phases.
/// </summary>
public sealed class ApplyFromDestination850RecetteScenario : IScenario
{
    /// <inheritdoc />
    public string Id => ApplyFromDestination850RecetteNames.ScenarioId;

    /// <inheritdoc />
    public string Name => "RECETTE 850 — Depuis phase destination";

    /// <inheritdoc />
    public string Description =>
        "Qualification waiting, applicable/blocked inbound banners, and prep blocked qual; progression to two destinations, mixed applicable+blocked, and internal cup-tree advancement.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Operational;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public CompetitionRecipe? Recipe => null;

    /// <inheritdoc />
    public Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default) =>
        ApplyFromDestination850Seeds.BuildAsync(context, cancellationToken);
}
