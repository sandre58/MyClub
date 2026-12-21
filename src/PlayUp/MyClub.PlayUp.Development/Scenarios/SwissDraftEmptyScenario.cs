// -----------------------------------------------------------------------
// <copyright file="SwissDraftEmptyScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Swiss 8×3 Draft — structure et effectif prêts, cases S1–S8 vides.
/// </summary>
public sealed class SwissDraftEmptyScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "swiss-draft-empty";

    /// <inheritdoc />
    public string Name => "Suisse brouillon cases vides";

    /// <inheritdoc />
    public string Description =>
        "Phase Suisse 8 équipes × 3 tours — Brouillon, cases d'entrée vides (pas encore Prête).";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Construction;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public CompetitionRecipe? Recipe => null;

    /// <inheritdoc />
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        _ = await CompetitionSeed
            .CreateSwissDraftAsync(context, "Suisse — brouillon cases vides", 8, 3, "Suisse", cancellationToken)
            .ConfigureAwait(false);
    }
}
