// -----------------------------------------------------------------------
// <copyright file="StageRepository.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for the Stage aggregate (structure + runtime state).
/// </summary>
internal sealed class StageRepository(PlayUpDbContext context) : IStageRepository
{
    /// <inheritdoc />
    public Task<Stage?> GetByIdForUpdateAsync(StageId id, CancellationToken cancellationToken = default) =>
        LoadByIdAsync(id, StageLoadProfile.Full, true, cancellationToken);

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
            var query = ApplyReadShape(context.Set<Stage>().AsSplitQuery(), capabilities)
                .Where(candidate => missing.Contains(candidate.Id));

            var loaded = await query.ToListAsync(cancellationToken).ConfigureAwait(false);
            if (RequiresStructureHydration(capabilities))
            {
                await HydrateOrderedCollectionsAsync(loaded, cancellationToken).ConfigureAwait(false);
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
        LoadByIdAsync(id, profile, false, cancellationToken);

    /// <inheritdoc />
    public async Task<CompetitionId?> GetCompetitionIdReadOnlyAsync(
        StageId id,
        CancellationToken cancellationToken = default)
    {
        // Projection: materializing the Stage entity would auto-include owned collections.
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
        // Projection: materializing the Stage entity would auto-include owned collections.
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

        var query = ApplyReadShape(context.Set<Stage>().AsNoTracking().AsSplitQuery(), capabilities)
            .Where(candidate => ids.Contains(candidate.Id));

        var loaded = await query.ToListAsync(cancellationToken).ConfigureAwait(false);
        if (RequiresStructureHydration(capabilities))
        {
            await HydrateOrderedCollectionsAsync(loaded, cancellationToken).ConfigureAwait(false);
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

        // competition_stage_refs.StageId → Stage is Restrict. Drop join rows before deleting
        // the Stage so EF does not report a severed required association on SaveChanges.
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

    private static bool RequiresStructureHydration(StageReadCapabilities capabilities) =>
        capabilities.Profile >= StageLoadProfile.Structure;

    private static IQueryable<Stage> ApplyReadShape(IQueryable<Stage> query, StageReadCapabilities capabilities)
    {
        if (capabilities.Profile == StageLoadProfile.Full)
        {
            return ApplyProfile(query, StageLoadProfile.Full);
        }

        query = ApplyProfile(query, capabilities.Profile);

        if (capabilities.IncludeSlots)
        {
            query = query.Include(candidate => candidate.Slots.OrderBy(slot => slot.SlotKey));
        }

        return query;
    }

    private static IQueryable<Stage> ApplyProfile(IQueryable<Stage> query, StageLoadProfile profile) =>
        profile switch
        {
            StageLoadProfile.Summary => query,
            StageLoadProfile.Structure => query
                .Include(candidate => candidate.Groups.OrderBy(group => EF.Property<int>(group, "SortOrder")))
                .Include(candidate => candidate.Rounds.OrderBy(round => EF.Property<int>(round, "SortOrder")))
                .ThenInclude(round => round.Fixtures.OrderBy(fixture => EF.Property<int>(fixture, "SortOrder")))
                .Include(candidate => candidate.Matchdays.OrderBy(matchday => EF.Property<int>(matchday, "SortOrder")))
                .ThenInclude(matchday => matchday.Fixtures.OrderBy(fixture => EF.Property<int>(fixture, "SortOrder")))
                .Include(candidate => candidate.ManualEntries)
                .Include(candidate => candidate.CompositionEntries)
                .Include(candidate => candidate.FormPathResolutions)
                .Include(candidate => candidate.GroupResolutionProvenances),
            StageLoadProfile.Full => query
                .Include(candidate => candidate.Groups.OrderBy(group => EF.Property<int>(group, "SortOrder")))
                .Include(candidate => candidate.Rounds.OrderBy(round => EF.Property<int>(round, "SortOrder")))
                .ThenInclude(round => round.Fixtures.OrderBy(fixture => EF.Property<int>(fixture, "SortOrder")))
                .Include(candidate => candidate.Matchdays.OrderBy(matchday => EF.Property<int>(matchday, "SortOrder")))
                .ThenInclude(matchday => matchday.Fixtures.OrderBy(fixture => EF.Property<int>(fixture, "SortOrder")))
                .Include(candidate => candidate.Slots.OrderBy(slot => slot.SlotKey))
                .Include(candidate => candidate.DirectAssignments)
                .Include(candidate => candidate.ManualEntries)
                .Include(candidate => candidate.CompositionEntries)
                .Include(candidate => candidate.FormPathResolutions)
                .Include(candidate => candidate.SwissByeHistory),
            _ => throw new ArgumentOutOfRangeException(nameof(profile), profile, null)
        };

    private async Task<Stage?> LoadByIdAsync(
        StageId id,
        StageLoadProfile profile,
        bool trackChanges,
        CancellationToken cancellationToken)
    {
        if (trackChanges)
        {
            var tracked = context.Set<Stage>().Local.FirstOrDefault(candidate => candidate.Id.Equals(id));
            if (tracked is not null)
            {
                return tracked;
            }
        }

        var root = context.Set<Stage>().AsQueryable();
        if (!trackChanges)
        {
            root = root.AsNoTracking();
        }

        var query = ApplyReadShape(root.AsSplitQuery(), StageReadCapabilities.FromProfile(profile));
        var stage = await query
            .SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken)
            .ConfigureAwait(false);

        if (stage is null)
        {
            return null;
        }

        if (RequiresStructureHydration(StageReadCapabilities.FromProfile(profile)))
        {
            await HydrateOrderedCollectionsAsync([stage], cancellationToken).ConfigureAwait(false);
        }

        return stage;
    }

    private async Task HydrateOrderedCollectionsAsync(List<Stage> stages, CancellationToken cancellationToken)
    {
        if (stages.Count == 0)
        {
            return;
        }

        foreach (var stage in stages)
        {
            var groups = StageOrderedCollectionsAccessor.GetGroups(stage)
                .OrderBy(group => context.Entry(group).Property<int>("SortOrder").CurrentValue)
                .ToList();
            StageOrderedCollectionsAccessor.ReorderGroups(stage, groups);
        }

        var allGroupIds = stages
            .SelectMany(StageOrderedCollectionsAccessor.GetGroups)
            .Select(group => group.Id)
            .Distinct()
            .ToArray();
        var entryRows = allGroupIds.Length == 0
            ? []
            : await context.Set<GroupEntryRef>()
                .AsNoTracking()
                .Where(row => allGroupIds.AsEnumerable().Contains(row.GroupId))
                .OrderBy(row => row.SortOrder)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

        foreach (var stage in stages)
        {
            foreach (var group in StageOrderedCollectionsAccessor.GetGroups(stage))
            {
                var orderedEntryIds = entryRows
                    .Where(row => row.GroupId == group.Id)
                    .OrderBy(row => row.SortOrder)
                    .Select(row => row.EntryId);
                StageOrderedCollectionsAccessor.ReorderEntryIds(group, orderedEntryIds);
            }
        }

        // Read sort_order from SQL — Entry().Property is unreliable for AsNoTracking graphs
        // and can leave rounds in PK/heap order (Finale appearing before Quarts).
        var roundIds = stages
            .SelectMany(StageOrderedCollectionsAccessor.GetRounds)
            .Select(round => round.Id)
            .Distinct()
            .ToArray();
        var matchdayIds = stages
            .SelectMany(StageOrderedCollectionsAccessor.GetMatchdays)
            .Select(matchday => matchday.Id)
            .Distinct()
            .ToArray();

        var fixtureIds = stages
            .SelectMany(stage => StageOrderedCollectionsAccessor.GetRounds(stage)
                .SelectMany(StageOrderedCollectionsAccessor.GetRoundFixtures)
                .Concat(StageOrderedCollectionsAccessor.GetMatchdays(stage)
                    .SelectMany(StageOrderedCollectionsAccessor.GetMatchdayFixtures)))
            .Select(fixture => fixture.Id)
            .Distinct()
            .ToArray();

        var (roundSortOrders, matchdaySortOrders, fixtureSortOrders) = await LoadStructureChildSortOrdersAsync(
                roundIds,
                matchdayIds,
                fixtureIds,
                cancellationToken)
            .ConfigureAwait(false);

        var fixturesForAttachments = new List<Fixture>();

        foreach (var stage in stages)
        {
            var rounds = StageOrderedCollectionsAccessor.GetRounds(stage)
                .OrderBy(round => roundSortOrders.GetValueOrDefault(round.Id, int.MaxValue))
                .ToList();
            StageOrderedCollectionsAccessor.ReorderRounds(stage, rounds);

            foreach (var round in rounds)
            {
                var fixtures = StageOrderedCollectionsAccessor.GetRoundFixtures(round)
                    .OrderBy(fixture => fixtureSortOrders.GetValueOrDefault(fixture.Id, int.MaxValue))
                    .ToList();
                StageOrderedCollectionsAccessor.ReorderRoundFixtures(round, fixtures);
                fixturesForAttachments.AddRange(fixtures);
            }

            var matchdays = StageOrderedCollectionsAccessor.GetMatchdays(stage)
                .OrderBy(matchday => matchdaySortOrders.GetValueOrDefault(matchday.Id, int.MaxValue))
                .ToList();
            StageOrderedCollectionsAccessor.ReorderMatchdays(stage, matchdays);

            foreach (var matchday in matchdays)
            {
                var fixtures = StageOrderedCollectionsAccessor.GetMatchdayFixtures(matchday)
                    .OrderBy(fixture => fixtureSortOrders.GetValueOrDefault(fixture.Id, int.MaxValue))
                    .ToList();
                StageOrderedCollectionsAccessor.ReorderMatchdayFixtures(matchday, fixtures);
                fixturesForAttachments.AddRange(fixtures);
            }
        }

        await HydrateAttachmentsAsync(fixturesForAttachments, cancellationToken).ConfigureAwait(false);

        foreach (var stage in stages)
        {
            if (StageOrderedCollectionsAccessor.GetSlots(stage).Count == 0) continue;
            var slots = StageOrderedCollectionsAccessor.GetSlots(stage)
                .OrderBy(slot => slot.SlotKey, StringComparer.Ordinal)
                .ToList();
            StageOrderedCollectionsAccessor.ReorderSlots(stage, slots);
        }
    }

    private async Task HydrateAttachmentsAsync(List<Fixture> fixtures, CancellationToken cancellationToken)
    {
        if (fixtures.Count == 0)
        {
            return;
        }

        var fixtureIds = fixtures.Select(fixture => fixture.Id).ToArray();
        var rows = await context.Set<FixtureAttachmentRef>()
            .AsNoTracking()
            .Where(row => fixtureIds.AsEnumerable().Contains(row.FixtureId))
            .OrderBy(row => row.LegIndex)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var fixture in fixtures)
        {
            var attachments = rows
                .Where(row => row.FixtureId == fixture.Id)
                .OrderBy(row => row.LegIndex)
                .Select(row => new MatchAttachment(row.MatchId, row.LegIndex));
            StageOrderedCollectionsAccessor.ReplaceAttachments(fixture, attachments);
        }
    }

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
            await ApplyDrawSortOrderAsync(draws, cancellationToken).ConfigureAwait(false);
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

        if (missing.Count == 0)
        {
            await ApplyDrawSortOrderAsync([.. result.Values], cancellationToken).ConfigureAwait(false);
            return result;
        }

        var rows = await context.Set<StageDraws>()
            .Include(candidate => candidate.Draws)
            .Where(candidate => missing.Contains(candidate.Id))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var row in rows)
        {
            result[row.Id] = row;
        }

