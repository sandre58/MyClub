// -----------------------------------------------------------------------
// <copyright file="GroupsSuspendedScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Groups mid-run then Suspended (competition + stage).
/// </summary>
public sealed class GroupsSuspendedScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "groups-suspended";

    /// <inheritdoc />
    public string Name => "Groups Suspended";

    /// <inheritdoc />
    public string Description => "Groups 4×4 mid-results, then Suspended.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Operational;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public CompetitionRecipe? Recipe { get; } = new()
    {
        DisplayName = "Groupes Suspended",
        Format = RecipeFormat.Groups,
        TeamCount = 16,
        GroupCount = 4,
        PlacesPerGroup = 4,
        StageName = "Phase de groupes"
    };

    /// <inheritdoc />
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default)
    {
        var seed = await CompetitionSeed.CreateReadyAsync(
                context,
                Recipe!.DisplayName,
                Recipe.TeamCount,
                CompetitionRecipeValidator.ToStructureIntent(Recipe),
                cancellationToken)
            .ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.PlayPercentAsync(50, cancellationToken).ConfigureAwait(false);
        await seed.SuspendAsync(cancellationToken).ConfigureAwait(false);
    }
}
