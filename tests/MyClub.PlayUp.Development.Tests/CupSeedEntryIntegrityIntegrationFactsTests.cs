// -----------------------------------------------------------------------
// <copyright file="CupSeedEntryIntegrityIntegrationFactsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// Facts: development seeds must not leave Running (or post-Start Suspended) cup phases with vacant entry places.
/// </summary>
[Collection("DevelopmentPostgres")]
[Trait("Category", "Integration")]
public sealed class CupSeedEntryIntegrityIntegrationFactsTests(DevelopmentPostgresFixture fixture)
{
    /// <summary>
    /// Same cup predicate as <c>StructureSkeleton.InferFormat</c> (without referencing internal API).
    /// </summary>
    private static bool IsCupPhase(Stage stage) => !stage.IsSwiss && stage.Rounds.Count > 0;

    private static IReadOnlyList<BracketPair> EntryRoundPairs(Stage stage)
    {
        if (stage.CupShape is not null)
        {
            return
            [
                .. stage.BracketPairs.Where(pair => pair.RoundNumber == 1 && !pair.IsThirdPlace)
            ];
        }

        if (stage.BracketPairs.Count > 0)
        {
            return [.. stage.BracketPairs];
        }

        return [];
    }

    private static int CountEmptyEntrySlots(Stage stage) =>
        EntryRoundSlotKeys(stage).Count(key => stage.FindSlot(key)!.EntryId == null);

    private static IReadOnlyList<Match> EntryRoundMatchesMissingParticipants(Stage stage, IReadOnlyList<Match> matches)
    {
        var fixtures = EntryRoundFixtures(stage).ToArray();
        if (fixtures.Length == 0)
        {
            return [];
        }

        var matchIds = fixtures.SelectMany(fixture => fixture.MatchIds).ToHashSet();
        return
        [
            .. matches.Where(match =>
                matchIds.Contains(match.Id)
                && (match.HomeEntryId == null || match.AwayEntryId == null))
        ];
    }

    private static IEnumerable<Fixture> EntryRoundFixtures(Stage stage)
    {
        var bracketFixtures = stage.Rounds
            .SelectMany(round => round.Fixtures)
            .Where(fixture => !string.IsNullOrEmpty(fixture.BracketPairKey))
            .Where(fixture => EntryRoundPairs(stage).Any(pair => pair.PairKey == fixture.BracketPairKey));
        var collected = bracketFixtures.ToArray();
        if (collected.Length > 0)
        {
            return collected;
        }

        if (!IsCupPhase(stage))
        {
            return [];
        }

        var entryRound = stage.Rounds.FirstOrDefault();
        return entryRound?.Fixtures ?? [];
    }

    private static IEnumerable<string> EntryRoundSlotKeys(Stage stage)
    {
        var pairs = EntryRoundPairs(stage);
        if (pairs.Count > 0)
        {
            foreach (var pair in pairs)
            {
                yield return pair.SlotAKey;
                yield return pair.SlotBKey;
            }

            yield break;
        }

        if (!IsCupPhase(stage))
        {
            yield break;
        }

        foreach (var slot in stage.Slots)
        {
            if (stage.CupShape is null || stage.IsCupEntryRoundSlot(slot.SlotKey))
            {
                yield return slot.SlotKey;
            }
        }
    }

    private static void AssertCupEntryIntegrityForActiveStages(
        IReadOnlyList<Stage> stages,
        Dictionary<StageId, IReadOnlyList<Match>> matchesByStage,
        string scenarioId)
    {
        foreach (var stage in stages.Where(IsCupPhase))
        {
            if (stage.Status is not StageStatus.Running and not StageStatus.Suspended)
            {
                continue;
            }

            var emptySlots = CountEmptyEntrySlots(stage);
            emptySlots.Should().Be(
                0,
                because: $"scenario '{scenarioId}' cup stage '{stage.Name.Value}' ({stage.Status}) must not run with empty entry slots");
            matchesByStage.TryGetValue(stage.Id, out var stageMatches);
            stageMatches ??= [];
            EntryRoundMatchesMissingParticipants(stage, stageMatches).Should().BeEmpty(
                because: $"scenario '{scenarioId}' cup stage '{stage.Name.Value}' must materialize entry matches with both teams");
        }
    }

    [Fact]
    public async Task Ctrl_o3_mat_S5_ready_with_all_empty_entry_places_and_no_matchesAsync()
    {
        await SeedAsync("ctrl-o3-mat-recette");
        var (stage, matches) = await LoadCupStageAsync("CTRL-O3-MAT S5");

        stage.Status.Should().Be(StageStatus.Ready);
        CountEmptyEntrySlots(stage).Should().Be(8);
        matches.Should().BeEmpty();
        EntryRoundMatchesMissingParticipants(stage, matches).Should().BeEmpty();
    }