        await ApplyDrawSortOrderAsync([.. result.Values], cancellationToken).ConfigureAwait(false);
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
            await ApplyPenaltySortOrderAsync(penalties, cancellationToken).ConfigureAwait(false);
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

        await ApplyPenaltySortOrderAsync(rows, cancellationToken).ConfigureAwait(false);
        return rows.ToDictionary(row => row.Id);
    }

    /// <inheritdoc />
    public void AddStandingPenalties(StageStandingPenalties penalties)
    {
        ArgumentNullException.ThrowIfNull(penalties);
        context.Set<StageStandingPenalties>().Add(penalties);
    }

    private Task ApplyDrawSortOrderAsync(StageDraws stageDraws, CancellationToken cancellationToken) =>
        ApplyDrawSortOrderAsync([stageDraws], cancellationToken);

    private async Task ApplyDrawSortOrderAsync(
        List<StageDraws> stageDrawsCollection,
        CancellationToken cancellationToken)
    {
        if (stageDrawsCollection.Count == 0)
        {
            return;
        }

        if (!stageDrawsCollection.Any(stageDraws => StageOrderedCollectionsAccessor.GetDraws(stageDraws).Count > 1))
        {
            return;
        }

        var drawIds = stageDrawsCollection
            .SelectMany(StageOrderedCollectionsAccessor.GetDraws)
            .Select(draw => draw.Id)
            .Distinct()
            .ToArray();
        if (drawIds.Length == 0)
        {
            return;
        }

        var sortOrders = await context.Set<Draw>()
            .AsNoTracking()
            .Where(draw => drawIds.Contains(draw.Id))
            .Select(draw => new { draw.Id, SortOrder = EF.Property<int>(draw, "SortOrder") })
            .ToDictionaryAsync(row => row.Id, row => row.SortOrder, cancellationToken)
            .ConfigureAwait(false);

        foreach (var stageDraws in stageDrawsCollection)
        {
            var ordered = StageOrderedCollectionsAccessor.GetDraws(stageDraws)
                .OrderBy(draw => sortOrders.GetValueOrDefault(draw.Id, int.MaxValue))
                .ToList();
            StageOrderedCollectionsAccessor.ReorderDraws(stageDraws, ordered);
        }
    }

    private Task ApplyPenaltySortOrderAsync(
        StageStandingPenalties penalties,
        CancellationToken cancellationToken) =>
        ApplyPenaltySortOrderAsync([penalties], cancellationToken);

    private async Task ApplyPenaltySortOrderAsync(
        List<StageStandingPenalties> penaltiesCollection,
        CancellationToken cancellationToken)
    {
        if (penaltiesCollection.Count == 0)
        {
            return;
        }

        if (!penaltiesCollection.Any(penalties => StageOrderedCollectionsAccessor.GetPenalties(penalties).Count > 1))
        {
            return;
        }

        var penaltyIds = penaltiesCollection
            .SelectMany(StageOrderedCollectionsAccessor.GetPenalties)
            .Select(penalty => penalty.Id)
            .Distinct()
            .ToArray();
        if (penaltyIds.Length == 0)
        {
            return;
        }

        var sortOrders = await context.Set<Penalty>()
            .AsNoTracking()
            .Where(penalty => penaltyIds.Contains(penalty.Id))
            .Select(penalty => new { penalty.Id, SortOrder = EF.Property<int>(penalty, "SortOrder") })
            .ToDictionaryAsync(row => row.Id, row => row.SortOrder, cancellationToken)
            .ConfigureAwait(false);

        foreach (var penalties in penaltiesCollection)
        {
            var ordered = StageOrderedCollectionsAccessor.GetPenalties(penalties)
                .OrderBy(penalty => sortOrders.GetValueOrDefault(penalty.Id, int.MaxValue))
                .ToList();
            StageOrderedCollectionsAccessor.ReorderPenalties(penalties, ordered);
        }
    }

    private async Task<(
        Dictionary<RoundId, int> Rounds,
        Dictionary<MatchdayId, int> Matchdays,
        Dictionary<FixtureId, int> Fixtures)> LoadStructureChildSortOrdersAsync(
        RoundId[] roundIds,
        MatchdayId[] matchdayIds,
        FixtureId[] fixtureIds,
        CancellationToken cancellationToken)
    {
        if (roundIds.Length == 0 && matchdayIds.Length == 0 && fixtureIds.Length == 0)
        {
            return ([], [], []);
        }

        if (!context.Database.IsRelational())
        {
            return await LoadStructureChildSortOrdersWithEfAsync(
                    roundIds,
                    matchdayIds,
                    fixtureIds,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        var roundGuids = roundIds.Select(id => id.Value).ToArray();
        var matchdayGuids = matchdayIds.Select(id => id.Value).ToArray();
        var fixtureGuids = fixtureIds.Select(id => id.Value).ToArray();

        var rows = await context.Database
            .SqlQueryRaw<StructureChildSortOrderRow>(
                """
                SELECT r.id AS "Id", r.sort_order AS "SortOrder", 0 AS "Kind"
                FROM rounds AS r
                WHERE r.id = ANY ({0})
                UNION ALL
                SELECT m.id, m.sort_order, 1
                FROM matchdays AS m
                WHERE m.id = ANY ({1})
                UNION ALL
                SELECT f.id, f.sort_order, 2
                FROM fixtures AS f
                WHERE f.id = ANY ({2})
                """,
                roundGuids,
                matchdayGuids,
                fixtureGuids)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var roundSortOrders = new Dictionary<RoundId, int>(roundIds.Length);
        var matchdaySortOrders = new Dictionary<MatchdayId, int>(matchdayIds.Length);
        var fixtureSortOrders = new Dictionary<FixtureId, int>(fixtureIds.Length);
        foreach (var row in rows)
        {
            switch (row.Kind)
            {
                case 0:
                    roundSortOrders[new RoundId(row.Id)] = row.SortOrder;
                    break;
                case 1:
                    matchdaySortOrders[new MatchdayId(row.Id)] = row.SortOrder;
                    break;
                case 2:
                    fixtureSortOrders[new FixtureId(row.Id)] = row.SortOrder;
                    break;
            }
        }

        return (roundSortOrders, matchdaySortOrders, fixtureSortOrders);
    }

    private async Task<(
        Dictionary<RoundId, int> Rounds,
        Dictionary<MatchdayId, int> Matchdays,
        Dictionary<FixtureId, int> Fixtures)> LoadStructureChildSortOrdersWithEfAsync(
        RoundId[] roundIds,
        MatchdayId[] matchdayIds,
        FixtureId[] fixtureIds,
        CancellationToken cancellationToken)
    {
        var roundSortOrders = roundIds.Length == 0
            ? []
            : await context.Set<Round>()
                .AsNoTracking()
                .Where(round => roundIds.Contains(round.Id))
                .Select(round => new { round.Id, SortOrder = EF.Property<int>(round, "SortOrder") })
                .ToDictionaryAsync(row => row.Id, row => row.SortOrder, cancellationToken)
                .ConfigureAwait(false);

        var matchdaySortOrders = matchdayIds.Length == 0
            ? []
            : await context.Set<Matchday>()
                .AsNoTracking()
                .Where(matchday => matchdayIds.Contains(matchday.Id))
                .Select(matchday => new { matchday.Id, SortOrder = EF.Property<int>(matchday, "SortOrder") })
                .ToDictionaryAsync(row => row.Id, row => row.SortOrder, cancellationToken)
                .ConfigureAwait(false);

        var fixtureSortOrders = fixtureIds.Length == 0
            ? []
            : await context.Set<Fixture>()
                .AsNoTracking()
                .Where(fixture => fixtureIds.Contains(fixture.Id))
                .Select(fixture => new { fixture.Id, SortOrder = EF.Property<int>(fixture, "SortOrder") })
                .ToDictionaryAsync(row => row.Id, row => row.SortOrder, cancellationToken)
                .ConfigureAwait(false);

        return (roundSortOrders, matchdaySortOrders, fixtureSortOrders);
    }

    private sealed class StructureChildSortOrderRow
    {
        public Guid Id { get; init; }

        public int SortOrder { get; init; }

        public int Kind { get; init; }
    }
}
