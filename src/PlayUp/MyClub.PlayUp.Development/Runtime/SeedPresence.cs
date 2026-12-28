// -----------------------------------------------------------------------
// <copyright file="SeedPresence.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Development.Runtime;

/// <summary>
/// Detects deterministic seed footprints that are already persisted.
/// </summary>
internal static class SeedPresence
{
    private const string EmptyWorkspaceScenarioId = "empty-workspace";

    /// <summary>
    /// Primary competition id a pipeline-first seed creates (<c>pipeline-competition-0</c>).
    /// </summary>
    internal static CompetitionId PrimaryCompetitionId(string catalogId, int workspaceSeed) =>
        new DeterministicIdFactory(catalogId, workspaceSeed).Competition("pipeline-competition-0");

    /// <summary>
    /// Refuses when any requested spec's primary competition already exists.
    /// </summary>
    /// <param name="scopeFactory">Scope factory with <see cref="ICompetitionRepository"/>.</param>
    /// <param name="workspaceSeed">Workspace seed.</param>
    /// <param name="specs">Requested template or scenario specs.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the workspace can accept the specs.</returns>
    public static async Task EnsureAbsentAsync(
        IServiceScopeFactory scopeFactory,
        int workspaceSeed,
        IEnumerable<SeedSpec> specs,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(specs);

        await using var scope = scopeFactory.CreateAsyncScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        foreach (var spec in specs)
        {
            if (string.Equals(spec.Id, EmptyWorkspaceScenarioId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var competitionId = PrimaryCompetitionId(spec.Id, workspaceSeed);
            if (await competitions.GetByIdReadOnlyAsync(competitionId, cancellationToken).ConfigureAwait(false)
                is not null)
            {
                var competitionGuid = competitionId.Value;
                throw new InvalidOperationException(
                    $"Seed '{spec.Id}' is already present in the database (competition {competitionGuid}). "
                    + "Use --reset to replace workspace data.");
            }
        }
    }
}
