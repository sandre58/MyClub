using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyClub.PlayUp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222151944_AddStageDraws : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_draws_stages_stage_id",
            table: "draws");

        migrationBuilder.CreateTable(
            name: "stage_draws",
            columns: table => new
            {
                stage_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_stage_draws", x => x.stage_id);
                table.ForeignKey(
                    name: "FK_stage_draws_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        // Data step: one draws owner per stage that already has draws. Draw rows are not changed.
        migrationBuilder.Sql(
            "INSERT INTO stage_draws (stage_id) SELECT DISTINCT stage_id FROM draws;");

        migrationBuilder.AddForeignKey(
            name: "FK_draws_stage_draws_stage_id",
            table: "draws",
            column: "stage_id",
            principalTable: "stage_draws",
            principalColumn: "stage_id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_draws_stage_draws_stage_id",
            table: "draws");

        migrationBuilder.DropTable(
            name: "stage_draws");

        migrationBuilder.AddForeignKey(
            name: "FK_draws_stages_stage_id",
            table: "draws",
            column: "stage_id",
            principalTable: "stages",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);
    }
}
