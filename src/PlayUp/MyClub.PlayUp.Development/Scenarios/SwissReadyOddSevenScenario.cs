// -----------------------------------------------------------------------
// <copyright file="SwissReadyOddSevenScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Orchestration;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Swiss 7×3 Ready — case Exempt (S7) visible pour effectif impair.
/// </summary>
public sealed class SwissReadyOddSevenScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "swiss-ready-odd-7";

    /// <inheritdoc />
    public string Name => "Suisse prête 7 équipes";

    /// <inheritdoc />
    public string Description =>
        "Phase Suisse 7 équipes × 3 tours — Prête, cases vides, case Exempt visible (N impair).";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Construction;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public Recipes.CompetitionRecipe? Recipe { get; }

    /// <inheritdoc />
    public Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default) =>
        ScenarioOrchestration.BuildSwissReadyOddSevenAsync(context, cancellationToken);
}
