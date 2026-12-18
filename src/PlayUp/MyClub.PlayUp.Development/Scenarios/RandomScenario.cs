// -----------------------------------------------------------------------
// <copyright file="RandomScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Seed-driven format/size selection with selectable <see cref="SeedProgress"/>.
/// </summary>
public sealed class RandomScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "random";

    /// <inheritdoc />
    public string Name => "Random";

    /// <inheritdoc />
    public string Description =>
        "Meta-picker over championship|groups|cup (seed-driven). Prefer explicit scenario ids for QA; use :prepared|:running|:finished.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Random;

    /// <inheritdoc />
    public bool AcceptsProgress => true;

    /// <inheritdoc />
    public CompetitionRecipe? Recipe => null;

    /// <inheritdoc />
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var recipe = BuildRecipe(context);
        var seed = await CompetitionSeed.CreateReadyAsync(
                context,
                recipe.DisplayName,
                recipe.TeamCount,
                CompetitionRecipeValidator.ToStructureIntent(recipe),
                cancellationToken)
            .ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.ApplyProgressAsync(context.Progress, cancellationToken).ConfigureAwait(false);
    }

    private static CompetitionRecipe BuildRecipe(ScenarioContext context)
    {
        var pick = context.Entropy.Next(3);
        return pick switch
        {
            0 => new CompetitionRecipe
            {
                DisplayName = "Random championship",
                Format = RecipeFormat.Championship,
                TeamCount = 8,
                StageName = "Championnat"
            },
            1 => new CompetitionRecipe
            {
                DisplayName = "Random groups",
                Format = RecipeFormat.Groups,
                TeamCount = 16,
                GroupCount = 4,
                PlacesPerGroup = 4,
                StageName = "Phase de groupes"
            },
            _ => new CompetitionRecipe
            {
                DisplayName = "Random cup",
                Format = RecipeFormat.Cup,
                TeamCount = 16,
                BracketSize = 16,
                StageName = "Tour à élimination"
            }
        };
    }
}
