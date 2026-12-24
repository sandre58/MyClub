// -----------------------------------------------------------------------
// <copyright file="StageScheduleRepository.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for the <see cref="StageSchedule"/> aggregate.
/// </summary>
internal sealed class StageScheduleRepository(PlayUpDbContext context) : IStageScheduleRepository
{
    /// <inheritdoc />
    public async Task<StageSchedule?> FindScheduleForUpdateAsync(
        StageId stageId,
        CancellationToken cancellationToken = default)
    {
        var tracked = context.Set<StageSchedule>().Local.FirstOrDefault(candidate => candidate.Id.Equals(stageId));
        return tracked ?? await context.Set<StageSchedule>()
            .SingleOrDefaultAsync(candidate => candidate.Id == stageId, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<StageId, StageSchedule>> GetSchedulesForUpdateAsync(
        IReadOnlyCollection<StageId> stageIds,
        CancellationToken cancellationToken = default)
    {
        if (stageIds.Count == 0)
        {
            return new Dictionary<StageId, StageSchedule>();
        }

        var ids = stageIds.Distinct().ToArray();
        var result = new Dictionary<StageId, StageSchedule>(ids.Length);
        var missing = new List<StageId>(ids.Length);

        foreach (var id in ids)
        {
            var tracked = context.Set<StageSchedule>().Local.FirstOrDefault(candidate => candidate.Id.Equals(id));
            if (tracked is not null)
            {
                result[id] = tracked;
            }
            else
            {
                missing.Add(id);
            }
        }

        if (missing.Count == 0) return result;
        {
            var rows = await context.Set<StageSchedule>()
                .Where(candidate => missing.Contains(candidate.Id))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (var row in rows)
            {
                result[row.Id] = row;
            }
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<StageId, StageSchedule>> GetSchedulesReadOnlyAsync(
        IReadOnlyCollection<StageId> stageIds,
        CancellationToken cancellationToken = default)
    {
        if (stageIds.Count == 0)
        {
            return new Dictionary<StageId, StageSchedule>();
        }

        var ids = stageIds.Distinct().ToArray();
        var rows = await context.Set<StageSchedule>()
            .AsNoTracking()
            .Where(candidate => ids.Contains(candidate.Id))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.ToDictionary(row => row.Id);
    }

    /// <inheritdoc />
    public void AddSchedule(StageSchedule schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        context.Set<StageSchedule>().Add(schedule);
    }
}
