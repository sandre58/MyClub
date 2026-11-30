using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyClub.PlayUp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261129233550_AddCupTreeRoundNumber : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "cup_tree_round_number",
            table: "rounds",
            type: "integer",
            nullable: true);

        migrationBuilder.Sql(
            """
            WITH shaped AS (
                SELECT
                    s.id AS stage_id,
                    split_part(s.cup_shape, ':', 2)::int AS round_count,
                    (lower(split_part(s.cup_shape, ':', 3)) = 'true') AS third_enabled
                FROM stages AS s
                WHERE s.cup_shape IS NOT NULL
            ),
            ordered AS (
                SELECT
                    r.id AS round_id,
                    r.stage_id,
                    ROW_NUMBER() OVER (PARTITION BY r.stage_id ORDER BY r.sort_order) AS rn,
                    shaped.round_count,
                    shaped.third_enabled,
                    COUNT(*) OVER (PARTITION BY r.stage_id) AS total_rounds
                FROM rounds AS r
                INNER JOIN shaped ON shaped.stage_id = r.stage_id
            )
            UPDATE rounds AS target
            SET cup_tree_round_number = CASE
                WHEN ordered.third_enabled AND ordered.rn = ordered.total_rounds THEN 0
                WHEN ordered.rn <= ordered.round_count THEN ordered.rn
                ELSE NULL
            END
            FROM ordered
            WHERE target.id = ordered.round_id;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "cup_tree_round_number",
            table: "rounds");
    }
}
