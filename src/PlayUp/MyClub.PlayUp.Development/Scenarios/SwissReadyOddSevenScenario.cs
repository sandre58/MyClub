// -----------------------------------------------------------------------
// <copyright file="SwissReadyOddSevenScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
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
    public CompetitionRecipe? Recipe => null;

    /// <inheritdoc />
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var seed = await CompetitionSeed.CreateSwissDraftAsync(
                context,
                "Suisse — prête 7 équipes (Exempt)",
                7,
                3,
                "Suisse",
                cancellationToken)
            .ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
    }
}
