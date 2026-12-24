// -----------------------------------------------------------------------
// <copyright file="OutboxMessage.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Infrastructure.Persistence.Outbox;

/// <summary>
/// Persisted domain event row in the transactional outbox.
/// </summary>
internal sealed class OutboxMessage
{
    /// <summary>
    /// Gets or sets the monotonic identity assigned by PostgreSQL at row insert inside the transaction.
    /// </summary>
    /// <remarks>
    /// Limit: <see cref="OutboxConsumerReadingRule.PositionLimit"/>
    /// Permanent gaps: <see cref="OutboxConsumerReadingRule.PermanentGapSources"/>
    /// Future consumers must follow <see cref="OutboxConsumerReadingRule.Rule"/> (<see cref="OutboxConsumerReadingRule.Name"/>).
    /// </remarks>
    public long Position { get; set; }

    /// <summary>
    /// Gets or sets the idempotency key generated at collection time.
    /// </summary>
    public Guid EventId { get; set; }

    /// <summary>
    /// Gets or sets the UTC occurrence timestamp from the domain event.
    /// </summary>
    public DateTimeOffset OccurredOn { get; set; }

    /// <summary>
    /// Gets or sets the versioned logical event type.
    /// </summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the aggregate type name.
    /// </summary>
    public string AggregateType { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the aggregate identity.
    /// </summary>
    public Guid AggregateId { get; set; }

    /// <summary>
    /// Gets or sets the owning competition identity when it can be resolved without an extra query.
    /// </summary>
    public Guid? CompetitionId { get; set; }

    /// <summary>
    /// Gets or sets the v1 JSON payload.
    /// </summary>
    public string Payload { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the consumer processing timestamp. Null until a consumer marks the row.
    /// </summary>
    public DateTimeOffset? ProcessedAt { get; set; }

    /// <summary>
    /// Gets or sets the consumer attempt counter.
    /// </summary>
    public int AttemptCount { get; set; }

    /// <summary>
    /// Gets or sets the consumer last processing error.
    /// </summary>
    public string? LastError { get; set; }
}
