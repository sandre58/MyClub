// -----------------------------------------------------------------------
// <copyright file="GroupsHeterogeneousDraftScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Draft groups 6 / 4 / 3 (13 teams): spread warning, balance action, manual placement, degressive pots.
/// </summary>
public sealed class GroupsHeterogeneousDraftScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "groups-heterogeneous-draft";

    /// <inheritdoc />
    public string Name => "Groups heterogeneous draft";

    /// <inheritdoc />
    public string Description =>
        "13 teams · capacities [6,4,3] · composition full · groups empty · 6 pots · MaxSameAssociationPerGroup(1).";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Construction;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public CompetitionRecipe? Recipe => null;

    /// <inheritdoc />
    public Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default) =>
        DraftSeeds.BuildGroupsHeterogeneousDraftAsync(context, cancellationToken);
}
