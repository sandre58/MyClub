// -----------------------------------------------------------------------
// <copyright file="20261223062100_AddOutboxMessages.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MyClub.PlayUp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223062100_AddOutboxMessages : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "outbox_messages",
            columns: table => new
            {
                position = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                event_id = table.Column<Guid>(type: "uuid", nullable: false),
                occurred_on = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                event_type = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                aggregate_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                aggregate_id = table.Column<Guid>(type: "uuid", nullable: false),
                competition_id = table.Column<Guid>(type: "uuid", nullable: true),
                payload = table.Column<string>(type: "jsonb", nullable: false),
                processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                attempt_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                last_error = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_outbox_messages", x => x.position);
            });

        migrationBuilder.CreateIndex(
            name: "ix_outbox_messages_aggregate_position",
            table: "outbox_messages",
            columns: new[] { "aggregate_type", "aggregate_id", "position" });

        migrationBuilder.CreateIndex(
            name: "ix_outbox_messages_competition_position",
            table: "outbox_messages",
            columns: new[] { "competition_id", "position" });

        migrationBuilder.CreateIndex(
            name: "ix_outbox_messages_occurred_on",
            table: "outbox_messages",
            column: "occurred_on");

        migrationBuilder.CreateIndex(
            name: "ix_outbox_messages_unprocessed",
            table: "outbox_messages",
            column: "position",
            filter: "processed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ux_outbox_messages_event_id",
            table: "outbox_messages",
            column: "event_id",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "outbox_messages");
    }
}
