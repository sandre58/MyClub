// -----------------------------------------------------------------------
// <copyright file="PlayUpDatabaseReset.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace MyClub.PlayUp.Infrastructure.Persistence;

/// <summary>
/// PostgreSQL reset via DROP DATABASE (FORCE) + CREATE + Migrate (callers must enforce workspace safety).
/// </summary>
public sealed class PlayUpDatabaseReset(IServiceScopeFactory scopeFactory) : IPlayUpDatabaseReset
{
    /// <inheritdoc />
    public async Task ResetAsync(CancellationToken cancellationToken = default)
    {
        string connectionString;
        var readScope = scopeFactory.CreateAsyncScope();
        await using (readScope.ConfigureAwait(false))
        {
            var context = readScope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            connectionString = context.Database.GetConnectionString()
                               ?? throw new InvalidOperationException("Missing Play'Up connection string.");
        }

        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var databaseName = builder.Database
                             ?? throw new InvalidOperationException("Missing PostgreSQL database name.");
        builder.Database = string.Equals(databaseName, "postgres", StringComparison.Ordinal)
            ? "template1"
            : "postgres";

        NpgsqlConnection.ClearAllPools();
        var admin = new NpgsqlConnection(builder.ConnectionString);
        await using (admin.ConfigureAwait(false))
        {
            await admin.OpenAsync(cancellationToken).ConfigureAwait(false);
#pragma warning disable CA2100, CA2007
            await using var command = new NpgsqlCommand(
                $"DROP DATABASE IF EXISTS \"{databaseName}\" WITH (FORCE); CREATE DATABASE \"{databaseName}\";",
                admin);
#pragma warning restore CA2007, CA2100
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        var migrateScope = scopeFactory.CreateAsyncScope();
        await using (migrateScope.ConfigureAwait(false))
        {
            var context = migrateScope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
