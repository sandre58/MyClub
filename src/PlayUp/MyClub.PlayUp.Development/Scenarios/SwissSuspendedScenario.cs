// -----------------------------------------------------------------------
// <copyright file="SwissSuspendedScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Orchestration;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Swiss suspendue au milieu du tournoi (tour 2 partiellement joué).
/// </summary>
public sealed class SwissSuspendedScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "swiss-suspended";

    /// <inheritdoc />
    public string Name => "Suisse suspendue";

    /// <inheritdoc />
    public string Description =>
        "Suisse 8×3 Suspendue : tour 1 joué, tour 2 généré et partiellement disputé, puis suspension.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Operational;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public Recipes.CompetitionRecipe? Recipe { get; }

    /// <inheritdoc />
    public Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default) =>
        ScenarioOrchestration.BuildSwissSuspendedAsync(context, cancellationToken);
}