    [Fact]
    public async Task Ctrl_o3_mat_S6_ready_with_partial_empty_entry_places_and_no_matchesAsync()
    {
        await SeedAsync("ctrl-o3-mat-recette");
        var (stage, matches) = await LoadCupStageAsync("CTRL-O3-MAT S6");

        stage.Status.Should().Be(StageStatus.Ready);
        CountEmptyEntrySlots(stage).Should().Be(6);
        matches.Should().BeEmpty();
        EntryRoundMatchesMissingParticipants(stage, matches).Should().BeEmpty();
    }

    [Fact]
    public async Task Ctrl_o3_mat_S7_ready_with_population_shortfall_and_empty_bracketAsync()
    {
        await SeedAsync("ctrl-o3-mat-recette");
        var (stage, matches) = await LoadCupStageAsync("CTRL-O3-MAT S7");

        stage.Status.Should().Be(StageStatus.Ready);
        stage.CompositionEntries.Should().HaveCount(5);
        CountEmptyEntrySlots(stage).Should().Be(8);
        matches.Should().BeEmpty();
        EntryRoundMatchesMissingParticipants(stage, matches).Should().BeEmpty();
    }

    [Fact]
    public async Task All_registered_scenario_seeds_never_run_or_suspend_cup_with_incomplete_entryAsync()
    {
        var catalog = fixture.Services.GetRequiredService<ScenarioCatalog>();
        var runner = fixture.Services.GetRequiredService<ScenarioRunner>();

        foreach (var scenario in catalog.All.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            await runner.ResetAndRunAsync([SeedSpec.Parse(scenario.Id)]);

            using var scope = fixture.Services.CreateScope();
            var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var matchRepository = scope.ServiceProvider.GetRequiredService<IMatchRepository>();

            var competitionSummaries = await competitions.ListAsync();
            var allStages = new List<Stage>();
            foreach (var summary in competitionSummaries)
            {
                var competition = await competitions.GetByIdForUpdateAsync(summary.Id);
                competition.Should().NotBeNull();
                allStages.AddRange(await stages.GetByIdsForUpdateAsync(competition!.StageIds));
            }

            var matchesByStage = new Dictionary<StageId, IReadOnlyList<Match>>();
            foreach (var stage in allStages)
            {
                matchesByStage[stage.Id] = await matchRepository.ListByStageForUpdateAsync(stage.Id);
            }

            AssertCupEntryIntegrityForActiveStages(allStages, matchesByStage, scenario.Id);
        }
    }

    [Fact]
    public async Task Cup_sf_running_seed_has_no_empty_entry_slots_on_running_stageAsync()
    {
        await SeedAsync("cup-sf-running");
        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();

        var summary = (await competitions.ListAsync()).Should().ContainSingle().Subject;
        var competition = (await competitions.GetByIdForUpdateAsync(summary.Id))!;
        var allStages = await stages.GetByIdsForUpdateAsync(competition.StageIds);
        var runningCup = allStages.Single(stage =>
            stage.Status is StageStatus.Running && IsCupPhase(stage));

        CountEmptyEntrySlots(runningCup).Should().Be(0);
        var stageMatches = await matches.ListByStageForUpdateAsync(runningCup.Id);
        EntryRoundMatchesMissingParticipants(runningCup, stageMatches).Should().BeEmpty();
    }

    private async Task SeedAsync(string scenarioId)
    {
        var runner = fixture.Services.GetRequiredService<ScenarioRunner>();
        await runner.ResetAndRunAsync([SeedSpec.Parse(scenarioId)]);
    }

    private async Task<(Stage Stage, IReadOnlyList<Match> Matches)> LoadCupStageAsync(string competitionNamePrefix)
    {
        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();

        var summary = (await competitions.ListAsync())
            .Should()
            .ContainSingle(item => item.Name.Value.StartsWith(competitionNamePrefix, StringComparison.Ordinal))
            .Subject;
        var competition = (await competitions.GetByIdForUpdateAsync(summary.Id))!;
        var allStages = await stages.GetByIdsForUpdateAsync(competition.StageIds);
        var stage = allStages.OrderBy(item => item.Id.Value).First();
        var stageMatches = await matches.ListByStageForUpdateAsync(stage.Id);
        return (stage, stageMatches);
    }
}
