// -----------------------------------------------------------------------
// <copyright file="StageOrderedCollectionsInterceptor.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence.Accessors;
using MyClub.PlayUp.Infrastructure.Persistence.Rows;

namespace MyClub.PlayUp.Infrastructure.Persistence.SaveInterceptors;

/// <summary>
/// Writes Domain list order into shadow <c>sort_order</c>, and syncs group_entries / fixture_attachments rows.
/// Domain remains the source of truth; Slots / DirectAssignments / MatchPlacements have natural keys and need no
/// sort_order sync.
/// Draw/Penalty sort_order sync is independent of Groups/Rounds/Matchdays/Fixtures (shared helper only).
/// </summary>
internal sealed class StageOrderedCollectionsInterceptor : SaveChangesInterceptor, IMaterializationInterceptor
{
    /// <inheritdoc />
    public object InitializedInstance(MaterializationInterceptionData materializationData, object entity)
    {
        if (entity is Stage stage)
        {
            // Entry() during materialization tracks the instance before EF does and leaves it detached.
            stage.RehydrateSwissTeamCount(materializationData.GetPropertyValue<int?>("SwissTeamCount"));
        }

        return entity;
    }

    /// <inheritdoc />
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Sync(eventData.Context);
        return result;
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Sync(eventData.Context);
        return ValueTask.FromResult(result);
    }

    /// <summary>
    /// Instances are stateless. EF caches its internal service provider by singleton-interceptor identity,
    /// and tests construct a new instance per context.
    /// </summary>
    public override bool Equals(object? obj) => obj is StageOrderedCollectionsInterceptor;

    /// <inheritdoc />
    public override int GetHashCode() => typeof(StageOrderedCollectionsInterceptor).GetHashCode();

    private static void Sync(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        OrderedCollectionSaveSync.Run(context, () => SyncCore(context));
    }

    private static void SyncCore(DbContext context)
    {
        var stages = context.ChangeTracker.Entries<Stage>()
            .Where(entry => entry.State is not (EntityState.Deleted or EntityState.Detached))
            .Select(entry => entry.Entity)
            .ToList();

        foreach (var penalties in context.ChangeTracker.Entries<StageStandingPenalties>()
                     .Where(entry => entry.State is not (EntityState.Deleted or EntityState.Detached))
                     .Select(entry => entry.Entity))
        {
            SyncSortOrder(context, StageOrderedCollectionsAccessor.GetPenalties(penalties));
        }

        foreach (var draws in context.ChangeTracker.Entries<StageDraws>()
                     .Where(entry => entry.State is not (EntityState.Deleted or EntityState.Detached))
                     .Select(entry => entry.Entity))
        {
            SyncSortOrder(context, StageOrderedCollectionsAccessor.GetDraws(draws));
        }

        foreach (var stage in stages)
        {
            var teamCount = context.Entry(stage).Property<int?>("SwissTeamCount");
            teamCount.CurrentValue = stage.SwissSettings?.TeamCount;

            SyncSortOrder(context, StageOrderedCollectionsAccessor.GetGroups(stage));
            SyncSortOrder(context, StageOrderedCollectionsAccessor.GetRounds(stage));
            SyncSortOrder(context, StageOrderedCollectionsAccessor.GetMatchdays(stage));

            // One query per stage for each row set, not one per group or fixture: a stage with dozens of
            // fixtures otherwise costs dozens of SELECTs on every SaveChanges that tracks it.
            var groupEntries = LoadPersistedRows<Group, GroupEntryRef, GroupId>(
                context,
                stage.Groups,
                group => group.Id,
                ids => row => ids.AsEnumerable().Contains(row.GroupId),
                row => row.GroupId);
            foreach (var group in stage.Groups)
            {
                SyncGroupEntries(context, group, groupEntries);
            }

            foreach (var round in stage.Rounds)
            {
                SyncSortOrder(context, StageOrderedCollectionsAccessor.GetRoundFixtures(round));
            }

            foreach (var matchday in stage.Matchdays)
            {
                SyncSortOrder(context, StageOrderedCollectionsAccessor.GetMatchdayFixtures(matchday));
            }

            var fixtures = EnumerateFixtures(stage).ToList();
            var attachments = LoadPersistedRows<Fixture, FixtureAttachmentRef, FixtureId>(
                context,
                fixtures,
                fixture => fixture.Id,
                ids => row => ids.AsEnumerable().Contains(row.FixtureId),
                row => row.FixtureId);
            foreach (var fixture in fixtures)
            {
                SyncAttachments(context, fixture, attachments);
            }
        }

        DeleteFixturesWithoutParent(context);
    }

    /// <summary>
    /// Domain <see cref="Stage.RemoveFixture"/> drops fixtures from Round/Matchday collections.
    /// EF would null both shadow FKs (optional), violating CK_fixtures_round_xor_matchday on PostgreSQL.
    /// Dematerialization and similar flows intend to delete the fixture row.
    /// </summary>
    private static void DeleteFixturesWithoutParent(DbContext context)
    {
        foreach (var entry in from entry in context.ChangeTracker.Entries<Fixture>().ToList()
                              where entry.State is not (EntityState.Deleted or EntityState.Detached)
                              let roundId = entry.Property<RoundId?>("round_id").CurrentValue
                              let matchdayId = entry.Property<MatchdayId?>("matchday_id").CurrentValue
                              where roundId is null && matchdayId is null
                              select entry)
        {
            context.Remove(entry.Entity);
        }
    }

    private static IEnumerable<Fixture> EnumerateFixtures(Stage stage) =>
        StageOrderedCollectionsAccessor.GetRounds(stage)
            .SelectMany(StageOrderedCollectionsAccessor.GetRoundFixtures)
            .Concat(
                StageOrderedCollectionsAccessor.GetMatchdays(stage)
                    .SelectMany(StageOrderedCollectionsAccessor.GetMatchdayFixtures));

    /// <summary>
    /// Loads (tracked) the stored rows of every owner already in the database, in one query. Added owners have no
    /// stored rows; detached and deleted owners are not synced.
    /// </summary>
    private static ILookup<TKey, TRow> LoadPersistedRows<TOwner, TRow, TKey>(
        DbContext context,
        IEnumerable<TOwner> owners,
        Func<TOwner, TKey> ownerKey,
        Func<TKey[], Expression<Func<TRow, bool>>> rowsOf,
        Func<TRow, TKey> rowKey)
        where TOwner : class
        where TRow : class
    {
        var ids = owners
            .Where(owner => context.Entry(owner).State is EntityState.Unchanged or EntityState.Modified)
            .Select(ownerKey)
            .ToArray();
        List<TRow> rows = ids.Length == 0 ? [] : [.. context.Set<TRow>().Where(rowsOf(ids))];
        return rows.ToLookup(rowKey);
    }

    private static void SyncSortOrder<TEntity>(DbContext context, IReadOnlyList<TEntity> items)
        where TEntity : class
    {
        for (var index = 0; index < items.Count; index++)
        {
            var owned = context.Entry(items[index]);
            if (owned.State is EntityState.Detached)
            {
                continue;
            }

            var sortOrder = owned.Property<int>("SortOrder");
            if (!Equals(sortOrder.CurrentValue, index))
            {
                sortOrder.CurrentValue = index;
            }
        }
    }

    private static void SyncGroupEntries(DbContext context, Group group, ILookup<GroupId, GroupEntryRef> persisted)
    {
        var groupEntry = context.Entry(group);
        if (groupEntry.State is EntityState.Detached or EntityState.Deleted)
        {
            return;
        }

        var desired = StageOrderedCollectionsAccessor.GetEntryIds(group);
        var existing = LoadExistingGroupEntries(context, groupEntry, group, persisted);

        foreach (var row in existing.Where(row => !desired.Contains(row.EntryId)))
        {
            context.Remove(row);
        }

        for (var index = 0; index < desired.Count; index++)
        {
            var entryId = desired[index];
            var row = existing.Find(candidate => candidate.EntryId == entryId);
            if (row is null)
            {
                context.Add(new GroupEntryRef { GroupId = group.Id, EntryId = entryId, SortOrder = index });
            }
            else if (row.SortOrder != index)
            {
                row.SortOrder = index;
            }
        }
    }

    private static List<GroupEntryRef> LoadExistingGroupEntries(
        DbContext context,
        EntityEntry<Group> groupEntry,
        Group group,
        ILookup<GroupId, GroupEntryRef> persisted)
    {
        var local = context.Set<GroupEntryRef>().Local
            .Where(row => row.GroupId == group.Id)
            .ToList();

        return groupEntry.State == EntityState.Added
            ? local
            : [.. persisted[group.Id]];
    }

    private static void SyncAttachments(
        DbContext context,
        Fixture fixture,
        ILookup<FixtureId, FixtureAttachmentRef> persisted)
    {
        var fixtureEntry = context.Entry(fixture);
        if (fixtureEntry.State is EntityState.Detached or EntityState.Deleted)
        {
            return;
        }

        var desired = StageOrderedCollectionsAccessor.GetAttachments(fixture);
        var existing = LoadExistingAttachments(context, fixtureEntry, fixture, persisted);

        foreach (var row in existing.Where(row => desired.All(attachment => attachment.LegIndex != row.LegIndex)))
        {
            context.Remove(row);
        }

        foreach (var attachment in desired)
        {
            var row = existing.Find(candidate => candidate.LegIndex == attachment.LegIndex);
            if (row is null)
            {
                context.Add(new FixtureAttachmentRef
                {
                    FixtureId = fixture.Id,
                    LegIndex = attachment.LegIndex,
                    MatchId = attachment.MatchId
                });
            }
            else if (!row.MatchId.Equals(attachment.MatchId))
            {
                row.MatchId = attachment.MatchId;
            }
        }
    }

    private static List<FixtureAttachmentRef> LoadExistingAttachments(
        DbContext context,
        EntityEntry<Fixture> fixtureEntry,
        Fixture fixture,
        ILookup<FixtureId, FixtureAttachmentRef> persisted)
    {
        var local = context.Set<FixtureAttachmentRef>().Local
            .Where(row => row.FixtureId == fixture.Id)
            .ToList();

        return fixtureEntry.State == EntityState.Added
            ? local
            : [.. persisted[fixture.Id]];
    }
}
