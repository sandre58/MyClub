// -----------------------------------------------------------------------
// <copyright file="SetupDatabase.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Npgsql;

namespace MyClub.PlayUp.DevRunner.Setup;

/// <summary>
/// Creates a missing local database. Never drops or changes an existing one.
/// </summary>
internal static class SetupDatabase
{
    private const int RequiredMajorVersion = 18;

    /// <summary>
    /// Creates the database of the connection string when the server does not have it.
    /// </summary>
    /// <param name="connectionString">Connection string already accepted by <see cref="DevDatabaseGuard"/>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><see langword="true"/> when the database was created.</returns>
    public static async Task<bool> EnsureExistsAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var databaseName = builder.Database!;
        builder.Database = "postgres";
        builder.Pooling = false;

        var connection = new NpgsqlConnection(builder.ConnectionString);
        await using (connection.ConfigureAwait(false))
        {
            await OpenAsync(connection, builder, cancellationToken).ConfigureAwait(false);
            if (connection.PostgreSqlVersion.Major < RequiredMajorVersion)
            {
                throw new InvalidOperationException(
                    $"Setup refused: PostgreSQL {RequiredMajorVersion} is required, the server runs {connection.PostgreSqlVersion}.");
            }

            await using var exists = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = $1", connection);
            exists.Parameters.AddWithValue(databaseName);
            if (await exists.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is not null)
            {
                return false;
            }

            var quotedName = new NpgsqlCommandBuilder().QuoteIdentifier(databaseName);
#pragma warning disable CA2100
            await using var create = new NpgsqlCommand($"CREATE DATABASE {quotedName}", connection);
#pragma warning restore CA2100
            await create.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
    }

    private static async Task OpenAsync(
        NpgsqlConnection connection,
        NpgsqlConnectionStringBuilder builder,
        CancellationToken cancellationToken)
    {
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.InvalidPassword)
        {
            throw new InvalidOperationException(
                $"PostgreSQL rejected the password of user '{builder.Username}'. A server or Docker volume keeps the password it was initialised with: "
                + "put that one in '.env' and in the User Secrets. Nothing was changed.",
                exception);
        }
        catch (NpgsqlException exception) when (exception is not PostgresException)
        {
            throw new InvalidOperationException(
                $"PostgreSQL is not reachable on {builder.Host}:{builder.Port}. Start it, then run the setup again.",
                exception);
        }
    }
}
