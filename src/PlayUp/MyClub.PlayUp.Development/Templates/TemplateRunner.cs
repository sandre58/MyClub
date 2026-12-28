// -----------------------------------------------------------------------
// <copyright file="TemplateRunner.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Development.Datasets;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Templates;

/// <summary>
/// Executes inspired competition templates atomically (fail-fast).
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="TemplateRunner"/> class.
/// </remarks>
public sealed class TemplateRunner(
    IServiceScopeFactory scopeFactory,
    TemplateCatalog catalog,
    IWorkspaceStore workspaceStore,
    DatasetCatalog datasets,
    int workspaceSeed)
{
    private readonly TemplateCatalog _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    private readonly DatasetCatalog _datasets = datasets ?? throw new ArgumentNullException(nameof(datasets));

    private readonly IServiceScopeFactory _scopeFactory =
        scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));

    private readonly IWorkspaceStore _workspaceStore =
        workspaceStore ?? throw new ArgumentNullException(nameof(workspaceStore));

    /// <summary>
    /// Checks every spec without touching the workspace. Call it before any reset.
    /// </summary>
    /// <param name="specs">Template seed specs.</param>
    /// <exception cref="InvalidOperationException">A spec cannot be run.</exception>
    public void EnsureCanRun(IEnumerable<SeedSpec> specs)
    {
        ArgumentNullException.ThrowIfNull(specs);
        foreach (var spec in specs)
        {
            _ = _catalog.Get(spec.Id);
        }
    }

    /// <summary>
    /// Ensures none of the requested templates are already present. Call before seeding without <c>--reset</c>.
    /// </summary>
    /// <param name="specs">Template seed specs.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the workspace can accept the specs.</returns>
    public Task EnsureAbsentAsync(IEnumerable<SeedSpec> specs, CancellationToken cancellationToken = default) =>
        SeedPresence.EnsureAbsentAsync(_scopeFactory, workspaceSeed, specs, cancellationToken);

    /// <summary>
    /// Runs templates in order (no reset). Fail-fast.
    /// </summary>
    /// <param name="specs">Template seed specs.</param>
    /// <param name="resetOnFailure">
    /// When <see langword="true" />, clears the workspace on failure. Only safe when the caller started
    /// from an empty workspace: otherwise a failing template would wipe data seeded earlier.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when templates are seeded.</returns>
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
    /// Resets then runs templates.
    /// </summary>
    /// <param name="specs">Template seed specs.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when seeding finishes.</returns>
    public async Task ResetAndRunAsync(
        IEnumerable<SeedSpec> specs,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(specs);
        var items = specs.ToArray();
        EnsureCanRun(items);
        await _workspaceStore.ResetAsync(cancellationToken).ConfigureAwait(false);
        await RunAsync(items, true, cancellationToken).ConfigureAwait(false);
    }

    private Task ExecuteOneAsync(SeedSpec spec, CancellationToken cancellationToken)
    {
        var template = _catalog.Get(spec.Id);
        return SeedExecution.ExecuteAsync(
            _scopeFactory,
            _datasets,
            workspaceSeed,
            template.Id,
            spec.EffectiveProgress,
            template.ExecuteAsync,
            cancellationToken);
    }
}
