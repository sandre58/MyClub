// -----------------------------------------------------------------------
// <copyright file="OutboxHostCompositionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.Persistence.Outbox;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-1")]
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

    [IntegrationFact]
    public async Task Host_startup_purges_expired_rows_and_keeps_recent_rowsAsync()
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(fixture.ConnectionString);
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var expiredId = Guid.NewGuid();
        var recentId = Guid.NewGuid();
        await InsertOutboxRowAsync(context, DateTimeOffset.UtcNow.AddDays(-40), expiredId);
        await InsertOutboxRowAsync(context, DateTimeOffset.UtcNow.AddDays(-2), recentId);

        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var elapsed = Stopwatch.StartNew();
        while (await OutboxRowExistsAsync(context, expiredId) && elapsed.Elapsed < TimeSpan.FromSeconds(30))
        {
            await Task.Delay(50);
        }

        (await OutboxRowExistsAsync(context, expiredId)).Should().BeFalse();
        (await OutboxRowExistsAsync(context, recentId)).Should().BeTrue();
    }

    private static Task<bool> OutboxRowExistsAsync(PlayUpDbContext context, Guid eventId) =>
        context.Database
            .SqlQuery<bool>($"""SELECT EXISTS (SELECT 1 FROM outbox_messages WHERE event_id = {eventId}) AS "Value" """)
            .SingleAsync();

    private static Task<int> InsertOutboxRowAsync(PlayUpDbContext context, DateTimeOffset occurredOn, Guid eventId) =>
        context.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO outbox_messages (
                 event_id, occurred_on, event_type, aggregate_type, aggregate_id, competition_id, payload)
             VALUES (
                 {eventId}, {occurredOn}, 'playup.competition.created.v1', 'Competition', {eventId}, {eventId}, jsonb_build_object())
             """);
}
