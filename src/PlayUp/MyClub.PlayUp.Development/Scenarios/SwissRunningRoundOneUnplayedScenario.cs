// -----------------------------------------------------------------------
// <copyright file="SwissRunningRoundOneUnplayedScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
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
    public CompetitionRecipe? Recipe => null;

    /// <inheritdoc />
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var seed = await CompetitionSeed.CreateSwissDraftAsync(
                context,
                "Suisse — en cours tour 1 sans résultat",
                8,
                3,
                "Suisse",
                cancellationToken)
            .ConfigureAwait(false);
        await seed.StartSwissFromCasesAsync(cancellationToken).ConfigureAwait(false);
    }
}
