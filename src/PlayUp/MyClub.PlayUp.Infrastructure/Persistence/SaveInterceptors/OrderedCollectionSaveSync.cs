// -----------------------------------------------------------------------
// <copyright file="OrderedCollectionSaveSync.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace MyClub.PlayUp.Infrastructure.Persistence.SaveInterceptors;

/// <summary>
/// Runs ordered-collection sync with a single upfront
/// <see cref="Microsoft.EntityFrameworkCore.ChangeTracking.ChangeTracker.DetectChanges" /> pass and
/// <see cref="Microsoft.EntityFrameworkCore.ChangeTracking.ChangeTracker.AutoDetectChangesEnabled" /> disabled so
/// <see cref="DbSet{TEntity}.Local" /> does not
/// re-scan the whole graph on every group or fixture.
/// </summary>
internal static class OrderedCollectionSaveSync
{
    internal static void Run(DbContext context, Action syncBody)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(syncBody);

        var tracker = context.ChangeTracker;
        var previousAutoDetect = tracker.AutoDetectChangesEnabled;
        try
        {
            tracker.AutoDetectChangesEnabled = false;
            tracker.DetectChanges();
            syncBody();
            tracker.DetectChanges();
        }
        finally
        {
            tracker.AutoDetectChangesEnabled = previousAutoDetect;
        }
    }
}
