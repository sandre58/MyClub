// -----------------------------------------------------------------------
// <copyright file="SwissSuspendedScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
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
    public CompetitionRecipe? Recipe => null;

    /// <inheritdoc />
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var seed = await CompetitionSeed.CreateSwissDraftAsync(
                context,
                "Suisse — suspendue (milieu de tournoi)",
                8,
                3,
                "Suisse",
                cancellationToken)
            .ConfigureAwait(false);
        await seed.StartSwissFromCasesAsync(cancellationToken).ConfigureAwait(false);
        await seed.ApplyProgressAsync(SeedProgress.Running, cancellationToken).ConfigureAwait(false);
        await seed.SuspendAsync(cancellationToken).ConfigureAwait(false);
    }
}
