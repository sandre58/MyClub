// -----------------------------------------------------------------------
// <copyright file="MatchSheetCommandSqlBaselineTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using Xunit;
using Xunit.Abstractions;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// SQL command ceilings of the match-sheet commands (champions-league:running), competition lock included.
/// A ceiling breach usually means a command loads an aggregate graph again to check a status.
/// </summary>
[Collection("LockMeasurePostgres")]
[Trait("Category", "Integration")]
[Trait("Category", "PerformanceBaseline")]
public sealed class MatchSheetCommandSqlBaselineTests(LockMeasurePostgresFixture fixture, ITestOutputHelper output)
{
    // Lock setup, match, competition status, stage status and save.
    private const int MaxStatusOnlySql = 7;

    // One more read: the disciplinary rules, or the roster of the entry.
    private const int MaxSqlWithOneProjection = MaxStatusOnlySql + 1;

    [Fact]
    public async Task Match_sheet_commands_stay_within_sql_ceilingsAsync()
    {
        await fixture.ResetAndRunTemplatesAsync([SeedSpec.Parse("champions-league:running")]);
        var (matchId, players) = await FindScheduledMatchWithoutLineupAsync();

        var counts = new Dictionary<string, int>
        {
            ["AddDeclaredParticipation"] = await MeasureAsync(executor =>
                executor.AddDeclaredParticipationAsync(matchId, players[0], Side.Home, CompositionStatus.Starter))
        };
        await MeasureAsync(executor =>
            executor.AddDeclaredParticipationAsync(matchId, players[1], Side.Home, CompositionStatus.Bench));
        counts["StartMatch"] = await MeasureAsync(executor => executor.StartMatchAsync(matchId));
        counts["RecordGoal"] = await MeasureAsync(executor =>
            executor.RecordGoalAsync(matchId, players[0], Side.Home));
        counts["RecordDisciplinaryEvent"] = await MeasureAsync(executor =>
            executor.RecordDisciplinaryEventAsync(matchId, players[0], DisciplinaryType.Yellow));
        counts["RecordSubstitution"] = await MeasureAsync(executor =>
            executor.RecordSubstitutionAsync(matchId, players[0], players[1], Side.Home));

        foreach (var (command, count) in counts)
        {
            output.WriteLine($"{command}: SQL={count}");
        }

        counts["StartMatch"].Should().BeLessThanOrEqualTo(MaxStatusOnlySql);
        counts["RecordGoal"].Should().BeLessThanOrEqualTo(MaxStatusOnlySql);
        counts["RecordSubstitution"].Should().BeLessThanOrEqualTo(MaxStatusOnlySql);
        counts["AddDeclaredParticipation"].Should().BeLessThanOrEqualTo(MaxSqlWithOneProjection);
        counts["RecordDisciplinaryEvent"].Should().BeLessThanOrEqualTo(MaxSqlWithOneProjection);
    }

    private async Task<(MatchId MatchId, IReadOnlyList<MemberId> Players)> FindScheduledMatchWithoutLineupAsync()
    {
        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var competitionId = (await competitions.ListAsync()).Should().ContainSingle().Subject.Id;
        var competition = await competitions.GetByIdReadOnlyAsync(competitionId);
        competition.Should().NotBeNull();

        foreach (var stageId in competition.StageIds)
        {
            var match = (await matches.ListByStageForUpdateAsync(stageId)).FirstOrDefault(candidate =>
                candidate.Status == MatchStatus.Scheduled
                && candidate.DeclaredParticipations.Count == 0
                && candidate.HomeEntryId is not null
                && candidate.AwayEntryId is not null);
            if (match is null) continue;

            var players = competition.GetEntry(match.HomeEntryId!.Value).DeclaredMembers
                .Where(member => member.Role == DeclaredMemberRole.Player)
                .Select(member => member.Id)
                .ToList();
            return (match.Id, players);
        }

        throw new InvalidOperationException("The seed has no scheduled match without lineup.");
    }

    private async Task<int> MeasureAsync(Func<UseCaseExecutor, Task> command)
    {
        using var scope = fixture.Services.CreateScope();
        var counter = scope.ServiceProvider.GetRequiredService<SqlCommandCounterInterceptor>();
        var executor = scope.ServiceProvider.GetRequiredService<UseCaseExecutor>();
        counter.Reset();

        await command(executor);

        return counter.CommandCount;
    }
}
