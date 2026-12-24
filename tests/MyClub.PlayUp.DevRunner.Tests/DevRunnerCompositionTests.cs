// -----------------------------------------------------------------------
// <copyright file="DevRunnerCompositionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.DevRunner;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using Xunit;

namespace MyClub.PlayUp.DevRunner.Tests;

public sealed class DevRunnerCompositionTests
{
    private const string ConnectionString = "Host=127.0.0.1;Database=myclub_unconnected;Username=x;Password=x";

    [Fact]
    public void AddDevRunnerPlayUpDatabaseReset_registers_database_reset()
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(ConnectionString);
        services.AddDevRunnerPlayUpDatabaseReset();

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<IPlayUpDatabaseReset>().Should().BeOfType<PlayUpDatabaseReset>();
    }
}
