// -----------------------------------------------------------------------
// <copyright file="OutboxRetentionPurgePlanTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Data.Common;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.Persistence.Outbox;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

[Trait("Category", "Integration")]
public sealed class OutboxRetentionPurgePlanTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    public async Task InitializeAsync() => await _container.StartAsync().ConfigureAwait(false);

    public async Task DisposeAsync() => await _container.DisposeAsync().ConfigureAwait(false);

    [IntegrationTheory]
    [InlineData(null)]
    [InlineData(0L)]
    public async Task Purge_uses_the_occurred_on_index_when_statistics_overestimate_expired_rowsAsync(long? watermark)
    {
        var capture = new CaptureDeleteInterceptor();
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(
            _container.GetConnectionString(),
            options => options.AddInterceptors(capture));
        await using var provider = services.BuildServiceProvider(true);
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        await context.Database.MigrateAsync().ConfigureAwait(false);

        // Statistics taken while half of the rows were expired, then left stale after those rows are gone.
        var now = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero);
        var expired = now.AddDays(-40);
        var recent = now.AddDays(-2);
        await context.Database.ExecuteSqlRawAsync("ALTER TABLE outbox_messages SET (autovacuum_enabled = false)")
            .ConfigureAwait(false);
        await SeedAsync(context, expired, 20_000).ConfigureAwait(false);
        await SeedAsync(context, recent, 20_000).ConfigureAwait(false);
        await context.Database.ExecuteSqlRawAsync("ANALYZE outbox_messages").ConfigureAwait(false);
        await context.Database.ExecuteSqlAsync($"DELETE FROM outbox_messages WHERE occurred_on < {now.AddDays(-30)}")
            .ConfigureAwait(false);

        var purge = new OutboxRetentionPurge(
            context,
            new PlayUpOutboxRetentionOptions { RetentionDays = 30, ConsumerWatermark = watermark });
        await purge.PurgeExpiredAsync(now).ConfigureAwait(false);

        var plan = await ExplainAsync(capture).ConfigureAwait(false);
        plan.Should().Contain("ix_outbox_messages_occurred_on");
    }

    private static Task<int> SeedAsync(PlayUpDbContext context, DateTimeOffset occurredOn, int count) =>
        context.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO outbox_messages (
                 event_id, occurred_on, event_type, aggregate_type, aggregate_id, competition_id, payload)
             SELECT gen_random_uuid(), {occurredOn}, 'playup.competition.created.v1', 'Competition',
                    gen_random_uuid(), NULL, jsonb_build_object()
             FROM generate_series(1, {count})
             """);

    private async Task<string> ExplainAsync(CaptureDeleteInterceptor capture)
    {
        await using var dataSource = NpgsqlDataSource.Create(_container.GetConnectionString());
        await using var command = dataSource.CreateCommand($"EXPLAIN {capture.CommandText}");
        command.Parameters.AddRange(capture.Parameters);

        var lines = new List<string>();
        await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            lines.Add(reader.GetString(0));
        }

        return string.Join('\n', lines);
    }

    private sealed class CaptureDeleteInterceptor : DbCommandInterceptor
    {
        public string CommandText { get; private set; } = string.Empty;

        public NpgsqlParameter[] Parameters { get; private set; } = [];

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            // The last DELETE wins: the purge statement runs after the arrange-step DELETE.
            if (!command.CommandText.StartsWith("DELETE FROM outbox_messages", StringComparison.Ordinal))
                return ValueTask.FromResult(result);
            CommandText = command.CommandText;
            Parameters = [.. command.Parameters.Cast<NpgsqlParameter>().Select(parameter => parameter.Clone())];

            return ValueTask.FromResult(result);
        }
    }
}
