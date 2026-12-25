// -----------------------------------------------------------------------
// <copyright file="TestPostgres.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Npgsql;
using Testcontainers.PostgreSql;

namespace MyClub.TestSupport;

/// <summary>
/// PostgreSQL server of an integration fixture. By default it is a Testcontainers container. When
/// <see cref="ServerVariable"/> holds a connection string, the fixture creates temporary databases on that server
/// instead, and drops them when <see cref="DeleteAsync"/> is called.
/// </summary>
internal sealed class TestPostgres
{
    public const string ServerVariable = "MYCLUB_TEST_POSTGRES";

    private const string DatabasePrefix = "myclub_test_";

    private readonly List<string> _databases = [];

    private PostgreSqlContainer? _container;
    private string? _adminConnectionString;
    private string? _connectionString;

    public static string? ServerConnectionString =>
        Environment.GetEnvironmentVariable(ServerVariable) is { } value && !string.IsNullOrWhiteSpace(value)
            ? value
            : null;

    /// <summary>Connection string of the fixture's main database.</summary>
    public string ConnectionString => _connectionString ?? throw NotStarted();

    /// <summary>Unpooled connection string used to create and drop databases.</summary>
    public string AdminConnectionString => _adminConnectionString ?? throw NotStarted();

    public async Task StartAsync()
    {
        if (ServerConnectionString is { } server)
        {
            _adminConnectionString = new NpgsqlConnectionStringBuilder(server) { Pooling = false }.ConnectionString;
            _connectionString = await CreateDatabaseAsync().ConfigureAwait(false);
            return;
        }

        // Build() already requires Docker, so the container is only declared when it is used.
        _container = new PostgreSqlBuilder("postgres:18").Build();
        await _container.StartAsync().ConfigureAwait(false);
        _connectionString = _container.GetConnectionString();
        _adminConnectionString = new NpgsqlConnectionStringBuilder(_connectionString) { Pooling = false }.ConnectionString;
    }

    /// <summary>Creates an empty database with a unique name.</summary>
    /// <returns>The connection string of the new database.</returns>
    public async Task<string> CreateDatabaseAsync()
    {
        var connectionString = ReserveDatabase();
        var name = new NpgsqlConnectionStringBuilder(connectionString).Database;
        await ExecuteAsync($"CREATE DATABASE \"{name}\"").ConfigureAwait(false);
        return connectionString;
    }

    /// <summary>
    /// Reserves a unique database name without creating the database, for a test that creates it through EF Core.
    /// </summary>
    /// <returns>The connection string of the future database.</returns>
    public string ReserveDatabase()
    {
        var name = DatabasePrefix + Guid.NewGuid().ToString("N");
        _databases.Add(name);
        var server = _container is null ? AdminConnectionString : _container.GetConnectionString();
        return new NpgsqlConnectionStringBuilder(server) { Database = name, Pooling = true }.ConnectionString;
    }

    /// <summary>Removes the container, or drops the databases created on the external server.</summary>
    /// <returns>A task that completes when the databases are gone.</returns>
    public async Task DeleteAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync().ConfigureAwait(false);
            return;
        }

        if (_adminConnectionString is null)
        {
            return;
        }

        foreach (var name in _databases)
        {
            // Copies made from a database carry its unique name as a prefix (seed snapshots).
            foreach (var copy in await ListCopiesAsync(name).ConfigureAwait(false))
            {
                await DropAsync(copy).ConfigureAwait(false);
            }

            await DropAsync(name).ConfigureAwait(false);
        }
    }

    private static InvalidOperationException NotStarted() => new("The PostgreSQL test server is not started.");

    private Task DropAsync(string name) => ExecuteAsync($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)");

    private async Task<List<string>> ListCopiesAsync(string name)
    {
        await using var connection = new NpgsqlConnection(AdminConnectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            "SELECT datname FROM pg_database WHERE starts_with(datname, @prefix)",
            connection);
        command.Parameters.AddWithValue("prefix", name + "_");

        var copies = new List<string>();
        await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            copies.Add(reader.GetString(0));
        }

        return copies;
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var dataSource = NpgsqlDataSource.Create(AdminConnectionString);
        await using var command = dataSource.CreateCommand(sql);
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }
}
