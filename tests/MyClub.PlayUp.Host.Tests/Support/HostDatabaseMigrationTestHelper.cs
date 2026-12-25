// -----------------------------------------------------------------------
// <copyright file="HostDatabaseMigrationTestHelper.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using MyClub.Media.Infrastructure.DependencyInjection;
using MyClub.Media.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;

namespace MyClub.PlayUp.Host.Tests;

internal static class HostDatabaseMigrationTestHelper
{
    private static readonly string MediaStorageRoot = Path.Combine(
        Path.GetTempPath(),
        "myclub-media-host-migration-helper",
        Guid.CreateVersion7().ToString("N"));

    internal static async Task WithPlayUpOneMigrationBehindAsync(
        string connectionString,
        Func<Task> action)
    {
        Directory.CreateDirectory(MediaStorageRoot);
        try
        {
            var services = new ServiceCollection();
            services.AddPlayUpInfrastructure(connectionString);
            await using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();

            // Forgetting the latest history row makes it pending while the schema stays in place.
            var latest = context.Database.GetMigrations().Last();
            var history = context.GetService<IHistoryRepository>();
            await context.Database.ExecuteSqlRawAsync(history.GetDeleteScript(latest)).ConfigureAwait(false);
            try
            {
                await action().ConfigureAwait(false);
            }
            finally
            {
                var row = new HistoryRow(latest, ProductInfo.GetVersion());
                await context.Database.ExecuteSqlRawAsync(history.GetInsertScript(row)).ConfigureAwait(false);
            }
        }
        finally
        {
            if (Directory.Exists(MediaStorageRoot))
            {
                Directory.Delete(MediaStorageRoot, recursive: true);
            }
        }
    }

    internal static async Task WithPlayUpMigrationFromNewerVersionAsync(
        string connectionString,
        string migrationId,
        Func<Task> action)
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(connectionString);
        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var history = context.GetService<IHistoryRepository>();

        var row = new HistoryRow(migrationId, ProductInfo.GetVersion());
        await context.Database.ExecuteSqlRawAsync(history.GetInsertScript(row)).ConfigureAwait(false);
        try
        {
            await action().ConfigureAwait(false);
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync(history.GetDeleteScript(migrationId)).ConfigureAwait(false);
        }
    }

    internal static async Task WithMediaSchemaUnmigratedAsync(
        string connectionString,
        Func<Task> action)
    {
        Directory.CreateDirectory(MediaStorageRoot);
        try
        {
            var services = new ServiceCollection();
            services.AddMediaInfrastructure(connectionString, MediaStorageRoot);
            await using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
            try
            {
                await context.Database.ExecuteSqlRawAsync("DROP SCHEMA IF EXISTS media CASCADE;")
                    .ConfigureAwait(false);
                await action().ConfigureAwait(false);
            }
            finally
            {
                await context.Database.MigrateAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            if (Directory.Exists(MediaStorageRoot))
            {
                Directory.Delete(MediaStorageRoot, recursive: true);
            }
        }
    }
}
