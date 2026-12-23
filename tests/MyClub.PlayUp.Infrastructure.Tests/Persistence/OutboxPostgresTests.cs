// -----------------------------------------------------------------------
// <copyright file="OutboxPostgresTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Data.Common;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.Persistence.Outbox;
using MyClub.PlayUp.Infrastructure.Persistence.Repositories;
using MyClub.PlayUp.Infrastructure.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

[Collection("postgres")]
[Trait("Category", "Integration")]
public sealed class OutboxPostgresTests(PostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 14, 11, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task SaveChanges_writes_aggregate_and_outbox_atomicallyAsync()
    {
        using var scope = fixture.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var competition = Competition.Create(new CompetitionName("Outbox Atomic"), SampleRegulations.Standard(), _clock);

        new CompetitionRepository(context).Add(competition);
        await ((IUnitOfWork)context).SaveChangesAsync();

        competition.DomainEvents.Should().BeEmpty();
        var rows = await context.Set<OutboxMessage>().Where(row => row.CompetitionId == competition.Id.Value).ToListAsync();
        rows.Should().ContainSingle();
        rows[0].EventType.Should().Be("playup.competition.created.v1");
        rows[0].Payload.Should().NotContain("Outbox Atomic");
        (await new CompetitionRepository(context).GetByIdReadOnlyAsync(competition.Id)).Should().NotBeNull();
    }

    [IntegrationFact]
    public async Task Rollback_leaves_zero_outbox_rowsAsync()
    {
        var competition = Competition.Create(new CompetitionName("Outbox Rollback"), SampleRegulations.Standard(), _clock);

        using (var scope = fixture.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await unitOfWork
                .Awaiting(work =>
                    work.ExecuteExclusiveAsync(
                        competition.Id,
                        async cancellationToken =>
                        {
                            new CompetitionRepository(context).Add(competition);
                            await unitOfWork.SaveChangesAsync(cancellationToken);
                            throw new InvalidOperationException("force rollback");
                        }))
                .Should()
                .ThrowAsync<InvalidOperationException>()
                .WithMessage("force rollback");
        }

        using (var scope = fixture.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            (await context.Set<OutboxMessage>().CountAsync(row => row.CompetitionId == competition.Id.Value))
                .Should().Be(0);
            (await new CompetitionRepository(context).GetByIdReadOnlyAsync(competition.Id)).Should().BeNull();
        }
    }

    [IntegrationFact]
    public async Task Consecutive_commands_produce_strictly_increasing_positionsAsync()
    {
        var competition = Competition.Create(new CompetitionName("Outbox Order"), SampleRegulations.Standard(), _clock);

        using (var scope = fixture.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await unitOfWork.ExecuteExclusiveAsync(
                competition.Id,
                async cancellationToken =>
                {
                    var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
                    new CompetitionRepository(context).Add(competition);
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                });
        }

        using (var scope = fixture.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await unitOfWork.ExecuteExclusiveAsync(
                competition.Id,
                async cancellationToken =>
                {
                    var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
                    var loaded = await new CompetitionRepository(context).GetByIdForUpdateAsync(competition.Id, cancellationToken);
                    loaded.Should().NotBeNull();
                    loaded.Rename(new CompetitionName("Outbox Order 2"), _clock);
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                });
        }

        using (var scope = fixture.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            var positions = await context.Set<OutboxMessage>()
                .Where(row => row.CompetitionId == competition.Id.Value)
                .OrderBy(row => row.Position)
                .Select(row => row.Position)
                .ToListAsync();

            positions.Should().HaveCountGreaterThanOrEqualTo(2);
            positions.Should().BeInAscendingOrder();
            positions.Should().OnlyHaveUniqueItems();
            positions[^1].Should().BeGreaterThan(positions[0]);
        }
    }

    [IntegrationFact]
    public async Task SaveChanges_failure_clears_tracker_and_blocks_further_writesAsync()
    {
        using var scope = fixture.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var competition = Competition.Create(new CompetitionName("Outbox Fault"), SampleRegulations.Standard(), _clock);
        new CompetitionRepository(context).Add(competition);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var duplicate = Competition.Create(
            new CompetitionName("Outbox Fault 2"),
            SampleRegulations.Standard(),
            competition.Id,
            _clock);
        new CompetitionRepository(context).Add(duplicate);

        await context.Awaiting(c => c.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>();
        context.ChangeTracker.Entries().Should().BeEmpty();

        await context.Awaiting(c => c.SaveChangesAsync())
            .Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*cannot write after a failed*");
    }

    [IntegrationFact]
    public async Task SaveChanges_cancellation_clears_tracker_and_blocks_further_writesAsync()
    {
        using var scope = fixture.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var competition = Competition.Create(new CompetitionName("Outbox Cancel"), SampleRegulations.Standard(), _clock);
        new CompetitionRepository(context).Add(competition);

        var cancelled = new CancellationToken(canceled: true);
        await context
            .Awaiting(c => c.SaveChangesAsync(acceptAllChangesOnSuccess: true, cancelled))
            .Should()
            .ThrowAsync<OperationCanceledException>();
        context.ChangeTracker.Entries().Should().BeEmpty();

        await context.Awaiting(c => c.SaveChangesAsync(cancelled))
            .Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*cannot write after a failed*");
    }

    [IntegrationFact]
    public async Task Commit_failure_clears_tracker_and_blocks_further_writesAsync()
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(
            fixture.ConnectionString,
            options => options.AddInterceptors(new FailCommitInterceptor()));
        services.AddPlayUpOutbox();
        await using var provider = services.BuildServiceProvider(validateScopes: true);

        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        IUnitOfWork unitOfWork = context;
        var competition = Competition.Create(new CompetitionName("Outbox Commit"), SampleRegulations.Standard(), _clock);

        var act = async () => await unitOfWork.ExecuteExclusiveAsync(
            competition.Id,
            async cancellationToken =>
            {
                new CompetitionRepository(context).Add(competition);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            });

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("commit failed");
        context.ChangeTracker.Entries().Should().BeEmpty();

        var retry = async () => await context.SaveChangesAsync();
        await retry.Should().ThrowAsync<InvalidOperationException>().WithMessage("*cannot write after a failed*");
    }

    [IntegrationFact]
    public async Task Retention_purge_deletes_expired_rows_in_batches_and_keeps_recent_rowsAsync()
    {
        using var scope = fixture.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var now = new DateTimeOffset(2026, 12, 23, 0, 0, 0, TimeSpan.Zero);
        var expired = now.AddDays(-40);
        var recent = now.AddDays(-2);

        var expiredIds = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        foreach (var expiredId in expiredIds)
        {
            await InsertOutboxRowAsync(context, expired, expiredId);
        }

        var recentId = Guid.NewGuid();
        await InsertOutboxRowAsync(context, recent, recentId);

        var purge = new OutboxRetentionPurge(
            context,
            new PlayUpOutboxRetentionOptions { RetentionDays = 30, BatchSize = 2 });
        var deleted = await purge.PurgeExpiredAsync(now);

        deleted.Should().BeGreaterThanOrEqualTo(3);
        (await context.Set<OutboxMessage>().CountAsync(row => expiredIds.Contains(row.EventId))).Should().Be(0);
        (await context.Set<OutboxMessage>().CountAsync(row => row.OccurredOn < now.AddDays(-30))).Should().Be(0);
        (await context.Set<OutboxMessage>().AnyAsync(row => row.EventId == recentId)).Should().BeTrue();
    }

    [IntegrationFact]
    public async Task Retention_purge_with_consumer_watermark_keeps_unprocessed_rows_past_the_watermarkAsync()
    {
        using var scope = fixture.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var now = new DateTimeOffset(2026, 12, 23, 0, 0, 0, TimeSpan.Zero);
        var expired = now.AddDays(-40);

        var beforeWatermarkId = Guid.NewGuid();
        var afterWatermarkId = Guid.NewGuid();
        var processedPastWatermarkId = Guid.NewGuid();
        await InsertOutboxRowAsync(context, expired, beforeWatermarkId);
        await InsertOutboxRowAsync(context, expired, afterWatermarkId);
        await InsertOutboxRowAsync(context, expired, processedPastWatermarkId);

        var beforePosition = await PositionOfAsync(context, beforeWatermarkId);
        var afterPosition = await PositionOfAsync(context, afterWatermarkId);
        afterPosition.Should().BeGreaterThan(beforePosition);
        await context.Database.ExecuteSqlAsync(
            $"UPDATE outbox_messages SET processed_at = {now} WHERE event_id = {processedPastWatermarkId}");

        var purge = new OutboxRetentionPurge(
            context,
            new PlayUpOutboxRetentionOptions
            {
                RetentionDays = 30,
                BatchSize = 2,
                ConsumerWatermark = beforePosition
            });
        await purge.PurgeExpiredAsync(now);

        (await context.Set<OutboxMessage>().AnyAsync(row => row.EventId == beforeWatermarkId)).Should().BeFalse();
        (await context.Set<OutboxMessage>().AnyAsync(row => row.EventId == processedPastWatermarkId)).Should().BeFalse();
        (await context.Set<OutboxMessage>().AnyAsync(row => row.EventId == afterWatermarkId)).Should().BeTrue();
    }

    private static Task<long> PositionOfAsync(PlayUpDbContext context, Guid eventId) =>
        context.Set<OutboxMessage>().Where(row => row.EventId == eventId).Select(row => row.Position).SingleAsync();

    private static Task<int> InsertOutboxRowAsync(PlayUpDbContext context, DateTimeOffset occurredOn, Guid eventId) =>
        context.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO outbox_messages (
                 event_id, occurred_on, event_type, aggregate_type, aggregate_id, competition_id, payload)
             VALUES (
                 {eventId}, {occurredOn}, 'playup.competition.created.v1', 'Competition', {eventId}, {eventId}, jsonb_build_object())
             """);

    private sealed class FailCommitInterceptor : DbTransactionInterceptor
    {
        public override InterceptionResult TransactionCommitting(
            DbTransaction transaction,
            TransactionEventData eventData,
            InterceptionResult result) =>
            throw new InvalidOperationException("commit failed");

        public override ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction,
            TransactionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("commit failed");
    }
}
