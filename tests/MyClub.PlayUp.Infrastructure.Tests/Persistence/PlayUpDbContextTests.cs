// -----------------------------------------------------------------------
// <copyright file="PlayUpDbContextTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.Persistence.Locking;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

public sealed class PlayUpDbContextTests
{
    [Fact]
    public void Model_maps_competition_match_and_stage_tables_without_opening_a_connection()
    {
        var options = new DbContextOptionsBuilder<PlayUpDbContext>()
            .UseNpgsql("Host=127.0.0.1;Database=myclub_unconnected;Username=x;Password=x")
            .Options;

        using var context = new PlayUpDbContext(options, PlayUpCompetitionLockOptions.Default);

        context.Model.GetEntityTypes()
            .Select(entityType => entityType.GetTableName())
            .Should()
            .BeEquivalentTo(
                "competitions",
                "competition_entries",
                "competition_entry_declared_members",
                "competition_stage_refs",
                "matches",
                "match_declared_participations",
                "match_recorded_disciplinary_events",
                "match_recorded_goals",
                "match_recorded_substitutions",
                "stages",
                "groups",
                "group_entries",
                "rounds",
                "matchdays",
                "fixtures",
                "fixture_attachments",
                "slots",
                "stage_bracket_pairs",
                "stage_composition_entries",
                "stage_manual_entries",
                "stage_form_path_resolutions",
                "stage_group_resolution_provenances",
                "stage_direct_assignments",
                "stage_swiss_byes",
                "draws",
                "stage_draws",
                "penalties",
                "match_placements",
                "stage_schedules",
                "stage_standing_penalties",
                "outbox_messages");
        context.Database.ProviderName.Should().Be("Npgsql.EntityFrameworkCore.PostgreSQL");

        var stageRefs = context.Model.GetEntityTypes()
            .Single(entityType => entityType.GetTableName() == "competition_stage_refs");
        stageRefs.GetForeignKeys().Should().HaveCount(2);
        stageRefs.GetForeignKeys().Should().Contain(fk => fk.PrincipalEntityType.GetTableName() == "competitions");
        stageRefs.GetForeignKeys().Should().Contain(fk =>
            fk.PrincipalEntityType.GetTableName() == "stages" && fk.DeleteBehavior == DeleteBehavior.Restrict);

        var entries = context.Model.GetEntityTypes()
            .Single(entityType => entityType.GetTableName() == "competition_entries");
        entries.GetIndexes().Should().ContainSingle(index => index.IsUnique);
        entries.GetForeignKeys().Should().ContainSingle()
            .Which.PrincipalEntityType.GetTableName().Should().Be("competitions");

        var matches = context.Model.GetEntityTypes()
            .Single(entityType => entityType.GetTableName() == "matches");
        matches.GetForeignKeys().Should().HaveCount(2);
        matches.GetForeignKeys().Should().OnlyContain(fk => fk.DeleteBehavior == DeleteBehavior.Restrict);
        matches.GetForeignKeys().Should().Contain(fk => fk.PrincipalEntityType.GetTableName() == "competitions");
        matches.GetForeignKeys().Should().Contain(fk => fk.PrincipalEntityType.GetTableName() == "stages");
        matches.FindProperty("StageId")!.IsForeignKey().Should().BeTrue();

        var stage = context.Model.FindEntityType(typeof(Stage));
        stage.Should().NotBeNull();
        context.Model.FindEntityType(typeof(StageDraws))!.FindNavigation(nameof(StageDraws.Draws)).Should().NotBeNull();
        context.Model.FindEntityType(typeof(StageStandingPenalties))!.FindNavigation(nameof(StageStandingPenalties.Penalties)).Should().NotBeNull();
        context.Model.FindEntityType(typeof(StageSchedule))!.FindNavigation(nameof(StageSchedule.Placements)).Should().NotBeNull();
        stage.FindNavigation(nameof(Stage.DomainEvents)).Should().BeNull();

        var placements = context.Model.GetEntityTypes()
            .Single(entityType => entityType.GetTableName() == "match_placements");
        placements.GetForeignKeys()
            .Should()
            .Contain(fk => fk.PrincipalEntityType.GetTableName() == "matches"
                && fk.DeleteBehavior == DeleteBehavior.Restrict);

        context.Model.GetEntityTypes()
            .Single(entityType => entityType.GetTableName() == "fixtures")
            .FindProperty("round_id")
            .Should()
            .NotBeNull();
        context.Model.GetEntityTypes()
            .Single(entityType => entityType.GetTableName() == "fixtures")
            .FindProperty("matchday_id")
            .Should()
            .NotBeNull();
    }
}
