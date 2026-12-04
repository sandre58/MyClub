// -----------------------------------------------------------------------
// <copyright file="CompetitionLockRetentionMeasureSupport.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Development.Tests.Diagnostics;
using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Development.Tests;

internal static class CompetitionLockRetentionMeasureSupport
{
    public const int DefaultCiSampleCount = 5;
    public const int FullCampaignSampleThreshold = 40;

    /// <summary>Lot 1 baseline (champions-league:running, RecordGoal without competition lock).</summary>
    public const int RecordGoalSqlBaselineWithoutLock = 80;

    /// <summary>
    /// Measured delta with real lock (champions-league:running). BEGIN/COMMIT are not counted;
    /// +3 EF commands = projection competition id + <c>SET LOCAL lock_timeout</c> + <c>pg_advisory_xact_lock</c>.
    /// </summary>
    public const int RecordGoalSqlWithLock = 83;

    /// <summary>
    /// Lot 2 — first <c>ApplyProgressionOutcomeAsync</c> on intra-phase cup tree 4×2 (measured locally).
    /// </summary>
    public const int ApplyProgressionCupTreeFirstApplySqlMeasured = 39;

    /// <summary>
    /// Measured +8 margin (competition lock + intra-phase source-stage match load; CI runner variance).
    /// </summary>
    public const int ApplyProgressionCupTreeFirstApplySqlWithLock =
        ApplyProgressionCupTreeFirstApplySqlMeasured + 8;

    public static int ResolveSampleCount()
    {
        var raw = Environment.GetEnvironmentVariable("PLAYUP_LOCK_MEASURE_SAMPLES");
        if (string.IsNullOrWhiteSpace(raw))
        {
            return DefaultCiSampleCount;
        }

        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 0
            ? parsed
            : DefaultCiSampleCount;
    }

    public static bool IsCiReducedCampaign(int sampleCount) => sampleCount < FullCampaignSampleThreshold;

    public static CompetitionAdvisoryLockTimingSnapshot MeasureExclusiveOperation(
        IServiceScope scope,
        Func<IServiceScope, Task> operation)
    {
        _ = scope.ServiceProvider.GetRequiredService<CompetitionAdvisoryLockTimingInterceptor>();
        CompetitionAdvisoryLockTimingInterceptor.Reset();
        operation(scope).GetAwaiter().GetResult();
        return CompetitionAdvisoryLockTimingInterceptor.RequireLastSnapshot();
    }

    public static async Task<CompetitionAdvisoryLockTimingSnapshot> MeasureExclusiveOperationAsync(
        IServiceScope scope,
        Func<IServiceScope, Task> operation)
    {
        _ = scope.ServiceProvider.GetRequiredService<CompetitionAdvisoryLockTimingInterceptor>();
        CompetitionAdvisoryLockTimingInterceptor.Reset();
        await operation(scope).ConfigureAwait(false);
        return CompetitionAdvisoryLockTimingInterceptor.RequireLastSnapshot();
    }

    public static async Task<CompetitionShape> LoadShapeFromScopeAsync(IServiceScope scope)
    {
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var listed = await competitions.ListAsync().ConfigureAwait(false);
        var summary = listed.Count switch
        {
            1 => listed[0],
            _ => listed.First(competition => competition.Name.Value.StartsWith("RECETTE G1", StringComparison.Ordinal))
        };
        var competition = await competitions.GetByIdReadOnlyAsync(summary.Id).ConfigureAwait(false);
        competition.Should().NotBeNull();
        var stageId = competition.StageIds[0];
        var matchCount = await CountMatchesForStagesAsync(matches, competition.StageIds).ConfigureAwait(false);

        return new CompetitionShape(
            competition.Id,
            stageId,
            competition.Entries.Count,
            competition.StageIds.Count,
            matchCount);
    }

    public static async Task<CompetitionShape> LoadPrimaryTemplateShapeAsync(IServiceScope scope)
    {
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var listed = await competitions.ListAsync().ConfigureAwait(false);
        var summary = listed.Should().ContainSingle().Subject;
        var competition = await competitions.GetByIdReadOnlyAsync(summary.Id).ConfigureAwait(false);
        competition.Should().NotBeNull();
        var stageId = competition.StageIds[0];
        var matchCount = await CountMatchesForStagesAsync(matches, competition.StageIds).ConfigureAwait(false);

        return new CompetitionShape(
            competition.Id,
            stageId,
            competition.Entries.Count,
            competition.StageIds.Count,
            matchCount);
    }

    internal static async Task<int> CountMatchesForStagesAsync(
        IMatchRepository matches,
        IReadOnlyList<StageId> stageIds)
    {
        var matchCounts = await Task.WhenAll(
            stageIds.Select(async id =>
                (await matches.ListByStageForUpdateAsync(id).ConfigureAwait(false)).Count)).ConfigureAwait(false);
        return matchCounts.Sum();
    }

    public static MeasureRow BuildRow(
        string operation,
        string jeu,
        CompetitionShape shape,
        IReadOnlyList<CompetitionAdvisoryLockTimingSnapshot> snapshots)
    {
        var waits = snapshots.Select(item => item.LockWait).ToList();
        var retentions = snapshots.Select(item => item.LockRetention).ToList();
        return new MeasureRow(
            operation,
            jeu,
            shape.TeamCount,
            shape.StageCount,
            shape.SeedMatchCount,
            snapshots.Count,
            NearestRankPercentiles.Percentile(waits, 50),
            NearestRankPercentiles.Percentile(waits, 95),
            NearestRankPercentiles.Max(waits),
            NearestRankPercentiles.FractionOverThreshold(waits, NearestRankPercentiles.ThreeSecondThreshold),
            NearestRankPercentiles.Percentile(retentions, 50),
            NearestRankPercentiles.Percentile(retentions, 95),
            NearestRankPercentiles.Max(retentions),
            NearestRankPercentiles.FractionOverThreshold(
                retentions,
                NearestRankPercentiles.ThreeSecondThreshold));
    }
}

internal readonly record struct CompetitionShape(
    CompetitionId CompetitionId,
    StageId PrimaryStageId,
    int TeamCount,
    int StageCount,
    int SeedMatchCount);

internal readonly record struct ProgressionTarget(StageId SourceStageId, FixtureId FixtureId);

internal readonly record struct LiveMatchForRecordGoal(
    CompetitionId CompetitionId,
    MatchId MatchId,
    MemberId ScorerMemberId);

internal readonly record struct ConcurrentTargets(
    CompetitionId CompetitionId,
    StageId ProgressionSourceStageId,
    FixtureId ProgressionFixtureId,
    MatchId RecordGoalMatchId,
    MemberId ScorerMemberId);

internal readonly record struct MeasureRow(
    string Operation,
    string Jeu,
    int TeamCount,
    int StageCount,
    int SeedMatchCount,
    int SampleCount,
    TimeSpan WaitP50,
    TimeSpan WaitP95,
    TimeSpan WaitMax,
    double WaitFractionOverThreeSeconds,
    TimeSpan RetentionP50,
    TimeSpan RetentionP95,
    TimeSpan RetentionMax,
    double RetentionFractionOverThreeSeconds);

internal readonly record struct ConcurrentRecordGoalReport(
    int Attempts,
    int LockTimeoutCount,
    int InvalidOperationExceptions,
    IReadOnlyList<TimeSpan> LockWaits,
    IReadOnlyList<TimeSpan> LockRetentions,
    IReadOnlyList<TimeSpan> EndToEndLatencies,
    IReadOnlyList<string> UnexpectedFailures);

internal readonly record struct SkippedMeasure(string Operation, string Jeu, string Reason);
