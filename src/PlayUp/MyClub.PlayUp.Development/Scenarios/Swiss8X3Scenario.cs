// -----------------------------------------------------------------------
// <copyright file="Swiss8X3Scenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Swiss classique, 8 teams × 3 rounds (progressive GenerateNextRound).
/// </summary>
public sealed class Swiss8X3Scenario : IScenario
{
    /// <inheritdoc />
    public string Id => "swiss-8x3";

    /// <inheritdoc />
    public string Name => "Swiss 8×3";

    /// <inheritdoc />
    public string Description =>
        "Swiss classique (8 teams, 3 rounds). Use :prepared|:running|:finished. Round 1 matches come from the cases; later rounds use GenerateNextRound.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Operational;

    /// <inheritdoc />
    public bool AcceptsProgress => true;

    /// <inheritdoc />
    public CompetitionRecipe? Recipe { get; } = new()
    {
        DisplayName = "Swiss 8×3",
        Format = RecipeFormat.Swiss,
        TeamCount = 8,
        SwissRoundCount = 3,
        StageName = "Swiss"
    };

    /// <inheritdoc />
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var seed = await CompetitionSeed.CreateSwissDraftAsync(
                context,
                Recipe!.DisplayName,
                Recipe.TeamCount,
                Recipe.SwissRoundCount!.Value,
                Recipe.StageName,
                cancellationToken)
            .ConfigureAwait(false);
        await seed.StartSwissFromCasesAsync(cancellationToken).ConfigureAwait(false);
        await seed.ApplyProgressAsync(context.Progress, cancellationToken).ConfigureAwait(false);
    }
}
