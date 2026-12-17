// -----------------------------------------------------------------------
// <copyright file="PipelineGroupsScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Prototype: Two groups of four built only through product use cases (<see cref="CompetitionSeed"/>).
/// </summary>
public sealed class PipelineGroupsScenario : IScenario
{
    /// <summary>Competition display name.</summary>
    public const string CompetitionName = "Pipeline — Poules";

    /// <inheritdoc />
    public string Id => "pipeline-groups";

    /// <inheritdoc />
    public string Name => "Pipeline groups";

    /// <inheritdoc />
    public string Description =>
        "Prototype pipeline-first: 2 poules de 4 via UseCaseExecutor. Use :prepared|:running|:finished.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Operational;

    /// <inheritdoc />
    public bool AcceptsProgress => true;

    /// <inheritdoc />
    public CompetitionRecipe? Recipe => null;

    /// <inheritdoc />
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var seed = await CompetitionSeed.CreateAsync(context, CompetitionName, cancellationToken).ConfigureAwait(false);
        await seed.AddTeamsAsync(8, cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Groups(2, 4, "Phase de groupes"), cancellationToken).ConfigureAwait(false);
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.ApplyProgressAsync(context.Progress, cancellationToken).ConfigureAwait(false);
    }
}
