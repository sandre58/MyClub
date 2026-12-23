// -----------------------------------------------------------------------
// <copyright file="IAggregateRoot.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Common;

/// <summary>
/// Non-generic contract for aggregate roots that collect domain events until persistence.
/// </summary>
public interface IAggregateRoot
{
    /// <summary>
    /// Gets the uncommitted domain events in raise order (FIFO).
    /// </summary>
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }

    /// <summary>
    /// Clears the in-memory event buffer after the events have been persisted.
    /// </summary>
    void ClearDomainEvents();
}
