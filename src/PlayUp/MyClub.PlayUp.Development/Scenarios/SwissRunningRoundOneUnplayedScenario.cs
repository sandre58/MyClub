// -----------------------------------------------------------------------
// <copyright file="SwissRunningRoundOneUnplayedScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Orchestration;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Swiss Running — tour 1 démarré, aucun résultat saisi.
/// </summary>
public sealed class SwissRunningRoundOneUnplayedScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "swiss-running-r1-unplayed";

    /// <inheritdoc />
    public string Name => "Suisse en cours tour 1 vide";

    /// <inheritdoc />
    public string Description =>
        "Suisse 8×3 En cours : tour 1 créé, matchs programmés sans résultat ; annulation du démarrage possible.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Operational;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public Recipes.CompetitionRecipe? Recipe { get; }

    /// <inheritdoc />
    public Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default) =>
        ScenarioOrchestration.BuildSwissRunningRoundOneUnplayedAsync(context, cancellationToken);
}
