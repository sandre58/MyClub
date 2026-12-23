// -----------------------------------------------------------------------
// <copyright file="CompetitionRepository.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;

namespace MyClub.PlayUp.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for the Competition aggregate.
/// </summary>
internal sealed class CompetitionRepository(PlayUpDbContext context) : ICompetitionRepository
{
    /// <inheritdoc />
    public Task<Competition?> GetByIdForUpdateAsync(CompetitionId id, CancellationToken cancellationToken = default) =>
        LoadByIdAsync(id, true, cancellationToken);

    /// <inheritdoc />
    public Task<Competition?> GetByIdReadOnlyAsync(CompetitionId id, CancellationToken cancellationToken = default) =>
        LoadByIdAsync(id, false, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Competition>> ListAsync(CancellationToken cancellationToken = default)
    {
        // StageIds and entry order are not hydrated.
        var competitions = await context.Set<Competition>()
            .AsNoTracking()
            .AsSplitQuery()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return
        [
            .. competitions
                .OrderBy(competition => competition.Name.Value, StringComparer.OrdinalIgnoreCase)
                .ThenBy(competition => competition.Id.Value)
        ];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CompetitionListRow>> ListRowsAsync(CancellationToken cancellationToken = default)
    {
        var rows = await context.Set<Competition>()
            .AsNoTracking()
            .Select(competition => new CompetitionListRow(
                competition.Id,
                competition.Name,
                competition.Status,
                competition.ShortName,
                competition.LogoMediaId,
                competition.ScheduledStart,
                competition.ScheduledEnd))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return
        [
            .. rows
                .OrderBy(row => row.Name.Value, StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.Id.Value)
        ];
    }

    /// <inheritdoc />
    public Task<int> CountStagesReadOnlyAsync(CompetitionId id, CancellationToken cancellationToken = default) =>
        context.Set<CompetitionStageRef>()
            .AsNoTracking()
            .CountAsync(row => row.CompetitionId == id, cancellationToken);

    /// <inheritdoc />
    public void Add(Competition competition)
    {
        ArgumentNullException.ThrowIfNull(competition);
        context.Set<Competition>().Add(competition);
        CompetitionStageIdsAccessor.MarkHydrated(competition);
    }

    private async Task<Competition?> LoadByIdAsync(
        CompetitionId id,
        bool trackChanges,
        CancellationToken cancellationToken)
    {
        // Split query: a single join would repeat the competition and entry columns on every declared member row.
        // Order in SQL: shadow sort_order cannot be read back from an untracked graph.
        var query = context.Set<Competition>()
            .Include(candidate => candidate.Entries.OrderBy(entry => EF.Property<int>(entry, "SortOrder")))
            .ThenInclude(entry => entry.DeclaredMembers.OrderBy(member => EF.Property<int>(member, "SortOrder")))
            .AsSplitQuery();
        if (!trackChanges)
        {
            query = query.AsNoTracking();
        }

        var competition = await query
            .SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken)
            .ConfigureAwait(false);

        if (competition is null)
        {
            return null;
        }

        var stageRefQuery = context.Set<CompetitionStageRef>().AsQueryable();
        if (!trackChanges)
        {
            stageRefQuery = stageRefQuery.AsNoTracking();
        }

        var rows = await stageRefQuery
            .Where(row => row.CompetitionId == id)
            .OrderBy(row => row.SortOrder)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        CompetitionStageIdsAccessor.Hydrate(competition, rows.Select(row => row.StageId));

        var orderedEntries = competition.Entries
            .OrderBy(entry => context.Entry(entry).Property<int>("SortOrder").CurrentValue)
            .ToList();
        CompetitionEntriesAccessor.Hydrate(competition, orderedEntries);

        foreach (var entry in competition.Entries)
        {
            var orderedMembers = entry.DeclaredMembers
                .OrderBy(member => context.Entry(member).Property<int>("SortOrder").CurrentValue)
                .ToList();
            CompetitionDeclaredMembersAccessor.Hydrate(entry, orderedMembers);
        }

        return competition;
    }
}
