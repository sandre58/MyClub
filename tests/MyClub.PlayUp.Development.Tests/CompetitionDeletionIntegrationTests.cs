// -----------------------------------------------------------------------
// <copyright file="CompetitionDeletionIntegrationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

[Collection("DevelopmentPostgres")]
[Trait("Category", "Integration")]
public sealed class CompetitionDeletionIntegrationTests(DevelopmentPostgresFixture fixture)
{
    private static readonly string[] Scenarios =
    [
        "championship",
        "groups",
        "groups-draw-pending",
        "cup-sf-running",
        "swiss-suspended",
        "cascade-replace-recette",
        "resolution-visual-recette",
        "regulation-demo"
    ];

    /// <summary>
    /// Deletes through the persistence port, which holds no eligibility rule: played competitions fill the most tables.
    /// </summary>
    [Fact]
    public async Task Deleting_every_competition_leaves_no_row_and_keeps_the_others_intactAsync()
    {
        await fixture.ResetAndRunAsync(Scenarios.Select(SeedSpec.Parse));
        var ids = await ListIdsAsync();
        ids.Count.Should().BeGreaterThan(1);
        await PlaceOneMatchAsync();
        (await NonEmptyTablesAsync()).Should().Contain(
        [
            "competition_entries", "stages", "groups", "group_entries", "matchdays", "rounds", "slots", "fixtures",
            "fixture_attachments", "matches", "stage_schedules", "match_placements", "stage_draws", "draws"
        ]);
        var survivor = ids[^1];
        var survivorBefore = await OverviewJsonAsync(survivor);

        foreach (var id in ids.Take(ids.Count - 1))
        {
            await DeleteThroughRepositoryAsync(id);
        }

        (await OverviewJsonAsync(survivor)).Should().Be(survivorBefore);
        await DeleteThroughRepositoryAsync(survivor);
        (await NonEmptyTablesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Executor_deletes_a_competition_in_constructionAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("cup-composition-complete")]);
        var id = (await ListIdsAsync()).Single();

        using (var scope = fixture.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<UseCaseExecutor>().DeleteCompetitionAsync(id);
        }

        (await NonEmptyTablesAsync()).Should().BeEmpty();
    }

    // No seed places a match on a calendar, and placements hold their match back.
    private async Task PlaceOneMatchAsync()
    {
        using var scope = fixture.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        var match = await context.Set<Match>().AsNoTracking().OrderBy(candidate => candidate.Id).FirstAsync();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdReadOnlyAsync(match.StageId, StageLoadProfile.Full);
        var schedule = new StageSchedule(match.StageId);
        schedule.ApplyMatchPlacements(
            [new MatchPlacement(match.Id, new DateTimeOffset(2026, 9, 1, 14, 0, 0, TimeSpan.Zero), ResourceId.New())],
            [match.Id],
            stage!.AttachedMatchIds);
        scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>().AddSchedule(schedule);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    private async Task<List<CompetitionId>> ListIdsAsync()
    {
        using var scope = fixture.Services.CreateScope();
        var rows = await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().ListRowsAsync();
        return [.. rows.Select(row => row.Id)];
    }

    private async Task<string> OverviewJsonAsync(CompetitionId id)
    {
        using var scope = fixture.Services.CreateScope();
        var view = await scope.ServiceProvider.GetRequiredService<UseCaseExecutor>().GetOverviewViewAsync(id);
        return JsonSerializer.Serialize(view);
    }

    private async Task DeleteThroughRepositoryAsync(CompetitionId id)
    {
        using var scope = fixture.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        await unitOfWork.ExecuteExclusiveAsync(
            id,
            async token =>
            {
                var competition = await competitions.GetByIdForUpdateAsync(id, token);
                await competitions.DeleteAsync(competition!, token);
                await unitOfWork.SaveChangesAsync(token);
            });
    }

    // The outbox keeps past events until its retention purge.
    private async Task<List<string>> NonEmptyTablesAsync()
    {
        using var scope = fixture.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PlayUpDbContext>().Database
            .SqlQueryRaw<string>(
                """
                SELECT table_name AS "Value" FROM information_schema.tables
                WHERE table_schema = 'public' AND table_type = 'BASE TABLE'
                  AND table_name NOT IN ('outbox_messages', '__EFMigrationsHistory')
                  AND (xpath(
                        '/row/c/text()',
                        query_to_xml(format('SELECT count(*) AS c FROM %I', table_name), false, true, '')))[1]::text::bigint > 0
                """)
            .ToListAsync();
    }
}
