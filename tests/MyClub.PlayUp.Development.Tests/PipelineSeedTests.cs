// -----------------------------------------------------------------------
// <copyright file="PipelineSeedTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using MyClub.Media.Application.Media;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Development.Datasets;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Development.Scenarios;
using MyClub.PlayUp.Development.Tests.Support;
using MyClub.PlayUp.Domain.Common;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// Pipeline-first prototype: scenarios built only through <see cref="UseCaseExecutor"/> reach the
/// expected product states (in-memory ports, no Docker).
/// </summary>
public sealed class PipelineSeedTests
{
    private static readonly DateTimeOffset Epoch = new(2026, 8, 1, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(SeedProgress.Prepared, 0, CompetitionStatus.Running)]
    [InlineData(SeedProgress.Running, 14, CompetitionStatus.Running)]
    [InlineData(SeedProgress.Finished, 28, CompetitionStatus.Completed)]
    public async Task Pipeline_championship_reaches_progress_through_use_casesAsync(
        SeedProgress progress,
        int expectedFinished,
        CompetitionStatus expectedStatus)
    {
        var store = await RunAsync(new PipelineChampionshipScenario(), progress);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Name.Value.Should().Be(PipelineChampionshipScenario.CompetitionName);
        competition.Entries.Should().HaveCount(8);
        competition.Status.Should().Be(expectedStatus);
        store.Matches.Should().HaveCount(28, "8 teams single round robin");
        store.Matches.Count(match => match.Status == MatchStatus.Finished).Should().Be(expectedFinished);
    }

    [Theory]
    [InlineData(SeedProgress.Prepared, 0, CompetitionStatus.Running)]
    [InlineData(SeedProgress.Running, 6, CompetitionStatus.Running)]
    [InlineData(SeedProgress.Finished, 12, CompetitionStatus.Completed)]
    public async Task Pipeline_groups_reaches_progress_through_use_casesAsync(
        SeedProgress progress,
        int expectedFinished,
        CompetitionStatus expectedStatus)
    {
        var store = await RunAsync(new PipelineGroupsScenario(), progress);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(expectedStatus);
        store.Matches.Should().HaveCount(12, "2 groups of 4, single round robin");
        store.Matches.Count(match => match.Status == MatchStatus.Finished).Should().Be(expectedFinished);
    }

    [Fact]
    public async Task Pipeline_seed_is_deterministic_on_scores_for_a_given_seedAsync()
    {
        var first = await RunAsync(new PipelineChampionshipScenario(), SeedProgress.Finished);
        var second = await RunAsync(new PipelineChampionshipScenario(), SeedProgress.Finished);

        Scores(first).Should().Equal(Scores(second));

        static IEnumerable<string> Scores(InMemoryPlayUpStore store) =>
            store.Matches.OrderBy(match => match.Id.Value).Select(match => match.Result!.ToString()!);
    }

    private static async Task<InMemoryPlayUpStore> RunAsync(IScenario scenario, SeedProgress progress)
    {
        var store = new InMemoryPlayUpStore();
        var media = new InMemoryPlayUpStore.NoMedia();
        var clock = new ControlledClock(Epoch);
        var context = new ScenarioContext(
            scenario.Id,
            seed: 42,
            progress,
            store,
            store,
            store,
            store,
            clock,
            new DeterministicIdFactory(scenario.Id, 42),
            new DeterministicEntropy(scenario.Id, 42),
            DatasetCatalog.LoadFromAssembly(typeof(DatasetCatalog).Assembly),
            new SeedLogoImporter(new MediaService(media, media)))
        {
            UseCases = new UseCaseExecutor(
                store,
                store,
                store,
                store,
                clock,
                media,
                NullLogger<UseCaseExecutor>.Instance)
        };

        await scenario.ExecuteAsync(context);
        return store;
    }
}
