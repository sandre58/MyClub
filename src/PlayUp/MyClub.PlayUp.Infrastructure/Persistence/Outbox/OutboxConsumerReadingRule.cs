// -----------------------------------------------------------------------
// <copyright file="OutboxConsumerReadingRule.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Infrastructure.Persistence.Outbox;

/// <summary>
/// How a future outbox consumer must use <see cref="OutboxMessage.Position"/> so no committed message is skipped.
/// </summary>
internal static class OutboxConsumerReadingRule
{
    /// <summary>
    /// Technical limit that forces this rule: <see cref="OutboxMessage.Position"/> comes from PostgreSQL
    /// <c>IDENTITY ALWAYS</c> on insert inside the transaction, not at commit time.
    /// </summary>
    public const string PositionLimit =
        "Position is allocated at INSERT (PostgreSQL IDENTITY), not at COMMIT; a higher position may become visible before a lower one when multiple competitions write under different locks.";

    /// <summary>
    /// Short name of the required cursor discipline.
    /// </summary>
    public const string Name = "Contiguous position cursor";

    /// <summary>
    /// Expected consumer behaviour (implementation out of scope until the first consumer exists).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Maintain <c>nextPosition</c> starting at the smallest unprocessed position on cold start.
    /// Fetch candidates with <c>WHERE processed_at IS NULL AND position &gt;= nextPosition ORDER BY position</c>.
    /// </para>
    /// <para>
    /// After successfully handling a row at <c>position</c>, advance <c>nextPosition</c> only along a
    /// contiguous run: the new value is one greater than the highest <c>position</c> processed in that
    /// run starting at the previous <c>nextPosition</c>. Do not set the cursor to the maximum position
    /// observed in a batch when a lower position is still missing from the table (uncommitted transaction).
    /// </para>
    /// <para>
    /// When the smallest fetchable <c>position</c> is greater than <c>nextPosition</c>, wait and retry; never skip
    /// ahead to higher positions. The retention purge watermark must follow the same contiguous rule when configured.
    /// </para>
    /// </remarks>
    public const string Rule =
        "Process in ascending position order; advance the read cursor only over contiguous processed positions; retry when the next expected position is not yet visible.";
}
