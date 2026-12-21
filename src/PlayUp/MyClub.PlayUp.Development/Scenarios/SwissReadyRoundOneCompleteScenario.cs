// -----------------------------------------------------------------------
// <copyright file="SwissReadyRoundOneCompleteScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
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
    public CompetitionRecipe? Recipe => null;

    /// <inheritdoc />
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var seed = await CompetitionSeed.CreateSwissDraftAsync(
                context,
                "Suisse — tour 1 complet, prête à démarrer",
                8,
                3,
                "Suisse",
                cancellationToken)
            .ConfigureAwait(false);
        await seed.PlaceOnSwissCasesAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.MaterializeSwissRoundOneAsync(cancellationToken).ConfigureAwait(false);
    }
}
