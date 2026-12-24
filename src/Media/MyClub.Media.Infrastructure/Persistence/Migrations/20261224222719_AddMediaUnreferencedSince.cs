using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyClub.Media.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261224222719_AddMediaUnreferencedSince : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "unreferenced_since",
            schema: "media",
            table: "media_items",
            type: "timestamp with time zone",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "unreferenced_since",
            schema: "media",
            table: "media_items");
    }
}
