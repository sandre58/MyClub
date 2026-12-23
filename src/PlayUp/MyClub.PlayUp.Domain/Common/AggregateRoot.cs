// -----------------------------------------------------------------------
// <copyright file="AggregateRoot.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;

namespace MyClub.PlayUp.Domain.Common;

/// <summary>
/// Base type for aggregate roots. Collects domain events raised during a mutation in an in-memory FIFO buffer.
/// </summary>
/// <typeparam name="TId">The typed identifier of the aggregate.</typeparam>
/// <remarks>
/// Domain events are collected in memory and persisted atomically with the aggregate.
/// Aggregate state and invariants remain the source of truth for behaviour.
/// </remarks>
/// <param name="id">The aggregate identity.</param>
[DebuggerDisplay("{GetType().Name} {Id}")]
public abstract class AggregateRoot<TId>(TId id) : Entity<TId>(id), IAggregateRoot
    where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    /// <summary>
    /// Gets the uncommitted domain events in raise order (FIFO).
    /// </summary>
    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    /// <inheritdoc />
    IReadOnlyCollection<IDomainEvent> IAggregateRoot.DomainEvents => DomainEvents;

    /// <summary>
    /// Clears the in-memory event buffer after persistence or test assertions.
    /// </summary>
    public void ClearDomainEvents() => _domainEvents.Clear();

    /// <summary>
    /// Appends a domain event to the in-memory buffer until <see cref="ClearDomainEvents"/> or instance disposal.
    /// </summary>
    /// <param name="domainEvent">The event to raise.</param>
    protected void Raise(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        _domainEvents.Add(domainEvent);
    }
}
