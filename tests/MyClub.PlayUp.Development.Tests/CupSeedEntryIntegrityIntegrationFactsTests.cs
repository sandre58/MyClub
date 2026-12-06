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
    private static int CountEmptyEntrySlots(Stage stage) =>
        EntryRoundSlotKeys(stage).Count(key => stage.FindSlot(key)!.EntryId == null);

    private static IReadOnlyList<Match> EntryRoundMatchesMissingParticipants(Stage stage, IReadOnlyList<Match> matches)
    {
        var fixtures = stage.Rounds
            .SelectMany(round => round.Fixtures)
            .Where(fixture => !string.IsNullOrEmpty(fixture.BracketPairKey))
            .Where(fixture => stage.BracketPairs.Any(pair =>
                pair.PairKey == fixture.BracketPairKey && pair.RoundNumber == 1 && !pair.IsThirdPlace))
            .ToArray();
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

    private static IEnumerable<string> EntryRoundSlotKeys(Stage stage)
    {
        var pairs = stage.CupShape is not null
            ? stage.BracketPairs.Where(pair => pair.RoundNumber == 1 && !pair.IsThirdPlace)
            : stage.BracketPairs;
        foreach (var pair in pairs)
        {
            yield return pair.SlotAKey;
            yield return pair.SlotBKey;
        }
    }

    [Fact]
    public async Task Ctrl_o3_mat_S5_KnownDefect_started_with_all_empty_entry_placesAsync()
    {
        // Défaut connu, correctif séparé à venir.
        // Cible : SeedLifecycle ne doit pas démarrer une coupe 8 mono-tour tant que les places d'entrée sont vides.
        await SeedAsync("ctrl-o3-mat-recette");
        var (stage, matches) = await LoadCupStageAsync("CTRL-O3-MAT S5");

        stage.Status.Should().Be(StageStatus.Suspended);
        CountEmptyEntrySlots(stage).Should().Be(8);
        EntryRoundMatchesMissingParticipants(stage, matches).Should().BeEmpty(
            "mono-tour sans matérialisation : pas de confrontations du tour d'entrée créées avant le Start seed");
    }

    [Fact]
    public async Task Ctrl_o3_mat_S6_KnownDefect_started_with_partial_empty_entry_placesAsync()
    {
        // Défaut connu, correctif séparé à venir.
        // Cible : ne pas démarrer avec des paires du tour d'entrée incomplètes (2 / 8 placées).
        await SeedAsync("ctrl-o3-mat-recette");
        var (stage, matches) = await LoadCupStageAsync("CTRL-O3-MAT S6");

        stage.Status.Should().Be(StageStatus.Suspended);
        CountEmptyEntrySlots(stage).Should().Be(6);
        if (matches.Count > 0)
        {
            EntryRoundMatchesMissingParticipants(stage, matches).Should().NotBeEmpty();
        }
    }

    [Fact]
    public async Task Ctrl_o3_mat_S7_KnownDefect_started_with_population_shortfall_and_empty_bracketAsync()
    {
        // Défaut connu, correctif séparé à venir.
        // Cible : composition 5/8 et places d'entrée vides ne doivent pas passer en Running via le seed.
        await SeedAsync("ctrl-o3-mat-recette");
        var (stage, _) = await LoadCupStageAsync("CTRL-O3-MAT S7");

        stage.Status.Should().Be(StageStatus.Suspended);
        stage.CompositionEntries.Should().HaveCount(5);
        CountEmptyEntrySlots(stage).Should().Be(8);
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
            stage.Status is StageStatus.Running && stage.BracketPairs.Count > 0);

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
