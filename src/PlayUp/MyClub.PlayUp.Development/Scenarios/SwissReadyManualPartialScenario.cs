// -----------------------------------------------------------------------
// <copyright file="SwissReadyManualPartialScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Swiss Ready — deux cases remplies à la main, tirage possible pour le reste.
/// </summary>
public sealed class SwissReadyManualPartialScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "swiss-ready-manual-partial";

    /// <inheritdoc />
    public string Name => "Suisse placement manuel partiel";

    /// <inheritdoc />
    public string Description =>
        "Suisse 8×3 Prête : 2 équipes placées à la main (S1–S2), autres cases vides, règles de tirage engagées.";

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
        var seed = await CompetitionSeed.CreateSwissDraftAsync(
                context,
                "Suisse — placement manuel partiel",
                8,
                3,
                "Suisse",
                cancellationToken)
            .ConfigureAwait(false);
        await seed.UseRandomDrawRulesAsync(cancellationToken).ConfigureAwait(false);
        await seed.PlaceOnSwissCasesAsync(2, cancellationToken).ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
    }
}
