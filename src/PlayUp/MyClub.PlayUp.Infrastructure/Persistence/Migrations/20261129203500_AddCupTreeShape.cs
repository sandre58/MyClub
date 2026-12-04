using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyClub.PlayUp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261129203500_AddCupTreeShape : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "cup_shape",
            table: "stages",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "is_third_place",
            table: "stage_bracket_pairs",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "round_number",
            table: "stage_bracket_pairs",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.Sql(
            """
            ALTER TABLE stage_bracket_pairs ALTER COLUMN round_number DROP DEFAULT;
            """);

        migrationBuilder.AddColumn<string>(
            name: "slot_a_feed",
            table: "stage_bracket_pairs",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "slot_b_feed",
            table: "stage_bracket_pairs",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "cup_shape",
            table: "stages");

        migrationBuilder.DropColumn(
            name: "is_third_place",
            table: "stage_bracket_pairs");

        migrationBuilder.DropColumn(
            name: "round_number",
            table: "stage_bracket_pairs");

        migrationBuilder.DropColumn(
            name: "slot_a_feed",
            table: "stage_bracket_pairs");

        migrationBuilder.DropColumn(
            name: "slot_b_feed",
            table: "stage_bracket_pairs");
    }
}
