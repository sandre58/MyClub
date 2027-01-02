// -----------------------------------------------------------------------
// <copyright file="ReplaceRulesListOrClearEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Tests.Support;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-3")]
[Trait("Category", "Integration")]
public sealed class ReplaceRulesListOrClearEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 30, 8, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Put_ambiguous_progression_body_returns_400_and_leaves_rules_unchanged_Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedStageWithRulesAsync(factory);
        using var client = factory.CreateClient();
        var uri = RulesUri(stageId, "progression-rules");

        await AssertRejectedAsync(client, uri, """{"expectedVersion":"v"}""");
        await AssertProgressionUnchangedAsync(factory, stageId);

        await AssertRejectedAsync(client, uri, """{"expectedVersion":"v","intents":[]}""");
        await AssertProgressionUnchangedAsync(factory, stageId);

        await AssertRejectedAsync(
            client,
            uri,
            """{"expectedVersion":"v","clear":true,"intents":[{"order":1,"roundId":"11111111-1111-1111-1111-111111111111","outcome":"Winner","destinationStageId":"22222222-2222-2222-2222-222222222222"}]}""");
        await AssertProgressionUnchangedAsync(factory, stageId);
    }

    [IntegrationFact]
    public async Task Put_clear_true_progression_returns_204_and_clears_rules_Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedStageWithRulesAsync(factory);
        using var client = factory.CreateClient();

        var version = await HostStageRulesHttpHelpers.ProgressionVersionAsync(factory, stageId.Value);
        using var response = await PutJsonAsync(client, RulesUri(stageId, "progression-rules"), $$"""{"clear":true,"expectedVersion":"{{version}}"}""");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var stage = await LoadAsync(factory, stageId);
        stage.Regulation.ProgressionRules.Should().BeNull();
        stage.Regulation.QualificationRules.Should().NotBeNull();
        stage.Regulation.FinalRankingRules.Should().NotBeNull();
    }

    [IntegrationFact]
    public async Task Put_ambiguous_qualification_body_returns_400_and_leaves_rules_unchanged_Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedStageWithRulesAsync(factory);
        using var client = factory.CreateClient();
        var uri = RulesUri(stageId, "qualification-rules");

        await AssertRejectedAsync(client, uri, """{"expectedVersion":"v"}""");
        await AssertQualificationUnchangedAsync(factory, stageId);

        await AssertRejectedAsync(client, uri, """{"expectedVersion":"v","intents":[]}""");
        await AssertQualificationUnchangedAsync(factory, stageId);

        await AssertRejectedAsync(
            client,
            uri,
            """{"expectedVersion":"v","clear":true,"intents":[{"intentId":"33333333-3333-3333-3333-333333333333","order":1,"sourceKind":"Overall","positionFrom":1,"positionTo":1,"destinationStageId":"22222222-2222-2222-2222-222222222222"}]}""");
        await AssertQualificationUnchangedAsync(factory, stageId);
    }

    [IntegrationFact]
    public async Task Put_clear_true_qualification_returns_204_and_clears_rules_Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedStageWithRulesAsync(factory);
        using var client = factory.CreateClient();

        var version = await HostStageRulesHttpHelpers.QualificationVersionAsync(factory, stageId.Value);
        using var response = await PutJsonAsync(client, RulesUri(stageId, "qualification-rules"), $$"""{"clear":true,"expectedVersion":"{{version}}"}""");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var stage = await LoadAsync(factory, stageId);
        stage.Regulation.QualificationRules.Should().BeNull();
        stage.Regulation.ProgressionRules.Should().NotBeNull();
        stage.Regulation.FinalRankingRules.Should().NotBeNull();
    }

    [IntegrationFact]
    public async Task Put_ambiguous_placement_award_body_returns_400_and_leaves_rules_unchanged_Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedStageWithRulesAsync(factory);
        using var client = factory.CreateClient();
        var uri = RulesUri(stageId, "final-ranking-rules");

        await AssertRejectedAsync(client, uri, """{"expectedVersion":"v"}""");
        await AssertPlacementUnchangedAsync(factory, stageId);

        await AssertRejectedAsync(client, uri, """{"expectedVersion":"v","paths":[]}""");
        await AssertPlacementUnchangedAsync(factory, stageId);

        await AssertRejectedAsync(
            client,
            uri,
            """{"expectedVersion":"v","clear":true,"paths":[{"outcome":"Winner","rank":1,"sourcePairKey":""}]}""");
        await AssertPlacementUnchangedAsync(factory, stageId);
    }

    [IntegrationFact]
    public async Task Put_clear_true_placement_award_returns_204_and_clears_rules_Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedStageWithRulesAsync(factory);
        using var client = factory.CreateClient();

        var version = await HostStageRulesHttpHelpers.FinalRankingVersionAsync(factory, stageId.Value);
        using var response = await PutJsonAsync(client, RulesUri(stageId, "final-ranking-rules"), $$"""{"clear":true,"expectedVersion":"{{version}}"}""");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var stage = await LoadAsync(factory, stageId);
        stage.Regulation.FinalRankingRules.Should().BeNull();
        stage.Regulation.ProgressionRules.Should().NotBeNull();
        stage.Regulation.QualificationRules.Should().NotBeNull();
    }

    private static async Task AssertRejectedAsync(HttpClient client, Uri uri, string json)
    {
        using var response = await PutJsonAsync(client, uri, json);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.RulesReplaceRequiresListOrClear);
    }

    private static async Task<HttpResponseMessage> PutJsonAsync(HttpClient client, Uri uri, string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await client.PutAsync(uri, content);
    }

    private static async Task AssertProgressionUnchangedAsync(PlayUpWebApplicationFactory factory, StageId stageId)
    {
        var stage = await LoadAsync(factory, stageId);
        stage.Regulation.ProgressionRules.Should().NotBeNull();
        stage.Regulation.ProgressionRules!.Paths.Should().ContainSingle()
            .Which.SourcePairKey.Should().Be("P1");
    }

    private static async Task AssertQualificationUnchangedAsync(PlayUpWebApplicationFactory factory, StageId stageId)
    {
        var stage = await LoadAsync(factory, stageId);
        stage.Regulation.QualificationRules.Should().NotBeNull();
        stage.Regulation.QualificationRules!.Paths.Should().ContainSingle()
            .Which.Order.Should().Be(1);
    }

    private static async Task AssertPlacementUnchangedAsync(PlayUpWebApplicationFactory factory, StageId stageId)
    {
        var stage = await LoadAsync(factory, stageId);
        stage.Regulation.FinalRankingRules.Should().NotBeNull();
        var path = stage.Regulation.FinalRankingRules!.Paths.Should().ContainSingle().Subject;
        path.SourcePairKey.Should().Be("P1");
        path.Rank.Should().Be(1);
    }

    private static async Task<Stage> LoadAsync(PlayUpWebApplicationFactory factory, StageId stageId)
    {
        using var scope = factory.Services.CreateScope();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId);
        stage.Should().NotBeNull();
        return stage;
    }

    private static Uri RulesUri(StageId stageId, string segment) =>
        new($"/api/stages/{stageId.Value}/{segment}", UriKind.Relative);

    private static string? GetCode(ProblemDetails problem) =>
        !problem.Extensions.TryGetValue("code", out var raw) || raw is null
            ? null
            : raw switch
            {
                string text => text,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
                _ => raw.ToString()
            };

    [IntegrationFact]
    public async Task Put_progression_Q7_refuses_loser_exit_from_third_place_confrontation_Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await SeedCupTreeWithThirdPlaceAsync(factory);
        var stage = await LoadAsync(factory, stageId);
        var thirdPlacePair = stage.BracketPairs.First(p => p.IsThirdPlace);
        var thirdPlaceRound = CupBracketRoundMapping.ResolveRoundOwningPair(
            stage.Rounds,
            stage.CupShape!,
            stage.BracketPairs,
            thirdPlacePair);
        thirdPlaceRound.Should().NotBeNull();

        using var response = await client.PutAsJsonAsync(
            RulesUri(stageId, "progression-rules"),
            new ReplaceStageProgressionRulesRequest(
            await HostStageRulesHttpHelpers.ProgressionVersionAsync(factory, stageId.Value),
            [
                new ProgressionIntentRequest(
                    IntentId: null,
                    Order: 1,
                    RoundId: thirdPlaceRound.Id.Value,
                    Outcome: ProgressionOutcome.Loser,
                    DestinationStageId: Guid.NewGuid())
            ]),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(RulesErrorCodes.ProgressionThirdPlaceExitForbidden);
    }

    [IntegrationFact]
    public async Task Put_progression_accepts_winner_exit_from_terminal_T2_P1_on_four_by_two_tree_Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (stageId, downstreamId) = await SeedCupTreeTwoRoundsAsync(factory);
        var stage = await LoadAsync(factory, stageId);
        var terminalRound = RequireCompetitiveRound(stage, roundNumber: 2);

        using var response = await client.PutAsJsonAsync(
            RulesUri(stageId, "progression-rules"),
            new ReplaceStageProgressionRulesRequest(
            await HostStageRulesHttpHelpers.ProgressionVersionAsync(factory, stageId.Value),
            [
                new ProgressionIntentRequest(
                    IntentId: null,
                    Order: 1,
                    RoundId: terminalRound.Id.Value,
                    Outcome: ProgressionOutcome.Winner,
                    DestinationStageId: downstreamId.Value)
            ]),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [IntegrationFact]
    public async Task Put_progression_refuses_winner_exit_from_intermediate_T2_P1_on_four_by_three_tree_Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await SeedCupTreeThreeRoundsAsync(factory);
        var stage = await LoadAsync(factory, stageId);
        var intermediateRound = RequireCompetitiveRound(stage, roundNumber: 2);

        using var response = await client.PutAsJsonAsync(
            RulesUri(stageId, "progression-rules"),
            new ReplaceStageProgressionRulesRequest(
            await HostStageRulesHttpHelpers.ProgressionVersionAsync(factory, stageId.Value),
            [
                new ProgressionIntentRequest(
                    IntentId: null,
                    Order: 1,
                    RoundId: intermediateRound.Id.Value,
                    Outcome: ProgressionOutcome.Winner,
                    DestinationStageId: Guid.NewGuid())
            ]),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(RulesErrorCodes.ProgressionRulesInvalid);
    }

    private static Round RequireCompetitiveRound(Stage stage, int roundNumber)
    {
        var shape = stage.CupShape!;
        var pair = stage.BracketPairs.First(p => !p.IsThirdPlace && p.RoundNumber == roundNumber);
        var round = CupBracketRoundMapping.ResolveRoundOwningPair(
            stage.Rounds,
            shape,
            stage.BracketPairs,
            pair);
        round.Should().NotBeNull();
        return round;
    }

    private async Task<StageId> SeedCupTreeWithThirdPlaceAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Cup third", _clock).WithTeams(8);
        situation.WithStructure(
            StructureIntent.CupTree(firstRoundConfrontations: 8, roundCount: 4, thirdPlaceEnabled: true));
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return situation.PrimaryStage!.Id;
    }

    private async Task<StageId> SeedCupTreeThreeRoundsAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Cup three rounds", _clock).WithTeams(8);
        situation.WithStructure(
            StructureIntent.CupTree(firstRoundConfrontations: 4, roundCount: 3, thirdPlaceEnabled: false));
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return situation.PrimaryStage!.Id;
    }

    private async Task<(StageId CupStageId, StageId DownstreamStageId)> SeedCupTreeTwoRoundsAsync(
        PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Cup two rounds", _clock).WithTeams(4);
        situation.WithStructure(
            StructureIntent.CupTree(firstRoundConfrontations: 4, roundCount: 2, thirdPlaceEnabled: false));
        var downstream = situation.AddBareStage("Final");
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return (situation.PrimaryStage!.Id, downstream.Id);
    }

    private async Task<StageId> SeedStageWithRulesAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Rules replace body", _clock)
            .WithTeams("Home FC", "Away FC");
        var source = situation.AddKnockoutStage("QF", "R1", ["S1", "S2"]);
        var destination = situation.AddBareStage("SF");
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(destination.Id))
            ]),
            _clock,
            [source, destination]);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(destination.Id))
            ]),
            _clock);
        source.ReplaceFinalRankingRules(
            new FinalRankingRules(
            [
                new FinalRankingPath("P1", ProgressionOutcome.Winner, 1)
            ]),
            _clock);

        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return source.Id;
    }
}
