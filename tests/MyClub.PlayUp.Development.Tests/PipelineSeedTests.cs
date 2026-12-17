// -----------------------------------------------------------------------
// <copyright file="PipelineSeedTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using MyClub.Media.Application.Media;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Development.Datasets;
using MyClub.PlayUp.Development.Pipeline;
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
    [InlineData(SeedProgress.Running, 12, CompetitionStatus.Running)]
    [InlineData(SeedProgress.Finished, 24, CompetitionStatus.Completed)]
    public async Task Groups_reaches_progress_through_use_casesAsync(
        SeedProgress progress,
        int expectedFinished,
        CompetitionStatus expectedStatus)
    {
        var (store, _) = await RunAsync(new GroupsScenario(), progress);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(expectedStatus);
        competition.Entries.Should().HaveCount(16);
        store.Matches.Should().HaveCount(24, "4 groups of 4, single round robin");
        store.Matches.Count(match => match.Status == MatchStatus.Finished).Should().Be(expectedFinished);
    }

    [Theory]
    [InlineData(SeedProgress.Prepared, 0, CompetitionStatus.Running)]
    [InlineData(SeedProgress.Running, 4, CompetitionStatus.Running)]
    [InlineData(SeedProgress.Finished, 8, CompetitionStatus.Completed)]
    public async Task Cup_reaches_progress_through_use_casesAsync(
        SeedProgress progress,
        int expectedFinished,
        CompetitionStatus expectedStatus)
    {
        var (store, _) = await RunAsync(new CupScenario(), progress);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(expectedStatus);
        store.AllStages.Single().Slots.Should().OnlyContain(slot => slot.EntryId != null);
        store.Matches.Should().HaveCount(8, "16 teams, one knockout round");
        store.Matches.Count(match => match.Status == MatchStatus.Finished).Should().Be(expectedFinished);
    }

    [Fact]
    public async Task Cup_qf_sf_fills_semi_places_from_quarter_winnersAsync()
    {
        var (store, _) = await RunAsync(new CupQfSfScenario(), SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(CompetitionStatus.Running);
        competition.StageIds.Should().HaveCount(2);
        var quarter = store.AllStages.Single(stage => stage.Id == competition.StageIds[0]);
        var semi = store.AllStages.Single(stage => stage.Id == competition.StageIds[1]);
        quarter.Regulation.DrawRules.Should().NotBeNull();
        quarter.Draws.Should().NotBeEmpty().And.OnlyContain(draw => draw.Status != DrawStatus.Cancelled);
        quarter.CompositionEntries.Should().HaveCount(8);
        semi.Status.Should().Be(StageStatus.Draft);
        semi.Slots.Count(slot => slot.EntryId is not null).Should().Be(4);
        semi.Rounds[0].Fixtures.Should().BeEmpty();
        quarter.Regulation.ProgressionRules!.Paths.Should().OnlyContain(path =>
            path.Destination.TargetsSlot && path.Destination.StageId.Equals(semi.Id));
        store.Matches.Should().HaveCount(4).And.OnlyContain(match => match.Status == MatchStatus.Finished);
    }

    [Fact]
    public async Task Cup_sf_running_has_semi_half_playedAsync()
    {
        var (store, _) = await RunAsync(new CupSfRunningScenario(), SeedProgress.Prepared);

        var competition = store.Competitions.Should().ContainSingle().Subject;
        competition.Status.Should().Be(CompetitionStatus.Running);
        var quarter = store.AllStages.Single(stage => stage.Id == competition.StageIds[0]);
        var semi = store.AllStages.Single(stage => stage.Id == competition.StageIds[1]);
        quarter.Status.Should().Be(StageStatus.Completed);
        semi.Status.Should().Be(StageStatus.Running);
        var semiMatches = store.Matches.Where(match => match.StageId == semi.Id).ToArray();
        semiMatches.Should().HaveCount(2);
        semiMatches.Count(match => match.Status == MatchStatus.Finished).Should().Be(1);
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
    /// Materialization orders entries by id, so fixtures are only stable because the seed issues
    /// entry ids through <see cref="Pipeline.DeterministicIdentityGenerator"/>.
    /// </remarks>
    [Fact]
    public async Task Pipeline_seed_is_deterministic_on_ids_fixtures_and_resultsAsync()
    {
        var (first, _) = await RunAsync(new ChampionshipScenario(), SeedProgress.Running);
        var (second, _) = await RunAsync(new ChampionshipScenario(), SeedProgress.Running);

        first.Competitions.Single().Id.Should().Be(second.Competitions.Single().Id);
        EntryIds(first).Should().Equal(EntryIds(second));
        Fixtures(first).Should().Equal(Fixtures(second));

        static IEnumerable<Guid> EntryIds(InMemoryPlayUpStore store) =>
            store.Competitions.Single().Entries.Select(entry => entry.Id.Value);

        static IEnumerable<string> Fixtures(InMemoryPlayUpStore store)
        {
            var names = store.Competitions.Single().Entries.ToDictionary(entry => entry.Id, entry => entry.DisplayName);
            return store.Matches
                .Select(match =>
                    $"{names[match.HomeEntryId!.Value]}-{names[match.AwayEntryId!.Value]}:{match.Status}:{match.Result}")
                .Order(StringComparer.Ordinal);
        }
    }

    private static async Task<(InMemoryPlayUpStore Store, UseCaseExecutor UseCases)> RunAsync(
        IScenario scenario,
        SeedProgress progress)
    {
        var store = new InMemoryPlayUpStore();
        var media = new InMemoryPlayUpStore.NoMedia();
        var clock = new ControlledClock(Epoch);
        var ids = new DeterministicIdFactory(scenario.Id, 42);

        // Same wiring as SeedExecution.
        var useCases = new UseCaseExecutor(
            store,
            store,
            store,
            store,
            clock,
            media,
            new DeterministicIdentityGenerator(ids),
            new SeededRandomSource(ids.Seed("draws")),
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
            ids,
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
