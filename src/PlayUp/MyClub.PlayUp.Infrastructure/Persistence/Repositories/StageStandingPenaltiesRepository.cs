// -----------------------------------------------------------------------
// <copyright file="StageStandingPenaltiesRepository.cs" company="Stéphane ANDRE">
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
/// EF Core repository for the <see cref="StageStandingPenalties"/> aggregate.
/// </summary>
internal sealed class StageStandingPenaltiesRepository(PlayUpDbContext context) : IStageStandingPenaltiesRepository
{
    /// <inheritdoc />
    public async Task<StageStandingPenalties?> FindStandingPenaltiesForUpdateAsync(
        StageId stageId,
        CancellationToken cancellationToken = default)
    {
        var tracked = context.Set<StageStandingPenalties>().Local.FirstOrDefault(candidate => candidate.Id.Equals(stageId));
        var penalties = tracked ?? await context.Set<StageStandingPenalties>()
            .Include(candidate => candidate.Penalties)
            .SingleOrDefaultAsync(candidate => candidate.Id == stageId, cancellationToken)
            .ConfigureAwait(false);
        if (penalties is not null)
        {
            await StageOwnedCollectionSortOrderHydrator
                .HydratePenaltySortOrderAsync(context, [penalties], cancellationToken)
                .ConfigureAwait(false);
        }

        return penalties;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<StageId, StageStandingPenalties>> GetStandingPenaltiesReadOnlyAsync(
        IReadOnlyCollection<StageId> stageIds,
        CancellationToken cancellationToken = default)
    {
        if (stageIds.Count == 0)
        {
            return new Dictionary<StageId, StageStandingPenalties>();
        }

        var ids = stageIds.Distinct().ToArray();
        var rows = await context.Set<StageStandingPenalties>()
            .AsNoTracking()
            .Include(candidate => candidate.Penalties)
            .Where(candidate => ids.Contains(candidate.Id))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        await StageOwnedCollectionSortOrderHydrator
            .HydratePenaltySortOrderAsync(context, rows, cancellationToken)
            .ConfigureAwait(false);
        return rows.ToDictionary(row => row.Id);
    }

    /// <inheritdoc />
    public void AddStandingPenalties(StageStandingPenalties penalties)
    {
        ArgumentNullException.ThrowIfNull(penalties);
        context.Set<StageStandingPenalties>().Add(penalties);
    }
}
