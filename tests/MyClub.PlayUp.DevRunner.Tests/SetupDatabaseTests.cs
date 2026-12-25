// -----------------------------------------------------------------------
// <copyright file="SetupDatabaseTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.DevRunner.Setup;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace MyClub.PlayUp.DevRunner.Tests;

[Trait("Category", "Integration")]
public sealed class SetupDatabaseTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    [IntegrationFact]
    public async Task Missing_database_is_created_onceAsync()
    {
        var connectionString =
            new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = "setup_dev" }
                .ConnectionString;

        (await SetupDatabase.EnsureExistsAsync(connectionString)).Should().BeTrue();
        (await SetupDatabase.EnsureExistsAsync(connectionString)).Should().BeFalse();
    }
}
