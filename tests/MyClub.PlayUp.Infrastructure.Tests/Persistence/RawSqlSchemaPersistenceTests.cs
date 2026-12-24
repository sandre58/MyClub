// -----------------------------------------------------------------------
// <copyright file="RawSqlSchemaPersistenceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

/// <summary>
/// Guards the schema elements the EF model does not describe, so the pending-model-changes check cannot see them.
/// </summary>
[Collection("postgres")]
[Trait("Category", "Integration")]
public sealed class RawSqlSchemaPersistenceTests(PostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Deferrable_unique_constraints_are_presentAsync()
    {
        var constraints = await QueryAsync(
            $"""
             SELECT c.conrelid::regclass::text || ' ' || c.conname || ' ' || pg_get_constraintdef(c.oid) AS "Value"
             FROM pg_constraint c
             WHERE c.condeferrable AND c.connamespace = 'public'::regnamespace
             """);

        constraints.Should().BeEquivalentTo(
            "competition_stage_refs AK_competition_stage_refs_competition_id_sort_order UNIQUE (competition_id, sort_order) DEFERRABLE INITIALLY DEFERRED",
            "group_entries AK_group_entries_group_id_sort_order UNIQUE (group_id, sort_order) DEFERRABLE INITIALLY DEFERRED",
            "groups AK_groups_stage_id_sort_order UNIQUE (stage_id, sort_order) DEFERRABLE INITIALLY DEFERRED",
            "matchdays AK_matchdays_stage_id_sort_order UNIQUE (stage_id, sort_order) DEFERRABLE INITIALLY DEFERRED",
            "rounds AK_rounds_stage_id_sort_order UNIQUE (stage_id, sort_order) DEFERRABLE INITIALLY DEFERRED",
            "slots AK_slots_stage_entry_group UNIQUE (stage_id, entry_uniqueness_group, entry_id) DEFERRABLE INITIALLY DEFERRED");
    }

    [IntegrationFact]
    public async Task Column_defaults_are_presentAsync()
    {
        var defaults = await QueryAsync(
            $"""
             SELECT table_name || '.' || column_name || ' = ' || column_default AS "Value"
             FROM information_schema.columns
             WHERE table_schema = 'public' AND column_default IS NOT NULL AND table_name <> '__EFMigrationsHistory'
             """);

        defaults.Should().BeEquivalentTo(
            "draws.inputs_intent = 0",
            "outbox_messages.attempt_count = 0",
            "slots.entry_uniqueness_group = '-1'::integer",
            "stage_bracket_pairs.is_third_place = false",
            "stages.defaults_binding = '{\"bound\": []}'::jsonb",
            "stages.match_generation_format = 0");
    }

    [IntegrationFact]
    public async Task Manual_entry_not_null_constraints_keep_their_namesAsync()
    {
        var names = await QueryAsync(
            $"""
             SELECT conname::text AS "Value"
             FROM pg_constraint
             WHERE conrelid = 'stage_manual_entries'::regclass AND contype = 'n'
             """);

        names.Should().BeEquivalentTo(
            "stage_affectation_entries_entry_id_not_null",
            "stage_affectation_entries_stage_id_not_null");
    }

    private async Task<List<string>> QueryAsync(FormattableString sql)
    {
        using var scope = fixture.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();

        return await context.Database.SqlQuery<string>(sql).ToListAsync();
    }
}
