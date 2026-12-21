// -----------------------------------------------------------------------
// <copyright file="SwissRunningRoundOneCompleteScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Swiss Running — tour 1 entièrement joué, tour 2 pas encore généré.
/// </summary>
public sealed class SwissRunningRoundOneCompleteScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "swiss-running-r1-complete";

    /// <inheritdoc />
    public string Name => "Suisse tour 1 joué";

    /// <inheritdoc />
    public string Description =>
        "Suisse 8×3 En cours : tour 1 terminé, tour 2 non généré (génération du tour suivant disponible).";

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
                "Suisse — tour 1 joué, tour 2 non généré",
                8,
                3,
                "Suisse",
                cancellationToken)
            .ConfigureAwait(false);
        await seed.StartSwissFromCasesAsync(cancellationToken).ConfigureAwait(false);
        await seed.PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
    }
}
