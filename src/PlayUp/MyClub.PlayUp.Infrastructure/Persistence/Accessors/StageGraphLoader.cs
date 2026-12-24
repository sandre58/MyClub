// -----------------------------------------------------------------------
// <copyright file="StageGraphLoader.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence.Rows;

namespace MyClub.PlayUp.Infrastructure.Persistence.Accessors;

/// <summary>
/// Shared EF Core loading and hydration for the <see cref="Stage"/> aggregate graph.
/// </summary>
internal sealed class StageGraphLoader(PlayUpDbContext context)
{
    public static bool RequiresStructureHydration(StageReadCapabilities capabilities) =>
        capabilities.Profile >= StageLoadProfile.Structure;

    public static IQueryable<Stage> ApplyReadShape(IQueryable<Stage> query, StageReadCapabilities capabilities)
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

    public Task<Stage?> LoadByIdAsync(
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
                return Task.FromResult<Stage?>(tracked);
            }
        }

        var root = context.Set<Stage>().AsQueryable();
        if (!trackChanges)
        {
            root = root.AsNoTracking();
        }

        var query = ApplyReadShape(root.AsSplitQuery(), StageReadCapabilities.FromProfile(profile));
        return LoadSingleAsync(query, id, profile, cancellationToken);
    }

    public async Task HydrateOrderedCollectionsAsync(List<Stage> stages, CancellationToken cancellationToken)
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

    private async Task<Stage?> LoadSingleAsync(
        IQueryable<Stage> query,
        StageId id,
        StageLoadProfile profile,
        CancellationToken cancellationToken)
    {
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

    [SuppressMessage("ReSharper", "ClassNeverInstantiated.Local", Justification = "Instantiated by the runtime.")]
    [SuppressMessage("ReSharper", "UnusedAutoPropertyAccessor.Local", Justification = "Instantiated by the runtime.")]
    private sealed class StructureChildSortOrderRow
    {
        public Guid Id { get; init; }

        public int SortOrder { get; init; }

        public int Kind { get; init; }
    }
}
