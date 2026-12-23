using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyClub.PlayUp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222222423_RenameStageAffectationToManualEntries : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_stage_affectation_entries_stages_stage_id",
            table: "stage_affectation_entries");

        migrationBuilder.RenameTable(
            name: "stage_affectation_entries",
            newName: "stage_manual_entries");

        migrationBuilder.Sql(
            """
            ALTER TABLE stage_manual_entries
            RENAME CONSTRAINT "PK_stage_affectation_entries" TO "PK_stage_manual_entries";
            """);

        migrationBuilder.AddForeignKey(
            name: "FK_stage_manual_entries_stages_stage_id",
            table: "stage_manual_entries",
            column: "stage_id",
            principalTable: "stages",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_stage_manual_entries_stages_stage_id",
            table: "stage_manual_entries");

        migrationBuilder.Sql(
            """
            ALTER TABLE stage_manual_entries
            RENAME CONSTRAINT "PK_stage_manual_entries" TO "PK_stage_affectation_entries";
            """);

        migrationBuilder.RenameTable(
            name: "stage_manual_entries",
            newName: "stage_affectation_entries");

        migrationBuilder.AddForeignKey(
            name: "FK_stage_affectation_entries_stages_stage_id",
            table: "stage_affectation_entries",
            column: "stage_id",
            principalTable: "stages",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);
    }
}