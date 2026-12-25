// -----------------------------------------------------------------------
// <copyright file="CupTreeLot4ReadEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-1")]
[Trait("Category", "Integration")]
public sealed class CupTreeLot4ReadEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Get_structure_shaped_cup_partial_gauge_after_round_one_onlyAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (competitionId, stageId) = await CreatePersistedTreeAsync(
            factory,
            StructureIntent.CupTree(4, 3, thirdPlaceEnabled: true),
            8);
        await HostPrepareAndMaterializeRoundOneAsync(factory, client, stageId);

        using var response = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var gauge = document.RootElement
            .GetProperty("stages")[0]
            .GetProperty("matchProductionPresentation")
            .GetProperty("primaryGauge");
        gauge.GetProperty("capacity").GetInt32().Should().Be(8);
        gauge.GetProperty("current").GetInt32().Should().Be(4);
        gauge.GetProperty("messageCode").GetString().Should().Be(
            StructureMatchProductionMessageCodes.Partial);
    }

    [IntegrationFact]
    public async Task Get_structure_exposes_cup_shape_and_entry_places_on_tree_phaseAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (competitionId, _) = await CreatePersistedTreeAsync(factory, StructureIntent.CupTree(8, 4, thirdPlaceEnabled: true), 16);

        using var response = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var stage = document.RootElement.GetProperty("stages")[0];

        stage.GetProperty("compositionCapacity").GetInt32().Should().Be(16);
        stage.GetProperty("roundCount").GetInt32().Should().Be(5);
        var cupShape = stage.GetProperty("cupShape");
        cupShape.GetProperty("firstRoundConfrontations").GetInt32().Should().Be(8);
        cupShape.GetProperty("roundCount").GetInt32().Should().Be(4);
        cupShape.GetProperty("thirdPlace").GetBoolean().Should().BeTrue();
        stage.TryGetProperty("cupTreeRounds", out var rounds).Should().BeTrue();
        rounds.GetArrayLength().Should().Be(5);
    }

    [IntegrationFact]
    public async Task Get_structure_12_6_3_exposes_twenty_four_entry_placesAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (competitionId, _) = await CreatePersistedTreeAsync(factory, StructureIntent.CupTree(12, 3, thirdPlaceEnabled: false), 24);

        using var response = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var stage = document.RootElement.GetProperty("stages")[0];
        stage.GetProperty("compositionCapacity").GetInt32().Should().Be(24);
        stage.GetProperty("cupShape").GetProperty("roundCount").GetInt32().Should().Be(3);
        stage.GetProperty("roundCount").GetInt32().Should().Be(3);
    }

    [IntegrationFact]
    public async Task Get_schematic_exposes_feed_wires_on_tree_phaseAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (_, stageId) = await CreatePersistedTreeAsync(
            factory,
            StructureIntent.CupTree(8, 4, thirdPlaceEnabled: true),
            16);

        using var schematicResponse = await client.GetAsync($"/api/stages/{stageId}/schematic");
        schematicResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await schematicResponse.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("cupShape").GetProperty("roundCount").GetInt32().Should().Be(4);
        document.RootElement.TryGetProperty("feedWires", out var wires).Should().BeTrue();
        wires.GetArrayLength().Should().BeGreaterThan(0);
    }

    [IntegrationFact]
    public async Task Get_stage_overview_exposes_cup_tree_round_number_not_cup_shapeAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (_, stageId) = await CreatePersistedTreeAsync(
            factory,
            StructureIntent.CupTree(4, 3, thirdPlaceEnabled: true),
            8);

        using var response = await client.GetAsync($"/api/stages/{stageId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.TryGetProperty("cupShape", out _).Should().BeFalse();
        var roundNumbers = document.RootElement
            .GetProperty("rounds")
            .EnumerateArray()
            .Select(round => round.GetProperty("cupTreeRoundNumber").GetInt32())
            .OrderBy(value => value == 0 ? int.MaxValue : value)
            .ToArray();
        roundNumbers.Should().Equal(1, 2, 3, 0);
    }

    [IntegrationFact]
    public async Task Get_overview_and_attention_after_finished_quarter_expose_apply_progressionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (competitionId, stageId) = await CreatePersistedTreeAsync(
            factory,
            StructureIntent.CupTree(4, 2, thirdPlaceEnabled: false),
            8);
        await HostPrepareAndMaterializeRoundOneAsync(factory, client, stageId);

        var fixtureId = await FinishPairWithoutProgressionAsync(factory, stageId, "P1");
        fixtureId.Should().NotBeNull();

        using var attention = await client.GetAsync($"/api/competitions/{competitionId}/attention");
        using var attentionDoc = JsonDocument.Parse(await attention.Content.ReadAsStringAsync());
        attentionDoc.RootElement.GetProperty("items")
            .EnumerateArray()
            .Select(item => item.GetProperty("source").GetString())
            .Should()
            .Contain(NeedsAttentionAssembler.SourceProgressionPending);

        using var overview = await client.GetAsync($"/api/competitions/{competitionId}/overview");
        using var overviewDoc = JsonDocument.Parse(await overview.Content.ReadAsStringAsync());
        var codes = overviewDoc.RootElement
            .GetProperty("availableActions")
            .EnumerateArray()
            .Select(action => action.GetProperty("code").GetString())
            .ToArray();
        codes.Should().Contain(OverviewAssembler.ActionApplyProgression);
        overviewDoc.RootElement.GetProperty("naturalProgression")
            .GetProperty("code")
            .GetString()
            .Should()
            .Be(OverviewAssembler.ActionApplyProgression);
    }

    [IntegrationFact]
    public async Task Get_structure_after_stage_start_offers_later_round_materialize_when_eligibleAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (competitionId, stageId) = await CreatePersistedTreeAsync(
            factory,
            StructureIntent.CupTree(4, 2, thirdPlaceEnabled: false),
            8);
        await HostPrepareAndMaterializeRoundOneAsync(factory, client, stageId);
        await PostOkAsync(client, HostUris.Start(new StageId(stageId)));

        using var overview = await client.GetAsync($"/api/competitions/{competitionId}/overview");
        using var overviewDoc = JsonDocument.Parse(await overview.Content.ReadAsStringAsync());
        var codes = overviewDoc.RootElement
            .GetProperty("availableActions")
            .EnumerateArray()
            .Select(action => action.GetProperty("code").GetString())
            .ToArray();
        codes.Should().Contain(OverviewAssembler.ActionMaterializeFromOccupiedSlots);

        using var structure = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        using var structureDoc = JsonDocument.Parse(await structure.Content.ReadAsStringAsync());
        var materialize = structureDoc.RootElement.GetProperty("stages")[0].GetProperty("materialize");
        materialize.GetProperty("commandEnabled").GetBoolean().Should().BeTrue();
        materialize.GetProperty("confrontations")
            .EnumerateArray()
            .Any(row => row.GetProperty("cupTreeRoundNumber").GetInt32() > 1 && row.GetProperty("eligible").GetBoolean())
            .Should()
            .BeTrue();

        var presentation = structureDoc.RootElement.GetProperty("stages")[0].GetProperty("matchProductionPresentation");
        presentation.GetProperty("materialize").GetProperty("enabled").GetBoolean().Should().BeTrue();
        presentation.GetProperty("materialize").GetProperty("visible").GetBoolean().Should().BeTrue();
    }

    [IntegrationFact]
    public async Task Get_structure_after_stage_start_hides_matchs_materialize_when_no_eligible_pairsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (competitionId, stageId) = await CreatePersistedTreeAsync(
            factory,
            StructureIntent.CupTree(4, 2, thirdPlaceEnabled: false),
            8);
        await HostPrepareAndMaterializeRoundOneAsync(factory, client, stageId);
        await PostOkAsync(client, HostUris.Start(new StageId(stageId)));
        await PostJsonOkAsync(
            client,
            HostUris.MaterializeFromSlots(new StageId(stageId)),
            new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));

        using var overview = await client.GetAsync($"/api/competitions/{competitionId}/overview");
        using var overviewDoc = JsonDocument.Parse(await overview.Content.ReadAsStringAsync());
        overviewDoc.RootElement.GetProperty("availableActions")
            .EnumerateArray()
            .Select(action => action.GetProperty("code").GetString())
            .Should()
            .NotContain(OverviewAssembler.ActionMaterializeFromOccupiedSlots);

        using var structure = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        using var structureDoc = JsonDocument.Parse(await structure.Content.ReadAsStringAsync());
        var stage = structureDoc.RootElement.GetProperty("stages")[0];
        stage.GetProperty("materialize").GetProperty("commandEnabled").GetBoolean().Should().BeFalse();
        stage.GetProperty("materialize").GetProperty("eligibleCount").GetInt32().Should().Be(0);

        var materializePresentation = stage.GetProperty("matchProductionPresentation").GetProperty("materialize");
        materializePresentation.GetProperty("enabled").GetBoolean().Should().BeFalse();
        materializePresentation.GetProperty("visible").GetBoolean().Should().BeFalse();
    }

    [IntegrationFact]
    public async Task Get_structure_third_place_row_ineligible_until_both_semis_materializedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (competitionId, stageId) = await CreatePersistedTreeAsync(
            factory,
            StructureIntent.CupTree(4, 3, thirdPlaceEnabled: true),
            8);
        await HostPrepareAndMaterializeRoundOneAsync(factory, client, stageId);

        using var structure = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        using var document = JsonDocument.Parse(await structure.Content.ReadAsStringAsync());
        var rows = document.RootElement
            .GetProperty("stages")[0]
            .GetProperty("materialize")
            .GetProperty("confrontations")
            .EnumerateArray()
            .ToArray();
        rows.Single(row => row.GetProperty("key").GetString() == "PF-P1")
            .GetProperty("eligible")
            .GetBoolean()
            .Should()
            .BeFalse();
    }

    private async Task<(Guid CompetitionId, Guid StageId)> CreatePersistedTreeAsync(
        PlayUpWebApplicationFactory factory,
        StructureIntent intent,
        int teamCount)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Lot4-Reads", _clock).WithTeams(teamCount);
        situation.WithStructure(intent);
        var stage = situation.RequirePrimaryStage();
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return (situation.Competition.Id.Value, stage.Id.Value);
    }

    private static async Task HostPrepareAndMaterializeRoundOneAsync(
        PlayUpWebApplicationFactory factory,
        HttpClient client,
        Guid stageId)
    {
        await HostSeedCupTreeEntriesAsync(factory, new StageId(stageId), teamCount: 8);
        await PostOkAsync(client, HostUris.Prepare(new StageId(stageId)));
        await PostJsonOkAsync(
            client,
            HostUris.MaterializeFromSlots(new StageId(stageId)),
            new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));
    }

    private static async Task<Guid?> FinishPairWithoutProgressionAsync(
        PlayUpWebApplicationFactory factory,
        Guid stageId,
        string pairKey)
    {
        using var scope = factory.Services.CreateScope();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var stage = (await stages.GetByIdForUpdateAsync(new StageId(stageId)))!;
        var fixture = stage.FindFixtureByBracketPairKey(pairKey);
        if (fixture is null)
        {
            return null;
        }

        var leg = (await matches.ListByStageForUpdateAsync(stage.Id)).Single(match => fixture.MatchIds.Contains(match.Id));
        leg.Start(clock);
        leg.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), clock);
        await unitOfWork.SaveChangesAsync();
        return fixture.Id.Value;
    }

    private static async Task HostSeedCupTreeEntriesAsync(
        PlayUpWebApplicationFactory factory,
        StageId stageId,
        int teamCount)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var stage = (await stages.GetByIdForUpdateAsync(stageId))!;
        var competition = (await competitions.GetByIdForUpdateAsync(stage.CompetitionId))!;
        var entries = competition.Entries.Take(teamCount).ToArray();
        stage.ReplaceManualEntries([.. entries.Select(entry => entry.Id)], clock);
        for (var i = 0; i < teamCount; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i].Id, clock, ResolutionProvenance.Unverified());
        }

        await unitOfWork.SaveChangesAsync();
    }

    private static async Task PostOkAsync(HttpClient client, Uri uri)
    {
        using var response = await client.PostAsync(uri, content: null);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private static async Task PostJsonOkAsync<T>(HttpClient client, Uri uri, T body)
    {
        using var response = await client.PostAsJsonAsync(uri, body, HostJson.Options);
        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);
    }

    private static class HostUris
    {
        public static Uri Prepare(StageId stageId) =>
            new($"/api/stages/{stageId.Value}/prepare", UriKind.Relative);

        public static Uri Start(StageId stageId) =>
            new($"/api/stages/{stageId.Value}/start", UriKind.Relative);

        public static Uri MaterializeFromSlots(StageId stageId) =>
            new($"/api/stages/{stageId.Value}/matches/materialize-from-slots", UriKind.Relative);
    }
}
