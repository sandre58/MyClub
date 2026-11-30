using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyClub.PlayUp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261130181000_SlotsPerRoundEntryUnique : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "entry_uniqueness_group",
            table: "slots",
            type: "integer",
            nullable: false,
            defaultValue: -1);

        migrationBuilder.Sql(
            """
            UPDATE slots AS s
            SET entry_uniqueness_group = CASE
                WHEN s.slot_key LIKE 'PF-%' THEN 0
                WHEN s.slot_key ~ '^S[0-9]+$' THEN 1
                WHEN s.slot_key ~ '^T[0-9]+-' THEN substring(s.slot_key FROM '^T([0-9]+)-')::int
                ELSE -1
            END
            FROM stages AS st
            WHERE st.id = s.stage_id
              AND st.cup_shape IS NOT NULL;
            """);

        migrationBuilder.Sql(
            """
            DO $guard$
            DECLARE duplicate_count integer;
            BEGIN
                SELECT COUNT(*) INTO duplicate_count
                FROM (
                    SELECT stage_id, entry_uniqueness_group, entry_id
                    FROM slots
                    WHERE entry_id IS NOT NULL
                    GROUP BY stage_id, entry_uniqueness_group, entry_id
                    HAVING COUNT(*) > 1
                ) AS duplicates;

                IF duplicate_count > 0 THEN
                    RAISE EXCEPTION
                        'Cannot add AK_slots_stage_entry_group: % duplicate (stage_id, entry_uniqueness_group, entry_id) triples exist.',
                        duplicate_count;
                END IF;
            END
            $guard$;

            ALTER TABLE slots
            DROP CONSTRAINT IF EXISTS "AK_slots_stage_id_entry_id";

            ALTER TABLE slots
            ADD CONSTRAINT "AK_slots_stage_entry_group"
            UNIQUE (stage_id, entry_uniqueness_group, entry_id)
            DEFERRABLE INITIALLY DEFERRED;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DO $guard$
            DECLARE duplicate_count integer;
            BEGIN
                SELECT COUNT(*) INTO duplicate_count
                FROM (
                    SELECT stage_id, entry_id
                    FROM slots
                    WHERE entry_id IS NOT NULL
                    GROUP BY stage_id, entry_id
                    HAVING COUNT(*) > 1
                ) AS duplicates;

                IF duplicate_count > 0 THEN
                    RAISE EXCEPTION
                        'Cannot restore AK_slots_stage_id_entry_id: % duplicate (stage_id, entry_id) pairs exist among occupied slots.',
                        duplicate_count;
                END IF;
            END
            $guard$;

            ALTER TABLE slots
            DROP CONSTRAINT IF EXISTS "AK_slots_stage_entry_group";

            ALTER TABLE slots
            ADD CONSTRAINT "AK_slots_stage_id_entry_id"
            UNIQUE (stage_id, entry_id)
            DEFERRABLE INITIALLY DEFERRED;
            """);

        migrationBuilder.DropColumn(
            name: "entry_uniqueness_group",
            table: "slots");
    }
}
