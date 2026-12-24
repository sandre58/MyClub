// -----------------------------------------------------------------------
// <copyright file="KeepOnlyUsedOutboxIndexesMigrationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

[Trait("Category", "Integration")]
public sealed class KeepOnlyUsedOutboxIndexesMigrationTests : IAsyncLifetime
{
    private const string PreviousMigration = "20261223093220_OutboxLastErrorMaxLength";
    private const string TargetMigration = "20261224081446_KeepOnlyUsedOutboxIndexes";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    public async Task InitializeAsync() => await _container.StartAsync().ConfigureAwait(false);

    public async Task DisposeAsync() => await _container.DisposeAsync().ConfigureAwait(false);

    [IntegrationFact]
    public async Task Up_drops_the_unused_indexes_on_existing_messages_and_down_restores_themAsync()
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(_container.GetConnectionString());
        await using var provider = services.BuildServiceProvider(true);
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var migrator = context.Database.GetService<IMigrator>();
        await migrator.MigrateAsync(PreviousMigration).ConfigureAwait(false);

        var eventId = Guid.CreateVersion7();
        await InsertMessageAsync(context, eventId).ConfigureAwait(false);
        await InsertMessageAsync(context, Guid.CreateVersion7()).ConfigureAwait(false);
        var messagesBefore = await MessageRowsAsync(context).ConfigureAwait(false);
        var indexesBefore = await IndexDefinitionsAsync(context).ConfigureAwait(false);

        await migrator.MigrateAsync(TargetMigration).ConfigureAwait(false);

        (await IndexNamesAsync(context).ConfigureAwait(false)).Should().BeEquivalentTo(
            "PK_outbox_messages",
            "ix_outbox_messages_occurred_on",
            "ux_outbox_messages_event_id");
        (await MessageRowsAsync(context).ConfigureAwait(false)).Should().Equal(messagesBefore);
        (await context.Awaiting(c => InsertMessageAsync(c, eventId)).Should().ThrowAsync<PostgresException>().ConfigureAwait(false))
            .Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);

        await migrator.MigrateAsync(PreviousMigration).ConfigureAwait(false);

        (await IndexDefinitionsAsync(context).ConfigureAwait(false)).Should().Equal(indexesBefore);
        (await MessageRowsAsync(context).ConfigureAwait(false)).Should().Equal(messagesBefore);
    }

    private static Task<int> InsertMessageAsync(PlayUpDbContext context, Guid eventId) =>
        context.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO outbox_messages (
                 event_id, occurred_on, event_type, aggregate_type, aggregate_id, competition_id, payload)
             VALUES (
                 {eventId}, now(), 'playup.competition.created.v1', 'Competition', {eventId}, {eventId}, jsonb_build_object())
             """);

    private static Task<List<string>> MessageRowsAsync(PlayUpDbContext context) =>
        context.Database.SqlQuery<string>(
            $"""SELECT to_jsonb(m)::text AS "Value" FROM outbox_messages m ORDER BY m.position""").ToListAsync();

    private static Task<List<string>> IndexNamesAsync(PlayUpDbContext context) =>
        context.Database.SqlQuery<string>(
            $"""SELECT indexname::text AS "Value" FROM pg_indexes WHERE tablename = 'outbox_messages'""").ToListAsync();

    private static Task<List<string>> IndexDefinitionsAsync(PlayUpDbContext context) =>
        context.Database.SqlQuery<string>(
            $"""SELECT indexdef AS "Value" FROM pg_indexes WHERE tablename = 'outbox_messages' ORDER BY indexname""")
            .ToListAsync();
}
