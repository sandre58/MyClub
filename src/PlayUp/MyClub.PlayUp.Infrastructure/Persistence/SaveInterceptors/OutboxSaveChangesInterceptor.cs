// -----------------------------------------------------------------------
// <copyright file="OutboxSaveChangesInterceptor.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence.Outbox;

namespace MyClub.PlayUp.Infrastructure.Persistence.SaveInterceptors;

/// <summary>
/// Collects aggregate domain events into <c>outbox_messages</c> in the same SaveChanges unit of work.
/// </summary>
internal sealed class OutboxSaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly OutboxWriteScope _scope;
    private readonly List<IAggregateRoot> _collectedRoots = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="OutboxSaveChangesInterceptor"/> class.
    /// </summary>
    /// <param name="scope">The scoped outbox write state.</param>
    public OutboxSaveChangesInterceptor(OutboxWriteScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        _scope = scope;
        _scope.Enable();
    }

    /// <inheritdoc />
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Collect(eventData.Context);
        return result;
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Collect(eventData.Context);
        return ValueTask.FromResult(result);
    }

    /// <inheritdoc />
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        ClearCollected();
        return result;
    }

    /// <inheritdoc />
    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        ClearCollected();
        return ValueTask.FromResult(result);
    }

    /// <inheritdoc />
    public override void SaveChangesFailed(DbContextErrorEventData eventData) => Fault(eventData.Context);

    /// <inheritdoc />
    public override Task SaveChangesFailedAsync(
        DbContextErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Fault(eventData.Context);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public override void SaveChangesCanceled(DbContextEventData eventData) => Fault(eventData.Context);

    /// <inheritdoc />
    public override Task SaveChangesCanceledAsync(
        DbContextEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Fault(eventData.Context);
        return Task.CompletedTask;
    }

    private static Guid? FindTrackedStageCompetitionId(DbContext context, StageId stageId)
    {
        foreach (var entry in context.ChangeTracker.Entries<Stage>())
        {
            if (entry.Entity.Id.Equals(stageId))
            {
                return entry.Entity.CompetitionId.Value;
            }
        }

        return null;
    }

    private static Guid ResolveAggregateId(object entity) =>
        entity switch
        {
            Competition competition => competition.Id.Value,
            Match match => match.Id.Value,
            Stage stage => stage.Id.Value,
            StageDraws draws => draws.Id.Value,
            StageStandingPenalties penalties => penalties.Id.Value,
            StageSchedule schedule => schedule.Id.Value,
            _ => throw new InvalidOperationException(
                $"Unsupported aggregate root '{entity.GetType().FullName}' for outbox collection."),
        };

    private void Collect(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        _scope.ThrowIfFaulted();
        _collectedRoots.Clear();

        foreach (var entry in context.ChangeTracker.Entries().ToArray())
        {
            if (entry.Entity is not IAggregateRoot root || entry.State == EntityState.Detached)
            {
                continue;
            }

            if (root.DomainEvents.Count == 0)
            {
                continue;
            }

            _collectedRoots.Add(root);
            var aggregateType = entry.Entity.GetType().Name;
            var aggregateId = ResolveAggregateId(entry.Entity);
            var competitionId = ResolveCompetitionId(context, entry.Entity);

            foreach (var domainEvent in root.DomainEvents)
            {
                var mapped = OutboxEventRegistry.Map(domainEvent);
                context.Set<OutboxMessage>().Add(new OutboxMessage
                {
                    EventId = Guid.CreateVersion7(),
                    OccurredOn = domainEvent.OccurredOn,
                    EventType = mapped.EventType,
                    AggregateType = aggregateType,
                    AggregateId = aggregateId,
                    CompetitionId = competitionId,
                    Payload = OutboxJson.Serialize(mapped.Payload),
                });
            }
        }
    }

    private void ClearCollected()
    {
        foreach (var root in _collectedRoots)
        {
            root.ClearDomainEvents();
        }

        _collectedRoots.Clear();
    }

    private void Fault(DbContext? context)
    {
        _collectedRoots.Clear();
        if (context is not null)
        {
            _scope.Fault(context);
        }
    }

    private Guid? ResolveCompetitionId(DbContext context, object entity)
    {
        if (_scope.CompetitionId is { } scoped)
        {
            return scoped;
        }

        return entity switch
        {
            Competition competition => competition.Id.Value,
            Stage stage => stage.CompetitionId.Value,
            Match match => match.CompetitionId.Value,
            StageDraws draws => FindTrackedStageCompetitionId(context, draws.Id),
            StageStandingPenalties penalties => FindTrackedStageCompetitionId(context, penalties.Id),
            StageSchedule schedule => FindTrackedStageCompetitionId(context, schedule.Id),
            _ => null,
        };
    }
}
