// -----------------------------------------------------------------------
// <copyright file="CupScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Cup of 16 (single principal round) with selectable <see cref="SeedProgress"/>.
/// </summary>
public sealed class CupScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "cup";

    /// <inheritdoc />
    public string Name => "Cup";

    /// <inheritdoc />
    public string Description => "Cup 16 — single principal knockout round. Use :prepared|:running|:finished.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Operational;

    /// <inheritdoc />
    public bool AcceptsProgress => true;

    /// <inheritdoc />
    public CompetitionRecipe? Recipe { get; } = new()
    {
        DisplayName = "Coupe — tour principal",
        Format = RecipeFormat.Cup,
        TeamCount = 16,
        BracketSize = 16,
        StageName = "Tour à élimination"
    };

    /// <inheritdoc />
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var seed = await CompetitionSeed.CreateReadyAsync(
                context,
                Recipe!.DisplayName,
                Recipe.TeamCount,
                CompetitionRecipeValidator.ToStructureIntent(Recipe),
                cancellationToken)
            .ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.ApplyProgressAsync(context.Progress, cancellationToken).ConfigureAwait(false);
    }
}
