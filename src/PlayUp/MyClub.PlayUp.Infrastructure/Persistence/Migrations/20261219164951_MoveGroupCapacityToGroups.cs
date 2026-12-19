using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyClub.PlayUp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261219164951_MoveGroupCapacityToGroups : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "capacity",
            table: "groups",
            type: "integer",
            nullable: true);

        migrationBuilder.Sql(
            """
            UPDATE groups AS grouped
            SET capacity = COALESCE(
                stages.places_per_group,
                GREATEST(
                    2,
                    (SELECT COUNT(*)::int FROM group_entries WHERE group_entries.group_id = grouped.id)))
            FROM stages
            WHERE stages.id = grouped.stage_id;
            """);

        migrationBuilder.AlterColumn<int>(
            name: "capacity",
            table: "groups",
            type: "integer",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "integer",
            oldNullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_groups_capacity",
            table: "groups",
            sql: "capacity >= 2");

        migrationBuilder.DropColumn(
            name: "places_per_group",
            table: "stages");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "places_per_group",
            table: "stages",
            type: "integer",
            nullable: true);

        migrationBuilder.Sql(
            """
            UPDATE stages
            SET places_per_group = grouped.capacity
            FROM (
                SELECT stage_id, MIN(capacity) AS capacity
                FROM groups
                GROUP BY stage_id
            ) AS grouped
            WHERE stages.id = grouped.stage_id;
            """);

        migrationBuilder.DropCheckConstraint(
            name: "CK_groups_capacity",
            table: "groups");

        migrationBuilder.DropColumn(
            name: "capacity",
            table: "groups");
    }
}
