// -----------------------------------------------------------------------
// <copyright file="StageDrawsRepository.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence.Accessors;

namespace MyClub.PlayUp.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for the <see cref="StageDraws"/> aggregate.
/// </summary>
internal sealed class StageDrawsRepository(PlayUpDbContext context) : IStageDrawsRepository
{
    /// <inheritdoc />
    public async Task<StageDraws?> FindDrawsForUpdateAsync(
        StageId stageId,
        CancellationToken cancellationToken = default)
    {
        var tracked = context.Set<StageDraws>().Local.FirstOrDefault(candidate => candidate.Id.Equals(stageId));
        var draws = tracked ?? await context.Set<StageDraws>()
            .Include(candidate => candidate.Draws)
            .SingleOrDefaultAsync(candidate => candidate.Id == stageId, cancellationToken)
            .ConfigureAwait(false);
        if (draws is not null)
        {
            await StageOwnedCollectionSortOrderHydrator
                .HydrateDrawSortOrderAsync(context, [draws], cancellationToken)
                .ConfigureAwait(false);
        }

        return draws;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<StageId, StageDraws>> GetDrawsForUpdateAsync(
        IReadOnlyCollection<StageId> stageIds,
        CancellationToken cancellationToken = default)
    {
        if (stageIds.Count == 0)
        {
            return new Dictionary<StageId, StageDraws>();
        }

        var ids = stageIds.Distinct().ToArray();
        var result = new Dictionary<StageId, StageDraws>(ids.Length);
        var missing = new List<StageId>(ids.Length);

        foreach (var id in ids)
        {
            var tracked = context.Set<StageDraws>().Local.FirstOrDefault(candidate => candidate.Id.Equals(id));
            if (tracked is not null)
            {
                result[id] = tracked;
            }
            else
            {
                missing.Add(id);
            }
        }

        if (missing.Count > 0)
        {
            var rows = await context.Set<StageDraws>()
                .Include(candidate => candidate.Draws)
                .Where(candidate => missing.Contains(candidate.Id))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (var row in rows)
            {
                result[row.Id] = row;
            }
        }

        await StageOwnedCollectionSortOrderHydrator
            .HydrateDrawSortOrderAsync(context, [.. result.Values], cancellationToken)
            .ConfigureAwait(false);
        return result;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<StageId, StageDraws>> GetDrawsReadOnlyAsync(
        IReadOnlyCollection<StageId> stageIds,
        CancellationToken cancellationToken = default)
    {
        if (stageIds.Count == 0)
        {
            return new Dictionary<StageId, StageDraws>();
        }

        var ids = stageIds.Distinct().ToArray();
        var rows = await context.Set<StageDraws>()
            .AsNoTracking()
            .Where(candidate => ids.Contains(candidate.Id))
            .Select(stageDraws => new
            {
                StageDraws = stageDraws,
                OrderedDraws = stageDraws.Draws
                    .OrderBy(draw => EF.Property<int>(draw, "SortOrder"))
                    .ToList()
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var row in rows)
        {
            StageOrderedCollectionsAccessor.ReplaceDraws(row.StageDraws, row.OrderedDraws);
        }

        return rows.ToDictionary(row => row.StageDraws.Id, row => row.StageDraws);
    }

    /// <inheritdoc />
    public void AddDraws(StageDraws draws)
    {
        ArgumentNullException.ThrowIfNull(draws);
        context.Set<StageDraws>().Add(draws);
    }
}
