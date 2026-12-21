// -----------------------------------------------------------------------
// <copyright file="GroupsHeterogeneousToKoScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Heterogeneous groups [4, 4, 5] played out → Qual Top2 + 2 best thirds into Cup of 8 (apply pending).
/// </summary>
public sealed class GroupsHeterogeneousToKoScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "groups-heterogeneous-to-ko";

    /// <inheritdoc />
    public string Name => "Groups heterogeneous → KO";

    /// <inheritdoc />
    public string Description =>
        "13 teams · groups [4,4,5] finished (5 matchdays) · EachGroup 1–2 + AcrossGroups best 3rd ×2 → KO 8 · qualification not applied.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Operational;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public CompetitionRecipe? Recipe => null;

    /// <inheritdoc />
    public Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default) =>
        PhaseFlowSeeds.BuildGroupsHeterogeneousToKoAsync(context, cancellationToken);
}
