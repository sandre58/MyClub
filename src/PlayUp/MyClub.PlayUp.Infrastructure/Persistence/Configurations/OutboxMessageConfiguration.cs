// -----------------------------------------------------------------------
// <copyright file="OutboxMessageConfiguration.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyClub.PlayUp.Infrastructure.Persistence.Outbox;

namespace MyClub.PlayUp.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core mapping for transactional outbox rows.
/// </summary>
internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");
        builder.HasKey(message => message.Position);

        // Limit: position is IDENTITY at INSERT, not COMMIT — see OutboxConsumerReadingRule.
        builder.Property(message => message.Position)
            .HasColumnName("position")
            .UseIdentityAlwaysColumn();

        builder.Property(message => message.EventId)
            .HasColumnName("event_id")
            .HasColumnType("uuid")
            .IsRequired();
        builder.HasIndex(message => message.EventId)
            .IsUnique()
            .HasDatabaseName("ux_outbox_messages_event_id");

        builder.Property(message => message.OccurredOn)
            .HasColumnName("occurred_on")
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.HasIndex(message => message.OccurredOn)
            .HasDatabaseName("ix_outbox_messages_occurred_on");

        builder.Property(message => message.EventType)
            .HasColumnName("event_type")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(message => message.AggregateType)
            .HasColumnName("aggregate_type")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(message => message.AggregateId)
            .HasColumnName("aggregate_id")
            .HasColumnType("uuid")
            .IsRequired();
        builder.HasIndex(message => new { message.AggregateType, message.AggregateId, message.Position })
            .HasDatabaseName("ix_outbox_messages_aggregate_position");

        builder.Property(message => message.CompetitionId)
            .HasColumnName("competition_id")
            .HasColumnType("uuid")
            .IsRequired(false);
        builder.HasIndex(message => new { message.CompetitionId, message.Position })
            .HasDatabaseName("ix_outbox_messages_competition_position");

        builder.Property(message => message.Payload)
            .HasColumnName("payload")
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(message => message.ProcessedAt)
            .HasColumnName("processed_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired(false);
        builder.HasIndex(message => message.Position)
            .HasFilter("processed_at IS NULL")
            .HasDatabaseName("ix_outbox_messages_unprocessed");

        builder.Property(message => message.AttemptCount)
            .HasColumnName("attempt_count")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(message => message.LastError)
            .HasColumnName("last_error")
            .HasMaxLength(4096)
            .IsRequired(false);
    }
}
