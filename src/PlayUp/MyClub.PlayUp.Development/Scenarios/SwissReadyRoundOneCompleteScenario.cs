// -----------------------------------------------------------------------
// <copyright file="SwissReadyRoundOneCompleteScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Orchestration;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Swiss Ready — tour 1 entièrement matérialisé, phase non démarrée.
/// </summary>
public sealed class SwissReadyRoundOneCompleteScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "swiss-ready-r1-complete";

    /// <inheritdoc />
    public string Name => "Suisse tour 1 complet (prête)";

    /// <inheritdoc />
    public string Description =>
        "Suisse 8×3 Prête : cases pleines et tous les matchs du tour 1 créés ; retrait du tour 1 autorisé avant démarrage.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Construction;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public Recipes.CompetitionRecipe? Recipe { get; }

    /// <inheritdoc />
    public Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default) =>
        ScenarioOrchestration.BuildSwissReadyRoundOneCompleteAsync(context, cancellationToken);
}
