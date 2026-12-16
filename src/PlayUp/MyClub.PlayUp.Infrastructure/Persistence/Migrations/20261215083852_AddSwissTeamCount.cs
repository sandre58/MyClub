using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyClub.PlayUp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261215083852_AddSwissTeamCount : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "swiss_team_count",
            table: "stages",
            type: "integer",
            nullable: true);

        // Kind 2 is not a draw kind on this model. Rows exist only on databases written by an unmerged branch.
        migrationBuilder.Sql("DELETE FROM draws WHERE kind = 2;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "swiss_team_count",
            table: "stages");

        migrationBuilder.Sql(
            """
            DELETE FROM slots
            WHERE stage_id IN (SELECT id FROM stages WHERE swiss_round_count IS NOT NULL);

            DELETE FROM stage_bracket_pairs
            WHERE stage_id IN (SELECT id FROM stages WHERE swiss_round_count IS NOT NULL);

            DELETE FROM stage_direct_assignments
            WHERE stage_id IN (SELECT id FROM stages WHERE swiss_round_count IS NOT NULL);

            DELETE FROM draws
            WHERE stage_id IN (SELECT id FROM stages WHERE swiss_round_count IS NOT NULL);

            UPDATE fixtures AS fixture
            SET bracket_pair_key = NULL
            WHERE fixture.bracket_pair_key IS NOT NULL
              AND (
                    fixture.matchday_id IN (
                        SELECT matchday.id
                        FROM matchdays AS matchday
                        WHERE matchday.stage_id IN (SELECT id FROM stages WHERE swiss_round_count IS NOT NULL))
                    OR fixture.round_id IN (
                        SELECT swiss_round.id
                        FROM rounds AS swiss_round
                        WHERE swiss_round.stage_id IN (SELECT id FROM stages WHERE swiss_round_count IS NOT NULL))
                  );
            """);
    }
}
