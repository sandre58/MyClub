using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MyClub.PlayUp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261224102102_InitialPlayUp : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "competitions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                short_name = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true),
                logo_media_id = table.Column<Guid>(type: "uuid", nullable: true),
                scheduled_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                scheduled_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                regulation = table.Column<string>(type: "jsonb", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                completion_mode = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_competitions", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "outbox_messages",
            columns: table => new
            {
                position = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                event_id = table.Column<Guid>(type: "uuid", nullable: false),
                occurred_on = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                event_type = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                aggregate_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                aggregate_id = table.Column<Guid>(type: "uuid", nullable: false),
                competition_id = table.Column<Guid>(type: "uuid", nullable: true),
                payload = table.Column<string>(type: "jsonb", nullable: false),
                processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                attempt_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                last_error = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_outbox_messages", x => x.position);
            });

        migrationBuilder.CreateTable(
            name: "competition_entries",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                team_id = table.Column<Guid>(type: "uuid", nullable: false),
                display_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                short_name = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true),
                logo_media_id = table.Column<Guid>(type: "uuid", nullable: true),
                primary_color = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                secondary_color = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                status = table.Column<int>(type: "integer", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                competition_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_competition_entries", x => x.id);
                table.ForeignKey(
                    name: "FK_competition_entries_competitions_competition_id",
                    column: x => x.competition_id,
                    principalTable: "competitions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "stages",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                competition_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                stage_regulation = table.Column<string>(type: "jsonb", nullable: false),
                defaults_binding = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "{\"bound\": []}"),
                status = table.Column<int>(type: "integer", nullable: false),
                match_generation_format = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                swiss_round_count = table.Column<int>(type: "integer", nullable: true),
                cup_shape = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                swiss_team_count = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_stages", x => x.id);
                table.ForeignKey(
                    name: "FK_stages_competitions_competition_id",
                    column: x => x.competition_id,
                    principalTable: "competitions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "competition_entry_declared_members",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                display_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                role = table.Column<int>(type: "integer", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                entry_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_competition_entry_declared_members", x => x.id);
                table.ForeignKey(
                    name: "FK_competition_entry_declared_members_competition_entries_entr~",
                    column: x => x.entry_id,
                    principalTable: "competition_entries",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "competition_stage_refs",
            columns: table => new
            {
                competition_id = table.Column<Guid>(type: "uuid", nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_competition_stage_refs", x => new { x.competition_id, x.stage_id });
                table.ForeignKey(
                    name: "FK_competition_stage_refs_competitions_competition_id",
                    column: x => x.competition_id,
                    principalTable: "competitions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_competition_stage_refs_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "groups",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                capacity = table.Column<int>(type: "integer", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_groups", x => x.id);
                table.CheckConstraint("CK_groups_capacity", "capacity >= 2");
                table.ForeignKey(
                    name: "FK_groups_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "matchdays",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<int>(type: "integer", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_matchdays", x => x.id);
                table.ForeignKey(
                    name: "FK_matchdays_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "matches",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                competition_id = table.Column<Guid>(type: "uuid", nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                home_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                away_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                status = table.Column<int>(type: "integer", nullable: false),
                result = table.Column<string>(type: "jsonb", nullable: true),
                running_score = table.Column<string>(type: "jsonb", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_matches", x => x.id);
                table.ForeignKey(
                    name: "FK_matches_competitions_competition_id",
                    column: x => x.competition_id,
                    principalTable: "competitions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_matches_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "rounds",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                tie_format = table.Column<string>(type: "jsonb", nullable: true),
                cup_tree_round_number = table.Column<int>(type: "integer", nullable: true),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_rounds", x => x.id);
                table.ForeignKey(
                    name: "FK_rounds_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "slots",
            columns: table => new
            {
                slot_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                entry_uniqueness_group = table.Column<int>(type: "integer", nullable: false, defaultValue: -1),
                entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                resolution_provenance_kind = table.Column<int>(type: "integer", nullable: true),
                resolution_source_path_id = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                resolution_upstream_fingerprint = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_slots", x => new { x.stage_id, x.slot_key });
                table.ForeignKey(
                    name: "FK_slots_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "stage_bracket_pairs",
            columns: table => new
            {
                pair_key = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                slot_a_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                slot_b_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                round_number = table.Column<int>(type: "integer", nullable: false),
                is_third_place = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                slot_a_feed = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                slot_b_feed = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_stage_bracket_pairs", x => new { x.stage_id, x.pair_key });
                table.ForeignKey(
                    name: "FK_stage_bracket_pairs_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "stage_composition_entries",
            columns: table => new
            {
                entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                resolution_provenance_kind = table.Column<int>(type: "integer", nullable: true),
                resolution_source_path_id = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                resolution_upstream_fingerprint = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_stage_composition_entries", x => new { x.stage_id, x.entry_id });
                table.ForeignKey(
                    name: "FK_stage_composition_entries_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "stage_direct_assignments",
            columns: table => new
            {
                slot_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                entry_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_stage_direct_assignments", x => new { x.stage_id, x.slot_key });
                table.ForeignKey(
                    name: "FK_stage_direct_assignments_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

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

        migrationBuilder.CreateTable(
            name: "stage_form_path_resolutions",
            columns: table => new
            {
                path_fingerprint = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                entry_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_stage_form_path_resolutions", x => new { x.stage_id, x.path_fingerprint });
                table.ForeignKey(
                    name: "FK_stage_form_path_resolutions_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "stage_group_resolution_provenances",
            columns: table => new
            {
                group_id = table.Column<Guid>(type: "uuid", nullable: false),
                entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                resolution_provenance_kind = table.Column<int>(type: "integer", nullable: false),
                resolution_source_path_id = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                resolution_upstream_fingerprint = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_stage_group_resolution_provenances", x => new { x.stage_id, x.group_id, x.entry_id });
                table.ForeignKey(
                    name: "FK_stage_group_resolution_provenances_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "stage_manual_entries",
            columns: table => new
            {
                entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                resolution_provenance_kind = table.Column<int>(type: "integer", nullable: true),
                resolution_source_path_id = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                resolution_upstream_fingerprint = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_stage_manual_entries", x => new { x.stage_id, x.entry_id });
                table.ForeignKey(
                    name: "FK_stage_manual_entries_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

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

        migrationBuilder.CreateTable(
            name: "stage_swiss_byes",
            columns: table => new
            {
                round_index = table.Column<int>(type: "integer", nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                entry_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_stage_swiss_byes", x => new { x.stage_id, x.round_index });
                table.ForeignKey(
                    name: "FK_stage_swiss_byes_stages_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "group_entries",
            columns: table => new
            {
                group_id = table.Column<Guid>(type: "uuid", nullable: false),
                entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_group_entries", x => new { x.group_id, x.entry_id });
                table.ForeignKey(
                    name: "FK_group_entries_groups_group_id",
                    column: x => x.group_id,
                    principalTable: "groups",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "match_declared_participations",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                match_id = table.Column<Guid>(type: "uuid", nullable: false),
                side = table.Column<int>(type: "integer", nullable: false),
                composition_status = table.Column<int>(type: "integer", nullable: false),
                jersey_number = table.Column<int>(type: "integer", nullable: true),
                sort_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_match_declared_participations", x => new { x.match_id, x.id });
                table.ForeignKey(
                    name: "FK_match_declared_participations_matches_match_id",
                    column: x => x.match_id,
                    principalTable: "matches",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "match_recorded_disciplinary_events",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                member_id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<int>(type: "integer", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                match_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_match_recorded_disciplinary_events", x => x.id);
                table.ForeignKey(
                    name: "FK_match_recorded_disciplinary_events_matches_match_id",
                    column: x => x.match_id,
                    principalTable: "matches",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "match_recorded_goals",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                scorer_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                credited_side = table.Column<int>(type: "integer", nullable: false),
                assister_member_id = table.Column<Guid>(type: "uuid", nullable: true),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                match_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_match_recorded_goals", x => x.id);
                table.ForeignKey(
                    name: "FK_match_recorded_goals_matches_match_id",
                    column: x => x.match_id,
                    principalTable: "matches",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "match_recorded_substitutions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                side = table.Column<int>(type: "integer", nullable: false),
                out_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                in_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                match_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_match_recorded_substitutions", x => x.id);
                table.ForeignKey(
                    name: "FK_match_recorded_substitutions_matches_match_id",
                    column: x => x.match_id,
                    principalTable: "matches",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "fixtures",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                slot_a_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                slot_b_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                bracket_pair_key = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                matchday_id = table.Column<Guid>(type: "uuid", nullable: true),
                round_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_fixtures", x => x.id);
                table.CheckConstraint("CK_fixtures_round_xor_matchday", "(\"round_id\" IS NOT NULL AND \"matchday_id\" IS NULL) OR (\"round_id\" IS NULL AND \"matchday_id\" IS NOT NULL)");
                table.ForeignKey(
                    name: "FK_fixtures_matchdays_matchday_id",
                    column: x => x.matchday_id,
                    principalTable: "matchdays",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_fixtures_rounds_round_id",
                    column: x => x.round_id,
                    principalTable: "rounds",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "draws",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                inputs = table.Column<string>(type: "jsonb", nullable: true),
                inputs_intent = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                resolution = table.Column<string>(type: "jsonb", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_draws", x => x.id);
                table.ForeignKey(
                    name: "FK_draws_stage_draws_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stage_draws",
                    principalColumn: "stage_id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "match_placements",
            columns: table => new
            {
                match_id = table.Column<Guid>(type: "uuid", nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                resource_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_match_placements", x => new { x.stage_id, x.match_id });
                table.ForeignKey(
                    name: "FK_match_placements_matches_match_id",
                    column: x => x.match_id,
                    principalTable: "matches",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_match_placements_stage_schedules_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stage_schedules",
                    principalColumn: "stage_id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "penalties",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                points_deducted = table.Column<int>(type: "integer", nullable: false),
                reason = table.Column<string>(type: "text", nullable: true),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_penalties", x => x.id);
                table.ForeignKey(
                    name: "FK_penalties_stage_standing_penalties_stage_id",
                    column: x => x.stage_id,
                    principalTable: "stage_standing_penalties",
                    principalColumn: "stage_id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "fixture_attachments",
            columns: table => new
            {
                fixture_id = table.Column<Guid>(type: "uuid", nullable: false),
                leg_index = table.Column<int>(type: "integer", nullable: false),
                match_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_fixture_attachments", x => new { x.fixture_id, x.leg_index });
                table.ForeignKey(
                    name: "FK_fixture_attachments_fixtures_fixture_id",
                    column: x => x.fixture_id,
                    principalTable: "fixtures",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_fixture_attachments_matches_match_id",
                    column: x => x.match_id,
                    principalTable: "matches",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_competition_entries_competition_id_sort_order",
            table: "competition_entries",
            columns: new[] { "competition_id", "sort_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_competition_entry_declared_members_entry_id_sort_order",
            table: "competition_entry_declared_members",
            columns: new[] { "entry_id", "sort_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_competition_stage_refs_stage_id",
            table: "competition_stage_refs",
            column: "stage_id");

        migrationBuilder.CreateIndex(
            name: "IX_draws_stage_id",
            table: "draws",
            column: "stage_id");

        migrationBuilder.CreateIndex(
            name: "IX_fixture_attachments_match_id",
            table: "fixture_attachments",
            column: "match_id");

        migrationBuilder.CreateIndex(
            name: "IX_fixtures_matchday_id",
            table: "fixtures",
            column: "matchday_id");

        migrationBuilder.CreateIndex(
            name: "IX_fixtures_round_id",
            table: "fixtures",
            column: "round_id");

        migrationBuilder.CreateIndex(
            name: "IX_groups_stage_id",
            table: "groups",
            column: "stage_id");

        migrationBuilder.CreateIndex(
            name: "IX_match_declared_participations_match_id_sort_order",
            table: "match_declared_participations",
            columns: new[] { "match_id", "sort_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_match_placements_match_id",
            table: "match_placements",
            column: "match_id");

        migrationBuilder.CreateIndex(
            name: "IX_match_recorded_disciplinary_events_match_id_sort_order",
            table: "match_recorded_disciplinary_events",
            columns: new[] { "match_id", "sort_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_match_recorded_goals_match_id_sort_order",
            table: "match_recorded_goals",
            columns: new[] { "match_id", "sort_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_match_recorded_substitutions_match_id_sort_order",
            table: "match_recorded_substitutions",
            columns: new[] { "match_id", "sort_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_matchdays_stage_id",
            table: "matchdays",
            column: "stage_id");

        migrationBuilder.CreateIndex(
            name: "IX_matches_competition_id",
            table: "matches",
            column: "competition_id");

        migrationBuilder.CreateIndex(
            name: "IX_matches_stage_id",
            table: "matches",
            column: "stage_id");

        migrationBuilder.CreateIndex(
            name: "ix_outbox_messages_occurred_on",
            table: "outbox_messages",
            column: "occurred_on");

        migrationBuilder.CreateIndex(
            name: "ux_outbox_messages_event_id",
            table: "outbox_messages",
            column: "event_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_penalties_stage_id",
            table: "penalties",
            column: "stage_id");

        migrationBuilder.CreateIndex(
            name: "IX_rounds_stage_id",
            table: "rounds",
            column: "stage_id");

        migrationBuilder.CreateIndex(
            name: "IX_stages_competition_id",
            table: "stages",
            column: "competition_id");

        // EF cannot model DEFERRABLE UNIQUE; a unique index would be IMMEDIATE and break reorder and swap UPDATEs.
        migrationBuilder.Sql(
            """
            ALTER TABLE competition_stage_refs
            ADD CONSTRAINT "AK_competition_stage_refs_competition_id_sort_order"
            UNIQUE (competition_id, sort_order)
            DEFERRABLE INITIALLY DEFERRED;

            ALTER TABLE groups
            ADD CONSTRAINT "AK_groups_stage_id_sort_order"
            UNIQUE (stage_id, sort_order)
            DEFERRABLE INITIALLY DEFERRED;

            ALTER TABLE rounds
            ADD CONSTRAINT "AK_rounds_stage_id_sort_order"
            UNIQUE (stage_id, sort_order)
            DEFERRABLE INITIALLY DEFERRED;

            ALTER TABLE matchdays
            ADD CONSTRAINT "AK_matchdays_stage_id_sort_order"
            UNIQUE (stage_id, sort_order)
            DEFERRABLE INITIALLY DEFERRED;

            ALTER TABLE group_entries
            ADD CONSTRAINT "AK_group_entries_group_id_sort_order"
            UNIQUE (group_id, sort_order)
            DEFERRABLE INITIALLY DEFERRED;

            ALTER TABLE slots
            ADD CONSTRAINT "AK_slots_stage_entry_group"
            UNIQUE (stage_id, entry_uniqueness_group, entry_id)
            DEFERRABLE INITIALLY DEFERRED;
            """);

        // The NOT NULL constraints of this table are named after "stage_affectation_entries".
        migrationBuilder.Sql(
            """
            ALTER TABLE stage_manual_entries
            RENAME CONSTRAINT stage_manual_entries_entry_id_not_null TO stage_affectation_entries_entry_id_not_null;

            ALTER TABLE stage_manual_entries
            RENAME CONSTRAINT stage_manual_entries_stage_id_not_null TO stage_affectation_entries_stage_id_not_null;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "competition_entry_declared_members");

        migrationBuilder.DropTable(
            name: "competition_stage_refs");

        migrationBuilder.DropTable(
            name: "draws");

        migrationBuilder.DropTable(
            name: "fixture_attachments");

        migrationBuilder.DropTable(
            name: "group_entries");

        migrationBuilder.DropTable(
            name: "match_declared_participations");

        migrationBuilder.DropTable(
            name: "match_placements");

        migrationBuilder.DropTable(
            name: "match_recorded_disciplinary_events");

        migrationBuilder.DropTable(
            name: "match_recorded_goals");

        migrationBuilder.DropTable(
            name: "match_recorded_substitutions");

        migrationBuilder.DropTable(
            name: "outbox_messages");

        migrationBuilder.DropTable(
            name: "penalties");

        migrationBuilder.DropTable(
            name: "slots");

        migrationBuilder.DropTable(
            name: "stage_bracket_pairs");

        migrationBuilder.DropTable(
            name: "stage_composition_entries");

        migrationBuilder.DropTable(
            name: "stage_direct_assignments");

        migrationBuilder.DropTable(
            name: "stage_form_path_resolutions");

        migrationBuilder.DropTable(
            name: "stage_group_resolution_provenances");

        migrationBuilder.DropTable(
            name: "stage_manual_entries");

        migrationBuilder.DropTable(
            name: "stage_swiss_byes");

        migrationBuilder.DropTable(
            name: "competition_entries");

        migrationBuilder.DropTable(
            name: "stage_draws");

        migrationBuilder.DropTable(
            name: "fixtures");

        migrationBuilder.DropTable(
            name: "groups");

        migrationBuilder.DropTable(
            name: "stage_schedules");

        migrationBuilder.DropTable(
            name: "matches");

        migrationBuilder.DropTable(
            name: "stage_standing_penalties");

        migrationBuilder.DropTable(
            name: "matchdays");

        migrationBuilder.DropTable(
            name: "rounds");

        migrationBuilder.DropTable(
            name: "stages");

        migrationBuilder.DropTable(
            name: "competitions");
    }
}
