// -----------------------------------------------------------------------
// <copyright file="MatchRepository.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Infrastructure.Persistence.Accessors;

namespace MyClub.PlayUp.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for the Match aggregate.
/// </summary>
internal sealed class MatchRepository(PlayUpDbContext context) : IMatchRepository
{
    public Task<Match?> GetByIdForUpdateAsync(MatchId id, CancellationToken cancellationToken = default) =>
        LoadByIdAsync(id, true, cancellationToken);

    public async Task<CompetitionId?> GetCompetitionIdReadOnlyAsync(
        MatchId id,
        CancellationToken cancellationToken = default)
    {
        var row = await context.Set<Match>()
            .AsNoTracking()
            .Where(match => match.Id == id)
            .Select(match => new { match.CompetitionId })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return row?.CompetitionId;
    }

    public Task<Match?> GetByIdReadOnlyAsync(MatchId id, CancellationToken cancellationToken = default) =>
        LoadByIdAsync(id, false, cancellationToken);

    public Task<IReadOnlyList<Match>> ListByStageForUpdateAsync(
        StageId stageId,
        CancellationToken cancellationToken = default) =>
        ListByStageAsync(stageId, true, cancellationToken);

    public async Task<IReadOnlyDictionary<StageId, IReadOnlyList<Match>>> ListByStageIdsForUpdateAsync(
        IReadOnlyList<StageId> stageIds,
        CancellationToken cancellationToken = default)
    {
        if (stageIds.Count == 0)
        {
            return new Dictionary<StageId, IReadOnlyList<Match>>();
        }

        var matches = await QueryMatchListGraphAsync(
                context.Set<Match>().Where(candidate => stageIds.Contains(candidate.StageId)),
                true,
                cancellationToken)
            .ConfigureAwait(false);

        return matches
            .GroupBy(candidate => candidate.StageId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<Match>)[.. group.OrderBy(candidate => candidate.Id.Value)]);
    }

    public async Task<IReadOnlyDictionary<StageId, IReadOnlyList<Match>>> ListByStageIdsReadOnlyAsync(
        IReadOnlyList<StageId> stageIds,
        CancellationToken cancellationToken = default)
    {
        if (stageIds.Count == 0)
        {
            return new Dictionary<StageId, IReadOnlyList<Match>>();
        }

        var matches = await QueryMatchListGraphAsync(
                context.Set<Match>().Where(candidate => stageIds.Contains(candidate.StageId)),
                false,
                cancellationToken)
            .ConfigureAwait(false);

        return matches
            .GroupBy(candidate => candidate.StageId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<Match>)[.. group.OrderBy(candidate => candidate.Id.Value)]);
    }

    public async Task<IReadOnlyList<MatchSummaryRow>> ListSummaryRowsByStageReadOnlyAsync(
        StageId stageId,
        CancellationToken cancellationToken = default)
    {
        var rows = await context.Set<Match>()
            .AsNoTracking()
            .Where(candidate => candidate.StageId == stageId)
            .Select(candidate => new MatchSummaryRow(
                candidate.Id,
                candidate.StageId,
                candidate.Status,
                candidate.HomeEntryId,
                candidate.AwayEntryId,
                candidate.Result,
                candidate.RunningScore != null))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. rows.OrderBy(candidate => candidate.Id.Value)];
    }

    public async Task<IReadOnlyDictionary<StageId, IReadOnlyList<MatchAttentionSlice>>>
        ListAttentionSlicesByStageIdsReadOnlyAsync(
            IReadOnlyList<StageId> stageIds,
            CancellationToken cancellationToken = default)
    {
        if (stageIds.Count == 0)
        {
            return new Dictionary<StageId, IReadOnlyList<MatchAttentionSlice>>();
        }

        var rows = await context.Set<Match>()
            .AsNoTracking()
            .Where(candidate => stageIds.Contains(candidate.StageId))
            .Select(candidate => new MatchAttentionSlice(
                candidate.Id,
                candidate.StageId,
                candidate.Status,
                candidate.HomeEntryId,
                candidate.AwayEntryId,
                candidate.Result))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows
            .GroupBy(candidate => candidate.StageId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<MatchAttentionSlice>)[.. group.OrderBy(candidate => candidate.Id.Value)]);
    }

    public async Task<IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>>
        ListSummaryRowsByStageIdsReadOnlyAsync(
            IReadOnlyList<StageId> stageIds,
            CancellationToken cancellationToken = default)
    {
        if (stageIds.Count == 0)
        {
            return new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>();
        }

        var rows = await context.Set<Match>()
            .AsNoTracking()
            .Where(candidate => stageIds.Contains(candidate.StageId))
            .Select(candidate => new MatchSummaryRow(
                candidate.Id,
                candidate.StageId,
                candidate.Status,
                candidate.HomeEntryId,
                candidate.AwayEntryId,
                candidate.Result,
                candidate.RunningScore != null))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows
            .GroupBy(candidate => candidate.StageId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<MatchSummaryRow>)[.. group.OrderBy(candidate => candidate.Id.Value)]);
    }

    public async Task<IReadOnlyList<MatchSheetMemberRef>> ListSheetMemberRefsByCompetitionReadOnlyAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default)
    {
        var rows = await context.Set<Match>()
            .AsNoTracking()
            .Where(candidate => candidate.CompetitionId == competitionId)
            .SelectMany(
                candidate => candidate.DeclaredParticipations,
                (candidate, participation) => new
                {
                    EntryId = participation.Side == Side.Home ? candidate.HomeEntryId : candidate.AwayEntryId,
                    MemberId = participation.Id
                })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return
        [
            .. rows
                .Where(row => row.EntryId is not null)
                .Select(row => new MatchSheetMemberRef(row.EntryId!.Value, row.MemberId))
        ];
    }

    public void Add(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);
        context.Set<Match>().Add(match);
    }

    public void Remove(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);
        context.Set<Match>().Remove(match);
    }

    private static IQueryable<Match> ApplyListGraph(IQueryable<Match> query) =>
        query
            .Include(match => match.DeclaredParticipations
                .OrderBy(participation => EF.Property<int>(participation, "SortOrder")))
            .Include(match => match.RecordedGoals
                .OrderBy(goal => EF.Property<int>(goal, "SortOrder")))
            .Include(match => match.RecordedSubstitutions
                .OrderBy(substitution => EF.Property<int>(substitution, "SortOrder")))
            .Include(match => match.RecordedDisciplinaryEvents
                .OrderBy(evt => EF.Property<int>(evt, "SortOrder")));

    private async Task<Match?> LoadByIdAsync(
        MatchId id,
        bool trackChanges,
        CancellationToken cancellationToken)
    {
        var matches = await QueryMatchListGraphAsync(
                context.Set<Match>().Where(candidate => candidate.Id == id),
                trackChanges,
                cancellationToken)
            .ConfigureAwait(false);

        return matches.Count == 0 ? null : matches[0];
    }

    private async Task<IReadOnlyList<Match>> ListByStageAsync(
        StageId stageId,
        bool trackChanges,
        CancellationToken cancellationToken)
    {
        var matches = await QueryMatchListGraphAsync(
                context.Set<Match>().Where(candidate => candidate.StageId == stageId),
                trackChanges,
                cancellationToken)
            .ConfigureAwait(false);

        return [.. matches.OrderBy(candidate => candidate.Id.Value)];
    }

    private async Task<IReadOnlyList<Match>> QueryMatchListGraphAsync(
        IQueryable<Match> root,
        bool trackChanges,
        CancellationToken cancellationToken)
    {
        if (!trackChanges)
        {
            root = root.AsNoTracking();
        }

        var matches = await ApplyListGraph(root.AsSplitQuery())
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var match in matches)
        {
            HydrateOrderedCollections(match);
        }

        return matches;
    }

    private void HydrateOrderedCollections(Match match)
    {
        MatchDeclaredParticipationsAccessor.Hydrate(
            match,
            match.DeclaredParticipations
                .OrderBy(participation => context.Entry(participation).Property<int>("SortOrder").CurrentValue));

        MatchRecordedGoalsAccessor.Hydrate(
            match,
            match.RecordedGoals
                .OrderBy(goal => context.Entry(goal).Property<int>("SortOrder").CurrentValue));

        MatchRecordedSubstitutionsAccessor.Hydrate(
            match,
            match.RecordedSubstitutions
                .OrderBy(substitution => context.Entry(substitution).Property<int>("SortOrder").CurrentValue));

        MatchRecordedDisciplinaryEventsAccessor.Hydrate(
            match,
            match.RecordedDisciplinaryEvents
                .OrderBy(evt => context.Entry(evt).Property<int>("SortOrder").CurrentValue));
    }
}
