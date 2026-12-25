// -----------------------------------------------------------------------
// <copyright file="SetupDatabaseTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.DevRunner.Setup;
using Xunit;

namespace MyClub.PlayUp.DevRunner.Tests;

[Trait("Category", "Integration")]
public sealed class SetupDatabaseTests : IAsyncLifetime
{
    private readonly TestPostgres _postgres = new();

    public Task InitializeAsync() => _postgres.StartAsync();

    public Task DisposeAsync() => _postgres.DeleteAsync();

    [IntegrationFact]
    public async Task Missing_database_is_created_onceAsync()
    {
        var connectionString = _postgres.ReserveDatabase();

        (await SetupDatabase.EnsureExistsAsync(connectionString)).Should().BeTrue();
        (await SetupDatabase.EnsureExistsAsync(connectionString)).Should().BeFalse();
    }
}
