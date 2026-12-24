// -----------------------------------------------------------------------
// <copyright file="ApplyProgressionSqlCeilingTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Development.Tests.Diagnostics;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using Xunit;
using Xunit.Abstractions;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// Lot 2 — first <see cref="UseCaseExecutor.ApplyProgressionOutcomeAsync"/> on an intra-phase cup tree
/// (4×2), with competition lock + full source-stage match load.
/// </summary>
[Collection("LockMeasurePostgres")]
[Trait("Category", "Integration")]
[Trait("Category", "PerformanceBaseline")]
public sealed class ApplyProgressionSqlCeilingTests(LockMeasurePostgresFixture fixture, ITestOutputHelper output)
{
    [Fact]
    public async Task Apply_progression_sql_stays_within_lot2_intra_phase_ceilingAsync()
    {
        var target = await SeedCupTreeReadyForFirstApplyAsync(fixture);

        using var scope = fixture.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ClearTrackedChanges();
        var counter = scope.ServiceProvider.GetRequiredService<SqlCommandCounterInterceptor>();
        var executor = scope.ServiceProvider.GetRequiredService<UseCaseExecutor>();
        counter.Reset();
        await executor.ApplyProgressionOutcomeAsync(target.StageId, target.FixtureId);

        output.WriteLine(
            $"ApplyProgression (first intra-phase cup tree) SQL={counter.CommandCount}, " +
            $"ceiling={CompetitionLockRetentionMeasureSupport.ApplyProgressionCupTreeFirstApplySqlWithLock} " +
            $"(measured {CompetitionLockRetentionMeasureSupport.ApplyProgressionCupTreeFirstApplySqlMeasured} + margin)");

        counter.CommandCount.Should().BeLessThanOrEqualTo(
            CompetitionLockRetentionMeasureSupport.ApplyProgressionCupTreeFirstApplySqlWithLock);
    }

    private static async Task<ProgressionTarget> SeedCupTreeReadyForFirstApplyAsync(LockMeasurePostgresFixture host)
    {
        using var scope = host.Services.CreateScope();
        var executor = scope.ServiceProvider.GetRequiredService<UseCaseExecutor>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var created = await executor.CreateCompetitionAsync("ApplyProgression-SQL-measure");
        var competitionId = new CompetitionId(created.Id);
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        unitOfWork.ClearTrackedChanges();
        var (_, view) = await executor.ConfigureStructureAsync(
            competitionId,
            StructureIntent.CupTree(4, 2, false));
        var stageId = new StageId(view.Stages.Single().StageId);
        for (var index = 0; index < 8; index++)
        {
            unitOfWork.ClearTrackedChanges();
            await executor.AddEntryAsync(competitionId, $"Team {index + 1}");
        }

        unitOfWork.ClearTrackedChanges();
        var stage = (await stages.GetByIdForUpdateAsync(stageId))!;
        var competition = (await scope.ServiceProvider
            .GetRequiredService<ICompetitionRepository>()
            .GetByIdForUpdateAsync(competitionId))!;
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var entryIds = competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ReplaceManualEntries(entryIds, clock);
        for (var index = 0; index < 8; index++)
        {
            stage.ApplyResolvedEntry($"S{index + 1}", entryIds[index], clock, ResolutionProvenance.Unverified());
        }

        await unitOfWork.SaveChangesAsync();
        unitOfWork.ClearTrackedChanges();

        unitOfWork.ClearTrackedChanges();
        await executor.PrepareStageAsync(stageId);
        unitOfWork.ClearTrackedChanges();
        await executor.MaterializeCupFromOccupiedSlotsAsync(stageId, null, true);
        unitOfWork.ClearTrackedChanges();
        stage = (await stages.GetByIdForUpdateAsync(stageId))!;
        var fixture = stage.FindFixtureByBracketPairKey("P1")!;
        var match = (await matches.ListByStageForUpdateAsync(stageId)).Single(candidate =>
            fixture.MatchIds.Contains(candidate.Id));
        match.Start(clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), clock);
        await unitOfWork.SaveChangesAsync();
        return new ProgressionTarget(stageId, fixture.Id);
    }

    private readonly record struct ProgressionTarget(StageId StageId, FixtureId FixtureId);
}
