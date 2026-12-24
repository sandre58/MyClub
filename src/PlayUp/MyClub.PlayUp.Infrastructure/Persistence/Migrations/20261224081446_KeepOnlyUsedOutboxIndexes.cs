using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyClub.PlayUp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261224081446_KeepOnlyUsedOutboxIndexes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_outbox_messages_aggregate_position",
            table: "outbox_messages");

        migrationBuilder.DropIndex(
            name: "ix_outbox_messages_competition_position",
            table: "outbox_messages");

        migrationBuilder.DropIndex(
            name: "ix_outbox_messages_unprocessed",
            table: "outbox_messages");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "ix_outbox_messages_aggregate_position",
            table: "outbox_messages",
            columns: new[] { "aggregate_type", "aggregate_id", "position" });

        migrationBuilder.CreateIndex(
            name: "ix_outbox_messages_competition_position",
            table: "outbox_messages",
            columns: new[] { "competition_id", "position" });

        migrationBuilder.CreateIndex(
            name: "ix_outbox_messages_unprocessed",
            table: "outbox_messages",
            column: "position",
            filter: "processed_at IS NULL");
    }
}
