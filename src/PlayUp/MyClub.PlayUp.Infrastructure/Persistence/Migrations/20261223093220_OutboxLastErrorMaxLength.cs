using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyClub.PlayUp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223093220_OutboxLastErrorMaxLength : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "last_error",
            table: "outbox_messages",
            type: "character varying(4096)",
            maxLength: 4096,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "text",
            oldNullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "last_error",
            table: "outbox_messages",
            type: "text",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(4096)",
            oldMaxLength: 4096,
            oldNullable: true);
    }
}
