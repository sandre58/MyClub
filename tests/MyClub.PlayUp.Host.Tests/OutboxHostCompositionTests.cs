// -----------------------------------------------------------------------
// <copyright file="OutboxHostCompositionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MyClub.PlayUp.Infrastructure.Persistence.Outbox;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class OutboxHostCompositionTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public void Host_registers_outbox_purge_and_hosted_service()
    {
        using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var scope = factory.Services.CreateScope();

        scope.ServiceProvider.GetService<OutboxRetentionPurge>().Should().NotBeNull();
        factory.Services.GetServices<IHostedService>()
            .Should()
            .Contain(static service => service.GetType().Name == "OutboxRetentionHostedService");
    }
}
