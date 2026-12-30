// -----------------------------------------------------------------------
// <copyright file="CompetitionRepository.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Scheduling;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence.Accessors;
using MyClub.PlayUp.Infrastructure.Persistence.Rows;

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
    public async Task<CompetitionStatus?> GetStatusReadOnlyAsync(
        CompetitionId id,
        CancellationToken cancellationToken = default)
    {
        var row = await context.Set<Competition>()
            .AsNoTracking()
            .Where(competition => competition.Id == id)
            .Select(competition => new { competition.Status })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return row?.Status;
    }

    /// <inheritdoc />
    public async Task<DisciplinaryRules?> GetDisciplinaryRulesReadOnlyAsync(
        CompetitionId id,
        CancellationToken cancellationToken = default)
    {
        var row = await context.Set<Competition>()
            .AsNoTracking()
            .Where(competition => competition.Id == id)
            .Select(competition => new { competition.Regulation })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return row?.Regulation.DisciplinaryRules;
    }

    /// <inheritdoc />
    public async Task<MatchSheetEntry?> GetMatchSheetEntryReadOnlyAsync(
        CompetitionId id,
        EntryId entryId,
        CancellationToken cancellationToken = default)
    {
        var row = await context.Set<Competition>()
            .AsNoTracking()
            .Where(competition => competition.Id == id)
            .SelectMany(competition => competition.Entries)
            .Where(entry => entry.Id == entryId)
            .Select(entry => new
            {
                entry.Status,
                Members = entry.DeclaredMembers.Select(member => new { member.Id, member.Role }).ToList()
            })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return row is null
            ? null
            : new MatchSheetEntry(
                entryId,
                row.Status,
                [.. row.Members.Select(member => new MatchSheetEntryMember(member.Id, member.Role))]);
    }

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

    /// <inheritdoc />
    public async Task DeleteAsync(Competition competition, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(competition);

        var id = competition.Id;
        var stages = context.Set<Stage>().Where(stage => stage.CompetitionId == id);
        var matches = context.Set<Match>().Where(match => match.CompetitionId == id);

        // Restrict foreign keys fix the order: placements and attachments hold matches, matches hold stages.
        // Every other child row follows its parent through a database cascade.
        await context.Set<StageSchedule>()
            .Where(schedule => stages.Any(stage => stage.Id == schedule.Id))
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        await context.Set<FixtureAttachmentRef>()
            .Where(attachment => matches.Any(match => match.Id == attachment.MatchId))
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        await matches.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await context.Set<CompetitionStageRef>()
            .Where(row => row.CompetitionId == id)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        await stages.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        // The stage rows loaded with the competition are gone: left tracked, they would be deleted twice.
        foreach (var row in context.ChangeTracker.Entries<CompetitionStageRef>().ToList())
        {
            row.State = EntityState.Detached;
        }

        context.Set<Competition>().Remove(competition);
    }

    private async Task<Competition?> LoadByIdAsync(
        CompetitionId id,
        bool trackChanges,
        CancellationToken cancellationToken)
    {
        // Split query: a single join would repeat the competition and entry columns on every declared member row.
        // Order in SQL: shadow sort_order cannot be read back from an untracked graph.
        var query = context.Set<Competition>()
            .Include(candidate => candidate.Entries)
            .ThenInclude(entry => entry.DeclaredMembers)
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

        if (trackChanges)
        {
            var rows = await context.Set<CompetitionStageRef>()
                .Where(row => row.CompetitionId == id)
                .OrderBy(row => row.SortOrder)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            CompetitionStageIdsAccessor.Hydrate(competition, rows.Select(row => row.StageId));
            HydrateCompetitionEntryOrderFromChangeTracker(competition);
        }
        else
        {
            var stillExists = await HydrateCompetitionReadOnlySupplementAsync(id, competition, cancellationToken)
                .ConfigureAwait(false);
            if (!stillExists)
            {
                return null;
            }
        }

        return competition;
    }

    private void HydrateCompetitionEntryOrderFromChangeTracker(Competition competition)
    {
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
    }

    private async Task<bool> HydrateCompetitionReadOnlySupplementAsync(
        CompetitionId id,
        Competition competition,
        CancellationToken cancellationToken)
    {
        var supplemental = await context.Set<Competition>()
            .AsNoTracking()
            .Where(candidate => candidate.Id == id)
            .Select(candidate => new
            {
                StageRefs = context.Set<CompetitionStageRef>()
                    .AsNoTracking()
                    .Where(row => row.CompetitionId == candidate.Id)
                    .OrderBy(row => row.SortOrder)
                    .ToList(),
                EntryOrders = candidate.Entries
                    .Select(entry => new { entry.Id, SortOrder = EF.Property<int>(entry, "SortOrder") })
                    .ToList(),
                MemberOrders = candidate.Entries
                    .SelectMany(entry => entry.DeclaredMembers.Select(member => new
                    {
                        member.Id,
                        SortOrder = EF.Property<int>(member, "SortOrder")
                    }))
                    .ToList()
            })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        // Deleted between the two reads.
        if (supplemental is null)
        {
            return false;
        }

        CompetitionStageIdsAccessor.Hydrate(competition, supplemental.StageRefs.Select(row => row.StageId));

        var entrySortOrders = supplemental.EntryOrders.ToDictionary(row => row.Id, row => row.SortOrder);
        var orderedEntries = competition.Entries
            .OrderBy(entry => entrySortOrders.GetValueOrDefault(entry.Id, int.MaxValue))
            .ToList();
        CompetitionEntriesAccessor.Hydrate(competition, orderedEntries);

        var memberSortOrders = supplemental.MemberOrders.ToDictionary(row => row.Id, row => row.SortOrder);
        foreach (var entry in competition.Entries)
        {
            var orderedMembers = entry.DeclaredMembers
                .OrderBy(member => memberSortOrders.GetValueOrDefault(member.Id, int.MaxValue))
                .ToList();
            CompetitionDeclaredMembersAccessor.Hydrate(entry, orderedMembers);
        }

        return true;
    }
}
