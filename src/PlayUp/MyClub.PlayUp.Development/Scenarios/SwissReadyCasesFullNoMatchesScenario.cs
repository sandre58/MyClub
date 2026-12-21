// -----------------------------------------------------------------------
// <copyright file="SwissReadyCasesFullNoMatchesScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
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
    public CompetitionRecipe? Recipe => null;

    /// <inheritdoc />
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var seed = await CompetitionSeed.CreateSwissDraftAsync(
                context,
                "Suisse — cases pleines sans matchs",
                8,
                3,
                "Suisse",
                cancellationToken)
            .ConfigureAwait(false);
        await seed.PlaceOnSwissCasesAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
    }
}
