// -----------------------------------------------------------------------
// <copyright file="DatabaseResetHostCompositionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-3")]
[Trait("Category", "Integration")]
public sealed class DatabaseResetHostCompositionTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public void Host_does_not_resolve_play_up_database_reset()
    {
        using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var scope = factory.Services.CreateScope();

        scope.ServiceProvider.GetService<IPlayUpDatabaseReset>().Should().BeNull();
    }
}
