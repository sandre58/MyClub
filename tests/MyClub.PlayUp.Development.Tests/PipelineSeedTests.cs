// -----------------------------------------------------------------------
// <copyright file="PipelineSeedTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using MyClub.Media.Application.Media;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Development.Datasets;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Development.Scenarios;
using MyClub.PlayUp.Development.Tests.Support;
using MyClub.PlayUp.Domain.Common;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// Pipeline-first scenarios: built only through <see cref="UseCaseExecutor"/>, they reach the
/// expected product states (in-memory ports, no Docker). The Testcontainers suites keep covering
/// the same scenarios against PostgreSQL.
/// </summary>
public sealed class PipelineSeedTests
{
    private static readonly DateTimeOffset Epoch = new(2026, 8, 1, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(SeedProgress.Prepared, 0, CompetitionStatus.Running)]
    [InlineData(SeedProgress.Running, 14, CompetitionStatus.Running)]
    [InlineData(SeedProgress.Finished, 28, CompetitionStatus.Completed)]
    public async Task Championship_reaches_progress_through_use_casesAsync(
        SeedProgress progress,
        int expectedFinished,
        CompetitionStatus expectedStatus)
    {
        var (store, _) = await RunAsync(new ChampionshipScenario(), progress);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Name.Value.Should().Be("Championnat généré");
        competition.Entries.Should().HaveCount(8);
        competition.Entries.Should().OnlyContain(entry => entry.DeclaredMembers.Count > 0, "rosters are declared");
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
        var (store, _) = await RunAsync(new PipelineGroupsScenario(), progress);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(expectedStatus);
        store.Matches.Should().HaveCount(12, "2 groups of 4, single round robin");
        store.Matches.Count(match => match.Status == MatchStatus.Finished).Should().Be(expectedFinished);
    }

    [Fact]
    public async Task Draft_empty_is_a_bare_draftAsync()
    {
        var (store, _) = await RunAsync(new DraftEmptyScenario(), SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(CompetitionStatus.Draft);
        competition.Entries.Should().BeEmpty();
        competition.StageIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Registration_open_has_three_of_sixteen_entriesAsync()
    {
        var (store, _) = await RunAsync(new RegistrationOpenScenario(), SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(CompetitionStatus.Draft);
        competition.Entries.Should().HaveCount(3);
        competition.Regulation.EntryRules.MinimumTeams.Should().Be(16);
        competition.Regulation.EntryRules.MaximumTeams.Should().Be(16);
    }

    [Fact]
    public async Task Championship_ready_is_ready_with_scheduled_matchesAsync()
    {
        var (store, _) = await RunAsync(new ChampionshipReadyScenario(), SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Name.Value.Should().Be("Championnat Ready", "Host E2E finds it by name");
        competition.Status.Should().Be(CompetitionStatus.Ready);
        store.Matches.Should().HaveCount(28);
        store.Matches.Should().OnlyContain(match => match.Status == MatchStatus.Scheduled);
    }

    [Fact]
    public async Task Championship_archived_is_archivedAsync()
    {
        var (store, _) = await RunAsync(new ChampionshipArchivedScenario(), SeedProgress.Prepared);

        store.Competitions.Should().ContainSingle().Which.Status.Should().Be(CompetitionStatus.Archived);
        store.Matches.Should().OnlyContain(match => match.Status == MatchStatus.Finished);
    }

    [Fact]
    public async Task Groups_suspended_is_suspended_mid_resultsAsync()
    {
        var (store, _) = await RunAsync(new GroupsSuspendedScenario(), SeedProgress.Prepared);

        store.Competitions.Should().ContainSingle().Which.Status.Should().Be(CompetitionStatus.Suspended);
        store.Matches.Should().HaveCount(24, "4 groups of 4");
        store.Matches.Count(match => match.Status == MatchStatus.Finished).Should().Be(12);
    }

    [Fact]
    public async Task Registration_withdrawn_matches_population_witnessAsync()
    {
        var (store, useCases) = await RunAsync(new RegistrationWithdrawnScenario(), SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(CompetitionStatus.Running);
        competition.Entries.Count(entry => entry.Status == EntryStatus.Withdrawn).Should().Be(1);

        // Same witness as the PostgreSQL integration test on this scenario.
        var structure = await useCases.GetStructureViewAsync(competition.Id);
        var hub = structure.Stages.Should().ContainSingle().Subject;
        hub.Status.Should().Be(StageStatus.Running);
        hub.AffectationEntryCount.Should().Be(8);
        hub.CompositionEntryCount.Should().Be(8);
        hub.CompositionCapacity.Should().Be(8);
        hub.CompositionIneligibleCount.Should().Be(1);
        structure.Participants.ActiveCount.Should().Be(7);
        structure.Participants.OccupyingCount.Should().Be(8);
        hub.PresentedIssueCodes.Should().NotContain(CompetitionFlowAnalyzer.PopulationShortfall);
    }

    /// <remarks>
    /// Only names, counts and the drawn score sequence are stable. Fixtures are not: the product
    /// orders entries by id when materializing (<c>MaterializeMatches</c>), and product ids
    /// (<c>Guid.CreateVersion7</c>) are random within a millisecond.
    /// </remarks>
    [Fact]
    public async Task Pipeline_seed_is_stable_on_names_counts_and_drawn_scoresAsync()
    {
        var (first, _) = await RunAsync(new ChampionshipScenario(), SeedProgress.Running);
        var (second, _) = await RunAsync(new ChampionshipScenario(), SeedProgress.Running);

        Names(first).Should().Equal(Names(second));
        Scores(first).Should().Equal(Scores(second));

        static IEnumerable<string> Names(InMemoryPlayUpStore store) =>
            store.Competitions.Single().Entries.Select(entry => entry.DisplayName).Order(StringComparer.Ordinal);

        static IEnumerable<string> Scores(InMemoryPlayUpStore store) =>
            store.Matches.Where(match => match.Result is not null)
                .Select(match => match.Result!.ToString()!)
                .Order(StringComparer.Ordinal);
    }

    private static async Task<(InMemoryPlayUpStore Store, UseCaseExecutor UseCases)> RunAsync(
        IScenario scenario,
        SeedProgress progress)
    {
        var store = new InMemoryPlayUpStore();
        var media = new InMemoryPlayUpStore.NoMedia();
        var clock = new ControlledClock(Epoch);
        var useCases = new UseCaseExecutor(
            store,
            store,
            store,
            store,
            clock,
            media,
            NullLogger<UseCaseExecutor>.Instance);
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
            UseCases = useCases
        };

        await scenario.ExecuteAsync(context);
        return (store, useCases);
    }
}
