using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyClub.PlayUp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222115821_AddStageSchedules : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_match_placements_stages_stage_id",
            table: "match_placements");

        migrationBuilder.CreateTable(
            name: "stage_schedules",
            columns: table => new
            {
                stage_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_stage_schedules", x => x.stage_id);
                table.ForeignKey(
                    name: "FK_stage_schedules_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        // Data step: one schedule owner per stage that already has placements. Placement rows are not changed.
        migrationBuilder.Sql(
            "INSERT INTO stage_schedules (stage_id) SELECT DISTINCT stage_id FROM match_placements;");

        migrationBuilder.AddForeignKey(
            name: "FK_match_placements_stage_schedules_stage_id",
            table: "match_placements",
            column: "stage_id",
            principalTable: "stage_schedules",
            principalColumn: "stage_id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_match_placements_stage_schedules_stage_id",
            table: "match_placements");

        migrationBuilder.DropTable(
            name: "stage_schedules");

        migrationBuilder.AddForeignKey(
            name: "FK_match_placements_stages_stage_id",
            table: "match_placements",
            column: "stage_id",
            principalTable: "stages",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);
    }
}
