// -----------------------------------------------------------------------
// <copyright file="GroupsHeterogeneousScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Groups with capacities 4, 4 and 3 (11 teams).
/// </summary>
public sealed class GroupsHeterogeneousScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "groups-heterogeneous";

    /// <inheritdoc />
    public string Name => "Groups heterogeneous";

    /// <inheritdoc />
    public string Description => "Three groups with capacities 4, 4 and 3.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Operational;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public CompetitionRecipe? Recipe { get; } = new()
    {
        DisplayName = "Phase de groupes hétérogènes",
        Format = RecipeFormat.Groups,
        TeamCount = 11,
        GroupCount = 3,
        GroupCapacities = [4, 4, 3],
        StageName = "Phase de groupes"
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
