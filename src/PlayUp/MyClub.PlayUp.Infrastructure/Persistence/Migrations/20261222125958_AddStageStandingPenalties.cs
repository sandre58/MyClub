using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyClub.PlayUp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222125958_AddStageStandingPenalties : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_penalties_stages_stage_id",
            table: "penalties");

        migrationBuilder.CreateTable(
            name: "stage_standing_penalties",
            columns: table => new
            {
                stage_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_stage_standing_penalties", x => x.stage_id);
                table.ForeignKey(
                    name: "FK_stage_standing_penalties_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.Sql(
            "INSERT INTO stage_standing_penalties (stage_id) SELECT DISTINCT stage_id FROM penalties;");

        migrationBuilder.AddForeignKey(
            name: "FK_penalties_stage_standing_penalties_stage_id",
            table: "penalties",
            column: "stage_id",
            principalTable: "stage_standing_penalties",
            principalColumn: "stage_id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_penalties_stage_standing_penalties_stage_id",
            table: "penalties");

        migrationBuilder.DropTable(
            name: "stage_standing_penalties");

        migrationBuilder.AddForeignKey(
            name: "FK_penalties_stages_stage_id",
            table: "penalties",
            column: "stage_id",
            principalTable: "stages",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);
    }
}
