// -----------------------------------------------------------------------
// <copyright file="OutboxConsumerReadingRule.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Infrastructure.DependencyInjection;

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
    /// Why a missing <c>position</c> may never get a row (permanent gap).
    /// </summary>
    public const string PermanentGapSources =
        "A rolled-back transaction leaves no row but still consumes the IDENTITY value; retention purge deletes expired rows (including unprocessed rows at or below the configured watermark).";

    /// <summary>
    /// Short name of the required cursor discipline.
    /// </summary>
    public const string Name = "Contiguous position cursor with bounded gap skip";

    /// <summary>
    /// Minimum duration a gap observation must stay stable before <c>nextPosition</c> may advance across it.
    /// </summary>
    /// <remarks>
    /// Set to <see cref="PlayUpInfrastructureServiceCollectionExtensions.DefaultNpgsqlCommandTimeoutSeconds"/> because
    /// outbox rows are inserted during <c>SaveChanges</c> inside the same database transaction that must commit or
    /// roll back; a row invisible to other sessions therefore cannot legitimately outlast command timeout under
    /// normal Play'Up exclusive-write usage.
    /// </remarks>
    public static readonly TimeSpan GapSkipVisibilityGrace = TimeSpan.FromSeconds(
        PlayUpInfrastructureServiceCollectionExtensions.DefaultNpgsqlCommandTimeoutSeconds);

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
    /// <b>Transient gap (wait):</b> when no row exists at <c>nextPosition</c> but at least one unprocessed row has
    /// <c>position &gt; nextPosition</c>, the missing value may still be an uncommitted insert (higher positions
    /// committed first). Poll without advancing until either the row appears or the gap becomes skippable below.
    /// </para>
    /// <para>
    /// <b>Permanent gap (skip):</b> advance <c>nextPosition</c> by one across <c>nextPosition</c> only when, for at
    /// least <see cref="GapSkipVisibilityGrace"/>, all of the following held continuously:
    /// (1) <c>NOT EXISTS (SELECT 1 FROM outbox_messages WHERE position = nextPosition)</c> under the consumer's
    /// default committed-read isolation;
    /// (2) <c>MIN(position) FILTER (WHERE processed_at IS NULL) &gt; nextPosition</c> (work remains strictly above
    /// the gap);
    /// (3) the consumer is not skipping a row that became visible during the grace window — restart the grace timer
    /// whenever (1) or (2) becomes false or a row at <c>nextPosition</c> appears.
    /// Then treat the gap as one of <see cref="PermanentGapSources"/> and increment <c>nextPosition</c> without
    /// processing. Repeat until an unprocessed row exists at <c>nextPosition</c> or there is no unprocessed row
    /// above it.
    /// </para>
    /// <para>
    /// The retention purge <see cref="PlayUpOutboxRetentionOptions.ConsumerWatermark"/> must track the same contiguous
    /// frontier (processed positions and permanently skipped gaps). Unprocessed rows with
    /// <c>position &lt;= watermark</c> may be deleted when expired; the consumer must not lag behind
    /// <see cref="PlayUpOutboxRetentionOptions.RetentionDays"/> on positions it still intends to process.
    /// </para>
    /// </remarks>
    public const string Rule =
        "Process in ascending position order; advance only over contiguous processed positions; wait on gaps until GapSkipVisibilityGrace proves the missing position is permanently absent, then skip one position.";
}