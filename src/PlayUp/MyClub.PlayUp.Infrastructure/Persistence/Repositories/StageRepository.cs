// -----------------------------------------------------------------------
// <copyright file="StageRepository.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence.Accessors;
using MyClub.PlayUp.Infrastructure.Persistence.Rows;

namespace MyClub.PlayUp.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for the <see cref="Stage"/> aggregate (structure and runtime state).
/// </summary>
internal sealed class StageRepository(PlayUpDbContext context) : IStageRepository
{
    private readonly StageGraphLoader _loader = new(context);

    /// <inheritdoc />
    public Task<Stage?> GetByIdForUpdateAsync(StageId id, CancellationToken cancellationToken = default) =>
        _loader.LoadByIdAsync(id, StageLoadProfile.Full, true, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Stage>> GetByIdsForUpdateAsync(
        IReadOnlyList<StageId> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var byId = new Dictionary<StageId, Stage>(ids.Count);
        var missing = new List<StageId>(ids.Count);
        foreach (var id in ids)
        {
            if (byId.ContainsKey(id))
            {
                continue;
            }

            var tracked = context.Set<Stage>().Local.FirstOrDefault(candidate => candidate.Id.Equals(id));
            if (tracked is not null)
            {
                byId[id] = tracked;
            }
            else
            {
                missing.Add(id);
            }
        }

        if (missing.Count > 0)
        {
            var capabilities = StageReadCapabilities.FromProfile(StageLoadProfile.Full);
            var query = StageGraphLoader.ApplyReadShape(context.Set<Stage>().AsSplitQuery(), capabilities)
                .Where(candidate => missing.Contains(candidate.Id));

            var loaded = await query.ToListAsync(cancellationToken).ConfigureAwait(false);
            if (StageGraphLoader.RequiresStructureHydration(capabilities))
            {
                await _loader.HydrateOrderedCollectionsAsync(loaded, cancellationToken).ConfigureAwait(false);
            }

            foreach (var stage in loaded)
            {
                byId[stage.Id] = stage;
            }
        }

        var ordered = new List<Stage>(ids.Count);
        foreach (var id in ids)
        {
            if (byId.TryGetValue(id, out var stage))
            {
                ordered.Add(stage);
            }
        }

        return ordered;
    }

    /// <inheritdoc />
    public Task<Stage?> GetByIdReadOnlyAsync(
        StageId id,
        StageLoadProfile profile,
        CancellationToken cancellationToken = default) =>
        _loader.LoadByIdAsync(id, profile, false, cancellationToken);

    /// <inheritdoc />
    public async Task<CompetitionId?> GetCompetitionIdReadOnlyAsync(
        StageId id,
        CancellationToken cancellationToken = default)
    {
        var match = await context.Set<Stage>()
            .AsNoTracking()
            .Where(stage => stage.Id == id)
            .Select(stage => new { stage.CompetitionId })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return match?.CompetitionId;
    }

    /// <inheritdoc />
    public async Task<StageStatus?> GetStatusReadOnlyAsync(
        StageId id,
        CancellationToken cancellationToken = default)
    {
        var row = await context.Set<Stage>()
            .AsNoTracking()
            .Where(stage => stage.Id == id)
            .Select(stage => new { stage.Status })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return row?.Status;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<Stage>> GetByIdsReadOnlyAsync(
        IReadOnlyList<StageId> ids,
        StageLoadProfile profile,
        CancellationToken cancellationToken = default) =>
        GetByIdsReadOnlyAsync(ids, StageReadCapabilities.FromProfile(profile), cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Stage>> GetByIdsReadOnlyAsync(
        IReadOnlyList<StageId> ids,
        StageReadCapabilities capabilities,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var query = StageGraphLoader.ApplyReadShape(context.Set<Stage>().AsNoTracking().AsSplitQuery(), capabilities)
            .Where(candidate => ids.Contains(candidate.Id));

        var loaded = await query.ToListAsync(cancellationToken).ConfigureAwait(false);
        if (StageGraphLoader.RequiresStructureHydration(capabilities))
        {
            await _loader.HydrateOrderedCollectionsAsync(loaded, cancellationToken).ConfigureAwait(false);
        }

        var byId = loaded.ToDictionary(stage => stage.Id);
        var ordered = new List<Stage>(ids.Count);
        foreach (var id in ids)
        {
            if (!byId.TryGetValue(id, out var stage))
            {
                continue;
            }

            ordered.Add(stage);
        }

        return ordered;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StageSummaryRow>> ListSummariesReadOnlyAsync(
        IReadOnlyList<StageId> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var rows = await context.Set<Stage>()
            .AsNoTracking()
            .Where(stage => ids.Contains(stage.Id))
            .Select(stage => new StageSummaryRow(stage.Id, stage.Name.Value, stage.Status))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var byId = rows.ToDictionary(row => row.Id);
        var ordered = new List<StageSummaryRow>(ids.Count);
        foreach (var id in ids)
        {
            if (!byId.TryGetValue(id, out var row))
            {
                continue;
            }

            ordered.Add(row);
        }

        return ordered;
    }

    /// <inheritdoc />
    public void Add(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        context.Set<Stage>().Add(stage);
    }

    /// <inheritdoc />
    public void Remove(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        var refs = context.Set<CompetitionStageRef>().Local
            .Where(row => row.StageId.Equals(stage.Id))
            .ToList();
        if (refs.Count == 0)
        {
            refs =
            [
                .. context.Set<CompetitionStageRef>()
                    .Where(row => row.StageId == stage.Id)
            ];
        }

        if (refs.Count > 0)
        {
            context.Set<CompetitionStageRef>().RemoveRange(refs);
        }

        context.Set<Stage>().Remove(stage);
    }
}
