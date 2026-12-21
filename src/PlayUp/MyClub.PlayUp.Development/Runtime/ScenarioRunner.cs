// -----------------------------------------------------------------------
// <copyright file="ScenarioRunner.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Development.Datasets;

namespace MyClub.PlayUp.Development.Runtime;

/// <summary>
/// Executes Development Workspace scenarios atomically (fail-fast).
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ScenarioRunner"/> class.
/// </remarks>
public sealed class ScenarioRunner(
    IServiceScopeFactory scopeFactory,
    ScenarioCatalog catalog,
    IWorkspaceStore workspaceStore,
    DatasetCatalog datasets,
    int workspaceSeed)
{
    private readonly ScenarioCatalog _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    private readonly DatasetCatalog _datasets = datasets ?? throw new ArgumentNullException(nameof(datasets));

    private readonly IServiceScopeFactory _scopeFactory =
        scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));

    private readonly IWorkspaceStore _workspaceStore =
        workspaceStore ?? throw new ArgumentNullException(nameof(workspaceStore));

    /// <summary>
    /// Runs scenarios in order (no reset). Fail-fast.
    /// </summary>
    /// <param name="specs">Scenario seed specs.</param>
    /// <param name="resetOnFailure">
    /// When <see langword="true" />, clears the workspace on failure. Only safe when the caller started
    /// from an empty workspace: otherwise a failing scenario would wipe data seeded earlier.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when all scenarios are seeded.</returns>
    public async Task RunAsync(
        IEnumerable<SeedSpec> specs,
        bool resetOnFailure = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(specs);
        var items = specs.ToArray();
        try
        {
            foreach (var spec in items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await ExecuteOneAsync(spec, cancellationToken).ConfigureAwait(false);
            }
        }
        catch when (resetOnFailure)
        {
            await _workspaceStore.ResetAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// Resets the workspace then runs the given scenarios.
    /// </summary>
    /// <param name="specs">Scenario seed specs.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when seeding finishes.</returns>
    public async Task ResetAndRunAsync(
        IEnumerable<SeedSpec> specs,
        CancellationToken cancellationToken = default)
    {
        await _workspaceStore.ResetAsync(cancellationToken).ConfigureAwait(false);
        await RunAsync(specs, true, cancellationToken).ConfigureAwait(false);
    }

    private async Task ExecuteOneAsync(SeedSpec spec, CancellationToken cancellationToken)
    {
        var scenario = _catalog.Get(spec.Id);
        if (!scenario.AcceptsProgress && spec.Progress is not null)
        {
            throw new InvalidOperationException(
                $"Scenario '{scenario.Id}' does not accept progress (got '{spec.Progress}').");
        }

        var progress = scenario.AcceptsProgress ? spec.EffectiveProgress : SeedProgress.Prepared;
        await SeedExecution.ExecuteAsync(
            _scopeFactory,
            _datasets,
            workspaceSeed,
            scenario.Id,
            progress,
            scenario.ExecuteAsync,
            cancellationToken).ConfigureAwait(false);
    }
}
