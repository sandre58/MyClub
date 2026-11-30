// -----------------------------------------------------------------------
// <copyright file="ApplyProgressionSqlCeilingTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Development.Tests.Diagnostics;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using Xunit;
using Xunit.Abstractions;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// Lot 2 — ApplyProgressionOutcome SQL ceiling with competition lock (cup-sf-running seed).
/// </summary>
[Collection("LockMeasurePostgres")]
[Trait("Category", "Integration")]
[Trait("Category", "PerformanceBaseline")]
public sealed class ApplyProgressionSqlCeilingTests(LockMeasurePostgresFixture fixture, ITestOutputHelper output)
{
    [Fact]
    public async Task Apply_progression_sql_stays_within_lot2_baseline_plus_lock_overheadAsync()
    {
        var runner = fixture.Services.GetRequiredService<ScenarioRunner>();
        await runner.ResetAndRunAsync([SeedSpec.Parse("cup-sf-running")]);

        var target = await ResolveFinishedQuarterFinalProgressionAsync(fixture);

        using var scope = fixture.Services.CreateScope();
        var counter = scope.ServiceProvider.GetRequiredService<SqlCommandCounterInterceptor>();
        var executor = scope.ServiceProvider.GetRequiredService<UseCaseExecutor>();
        counter.Reset();
        await executor.ApplyProgressionOutcomeAsync(target.StageId, target.FixtureId);

        output.WriteLine(
            $"ApplyProgression SQL={counter.CommandCount}, ceiling={CompetitionLockRetentionMeasureSupport.ApplyProgressionSqlWithLock}");

        counter.CommandCount.Should().BeLessThanOrEqualTo(
            CompetitionLockRetentionMeasureSupport.ApplyProgressionSqlWithLock);
    }

    private static async Task<ProgressionTarget> ResolveFinishedQuarterFinalProgressionAsync(LockMeasurePostgresFixture host)
    {
        using var scope = host.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var competitionId = (await competitions.ListAsync()).Single().Id;
        var competition = await competitions.GetByIdReadOnlyAsync(competitionId);
        competition.Should().NotBeNull();
        var quarter = await stages.GetByIdReadOnlyAsync(competition.StageIds[0], StageLoadProfile.Full);
        quarter.Should().NotBeNull();
        var qfFixture = quarter.Rounds[0].Fixtures.OrderBy(item => item.Id.Value).First();
        return new ProgressionTarget(quarter.Id, qfFixture.Id);
    }

    private readonly record struct ProgressionTarget(StageId StageId, FixtureId FixtureId);
}
