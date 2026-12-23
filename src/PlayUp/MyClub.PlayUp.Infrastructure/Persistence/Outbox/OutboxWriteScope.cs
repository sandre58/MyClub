// -----------------------------------------------------------------------
// <copyright file="OutboxWriteScope.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Infrastructure.Persistence.Outbox;

/// <summary>
/// Scoped outbox write state: competition lock identity, enablement, and failure lockout.
/// </summary>
public sealed class OutboxWriteScope
{
    /// <summary>
    /// Gets a value indicating whether the outbox interceptor is active for this scope.
    /// </summary>
    public bool IsEnabled { get; private set; }

    /// <summary>
    /// Gets a value indicating whether a persistence failure made this scope unusable for writes.
    /// </summary>
    public bool IsFaulted { get; private set; }

    /// <summary>
    /// Gets the competition identity captured from <c>ExecuteExclusiveAsync</c>, if any.
    /// </summary>
    public Guid? CompetitionId { get; private set; }

    /// <summary>
    /// Marks the outbox interceptor as active for this scope.
    /// </summary>
    internal void Enable() => IsEnabled = true;

    /// <summary>
    /// Captures the competition identity for the current exclusive write.
    /// </summary>
    /// <param name="competitionId">The locked competition.</param>
    internal void BeginExclusiveWrite(CompetitionId competitionId) => CompetitionId = competitionId.Value;

    /// <summary>
    /// Clears the exclusive-write competition identity.
    /// </summary>
    internal void EndExclusiveWrite() => CompetitionId = null;

    /// <summary>
    /// Throws when a previous persistence failure locked this scope.
    /// </summary>
    internal void ThrowIfFaulted()
    {
        if (IsFaulted)
        {
            throw new InvalidOperationException(
                "This persistence scope cannot write after a failed SaveChanges or transaction commit.");
        }
    }

    /// <summary>
    /// Clears the change tracker and locks the scope after a persistence or commit failure.
    /// </summary>
    /// <param name="context">The faulted context.</param>
    internal void Fault(DbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!IsEnabled)
        {
            return;
        }

        context.ChangeTracker.Clear();
        IsFaulted = true;
    }
}
