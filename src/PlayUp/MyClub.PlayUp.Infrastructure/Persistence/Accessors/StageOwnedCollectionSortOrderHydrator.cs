// -----------------------------------------------------------------------
// <copyright file="StageOwnedCollectionSortOrderHydrator.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Infrastructure.Persistence.Accessors;

/// <summary>
/// Reorders owned collections on stage satellite aggregates from persisted <c>sort_order</c> columns.
/// </summary>
internal static class StageOwnedCollectionSortOrderHydrator
{
    public static Task HydrateDrawSortOrderAsync(
        PlayUpDbContext context,
        List<StageDraws> stageDrawsCollection,
        CancellationToken cancellationToken)
    {
        if (stageDrawsCollection.Count == 0)
        {
            return Task.CompletedTask;
        }

        if (!stageDrawsCollection.Any(stageDraws => StageOrderedCollectionsAccessor.GetDraws(stageDraws).Count > 1))
        {
            return Task.CompletedTask;
        }

        var drawIds = stageDrawsCollection
            .SelectMany(StageOrderedCollectionsAccessor.GetDraws)
            .Select(draw => draw.Id)
            .Distinct()
            .ToArray();
        if (drawIds.Length == 0)
        {
            return Task.CompletedTask;
        }

        return ApplyDrawSortOrderAsync(context, stageDrawsCollection, drawIds, cancellationToken);
    }

    public static Task HydratePenaltySortOrderAsync(
        PlayUpDbContext context,
        List<StageStandingPenalties> penaltiesCollection,
        CancellationToken cancellationToken)
    {
        if (penaltiesCollection.Count == 0)
        {
            return Task.CompletedTask;
        }

        if (!penaltiesCollection.Any(penalties => StageOrderedCollectionsAccessor.GetPenalties(penalties).Count > 1))
        {
            return Task.CompletedTask;
        }

        var penaltyIds = penaltiesCollection
            .SelectMany(StageOrderedCollectionsAccessor.GetPenalties)
            .Select(penalty => penalty.Id)
            .Distinct()
            .ToArray();
        if (penaltyIds.Length == 0)
        {
            return Task.CompletedTask;
        }

        return ApplyPenaltySortOrderAsync(context, penaltiesCollection, penaltyIds, cancellationToken);
    }

    private static async Task ApplyDrawSortOrderAsync(
        PlayUpDbContext context,
        List<StageDraws> stageDrawsCollection,
        DrawId[] drawIds,
        CancellationToken cancellationToken)
    {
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

    private static async Task ApplyPenaltySortOrderAsync(
        PlayUpDbContext context,
        List<StageStandingPenalties> penaltiesCollection,
        PenaltyId[] penaltyIds,
        CancellationToken cancellationToken)
    {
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
}
