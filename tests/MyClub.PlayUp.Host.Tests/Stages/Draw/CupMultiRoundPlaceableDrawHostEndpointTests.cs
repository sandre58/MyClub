// -----------------------------------------------------------------------
// <copyright file="CupMultiRoundPlaceableDrawHostEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Tests.Support;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-4")]
[Trait("Category", "Integration")]
public sealed class CupMultiRoundPlaceableDrawHostEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 5, 11, 30, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Cup_tree_draw_publish_and_apply_via_http_counts_eight_placeable_slotsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (stageId, competitionId) = await SeedCupTreeWithDrawRulesAsync(factory, teamCount: 8);

        using var client = factory.CreateClient();
        using var createDraw = await client.PostAsJsonAsync(
            $"/api/stages/{stageId.Value}/draws",
            new CreateDrawRequest(DrawResolutionKind.Slot),
            HostJson.Options);
        createDraw.StatusCode.Should().Be(HttpStatusCode.Created);
        var summary = await createDraw.Content.ReadFromJsonAsync<DrawSummaryDto>(HostJson.Options);
        var drawId = summary!.DrawId;

        using var inputs = await client.PostAsJsonAsync(
            $"/api/stages/{stageId.Value}/draws/{drawId}/inputs",
            new ConfigureDrawInputsRequest(),
            HostJson.Options);
        inputs.EnsureSuccessStatusCode();

        using var generate = await client.PostAsync(
            $"/api/stages/{stageId.Value}/draws/{drawId}/generate",
            content: null);
        generate.StatusCode.Should().Be(HttpStatusCode.OK);

        using var publish = await client.PostAsync(
            $"/api/stages/{stageId.Value}/draws/{drawId}/publish",
            content: null);
        publish.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var apply = await client.PostAsync(
            $"/api/stages/{stageId.Value}/draws/{drawId}/apply",
            content: null);
        apply.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var schematicResponse = await client.GetAsync($"/api/stages/{stageId.Value}/schematic");
        schematicResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var schematic = await schematicResponse.Content.ReadFromJsonAsync<StageSchematicDto>(HostJson.Options);
        schematic!.Cases.Should().Contain(place =>
            place.FormPosition.SlotKey == "T2-S1" && place.Placeable == false);

        using var overviewResponse = await client.GetAsync($"/api/stages/{stageId.Value}");
        overviewResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var overview = await overviewResponse.Content.ReadFromJsonAsync<StageOverviewDto>(HostJson.Options);
        overview!.Slots.Should().Contain(slot =>
            slot.SlotKey == "T2-S1" && slot.Placeable == false);
        overview.SlotDrawDisplayMetrics!.PlaceCount.Should().Be(8);

        using var structureResponse = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        structureResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var structure = await structureResponse.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        structure!.Stages.Should().ContainSingle(stage => stage.StageId == stageId.Value)
            .Which.SlotCount.Should().Be(8);
    }

    [IntegrationFact]
    public async Task Put_qualification_rules_to_round_two_slot_returns_409_CupBeyondEntryRoundSlotAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (cupStageId, groupsStageId, _) = await SeedGroupsToCupTreeAsync(factory);

        using var client = factory.CreateClient();
        using var response = await client.PutAsJsonAsync(
            $"/api/stages/{groupsStageId.Value}/qualification-rules",
            new ReplaceStageQualificationRulesRequest(
            await HostStageRulesHttpHelpers.QualificationVersionAsync(factory, groupsStageId.Value),
            [
                new QualificationIntentRequest(
                    Guid.NewGuid(),
                    1,
                    QualificationIntentSourceKind.Overall,
                    1,
                    1,
                    cupStageId.Value,
                    DestinationSlotKeys: ["T2-S1"])
            ]),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    [IntegrationFact]
    public async Task Put_qualification_rules_to_third_place_slot_returns_409_CupBeyondEntryRoundSlotAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (cupStageId, groupsStageId, _) = await SeedGroupsToCupTreeAsync(factory, thirdPlace: true);

        using var client = factory.CreateClient();
        using var response = await client.PutAsJsonAsync(
            $"/api/stages/{groupsStageId.Value}/qualification-rules",
            new ReplaceStageQualificationRulesRequest(
            await HostStageRulesHttpHelpers.QualificationVersionAsync(factory, groupsStageId.Value),
            [
                new QualificationIntentRequest(
                    Guid.NewGuid(),
                    1,
                    QualificationIntentSourceKind.Overall,
                    1,
                    1,
                    cupStageId.Value,
                    DestinationSlotKeys: ["PF-S1"])
            ]),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    [IntegrationFact]
    public async Task Put_progression_rules_to_round_two_slot_returns_409_CupBeyondEntryRoundSlotAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (cupStageId, sourceStageId, roundId, _) = await SeedKnockoutFeedingCupTreeAsync(factory);

        using var client = factory.CreateClient();
        using var response = await client.PutAsJsonAsync(
            $"/api/stages/{sourceStageId.Value}/progression-rules",
            new ReplaceStageProgressionRulesRequest(
            await HostStageRulesHttpHelpers.ProgressionVersionAsync(factory, sourceStageId.Value),
            [
                new ProgressionIntentRequest(
                    IntentId: null,
                    Order: 1,
                    RoundId: roundId,
                    Outcome: ProgressionOutcome.Winner,
                    DestinationStageId: cupStageId.Value,
                    DestinationSlotKeys: ["T2-S1"])
            ]),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    [IntegrationFact]
    public async Task Put_progression_rules_to_third_place_slot_returns_409_CupBeyondEntryRoundSlotAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (cupStageId, sourceStageId, roundId, _) = await SeedKnockoutFeedingCupTreeAsync(factory, thirdPlace: true);

        using var client = factory.CreateClient();
        using var response = await client.PutAsJsonAsync(
            $"/api/stages/{sourceStageId.Value}/progression-rules",
            new ReplaceStageProgressionRulesRequest(
            await HostStageRulesHttpHelpers.ProgressionVersionAsync(factory, sourceStageId.Value),
            [
                new ProgressionIntentRequest(
                    IntentId: null,
                    Order: 1,
                    RoundId: roundId,
                    Outcome: ProgressionOutcome.Winner,
                    DestinationStageId: cupStageId.Value,
                    DestinationSlotKeys: ["PF-S1"])
            ]),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    [IntegrationFact]
    public async Task Post_qualification_apply_to_round_two_slot_returns_409_CupBeyondEntryRoundSlotAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (_, groupsStageId, _) = await SeedGroupsQualificationApplyToCupSlotAsync(factory, "T2-S1");

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(
            $"/api/stages/{groupsStageId.Value}/qualification/apply",
            content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    [IntegrationFact]
    public async Task Post_qualification_apply_to_third_place_slot_returns_409_CupBeyondEntryRoundSlotAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (_, groupsStageId, _) = await SeedGroupsQualificationApplyToCupSlotAsync(factory, "PF-S1", thirdPlace: true);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(
            $"/api/stages/{groupsStageId.Value}/qualification/apply",
            content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    [IntegrationFact]
    public async Task Post_apply_progression_to_round_two_slot_returns_409_CupBeyondEntryRoundSlotAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (sourceStageId, fixtureId, _) = await SeedKnockoutProgressionApplyToCupSlotAsync(factory, "T2-S1");

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(
            $"/api/stages/{sourceStageId.Value}/fixtures/{fixtureId.Value}/apply-progression",
            content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    [IntegrationFact]
    public async Task Post_apply_progression_to_third_place_slot_returns_409_CupBeyondEntryRoundSlotAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (sourceStageId, fixtureId, _) = await SeedKnockoutProgressionApplyToCupSlotAsync(
            factory,
            "PF-S1",
            thirdPlace: true);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(
            $"/api/stages/{sourceStageId.Value}/fixtures/{fixtureId.Value}/apply-progression",
            content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    private async Task<(StageId StageId, Guid CompetitionId)> SeedCupTreeWithDrawRulesAsync(
        PlayUpWebApplicationFactory factory,
        int teamCount)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Cup placeable draw", _clock)
            .WithTeams(teamCount)
            .WithStructure(StructureIntent.CupTree(4, 3, thirdPlaceEnabled: false));
        var stage = situation.RequirePrimaryStage();
        stage.ReplaceManualEntries(
            [.. situation.Competition.Entries.Select(entry => entry.Id)],
            _clock);
        ReplaceStageDrawRules.Execute(
            stage,
            new StageDraws(stage.Id),
            situation.Competition,
            new DrawRules(DrawMode.Random),
            _clock);
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return (stage.Id, situation.Competition.Id.Value);
    }

    private async Task<(StageId CupStageId, StageId GroupsStageId, Guid CompetitionId)> SeedGroupsToCupTreeAsync(
        PlayUpWebApplicationFactory factory,
        bool thirdPlace = false)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Cup feed guard", _clock).WithTeams(8);
        situation.WithStructure(StructureIntent.CupTree(4, 3, thirdPlaceEnabled: thirdPlace));
        var cup = situation.RequirePrimaryStage();
        cup.ReplaceManualEntries(
            [.. situation.Competition.Entries.Select(entry => entry.Id)],
            _clock);
        var groups = AddCompetitionStage.Execute(
            situation.Competition,
            StructureIntent.Groups(2, 4),
            _clock);
        groups.ReplaceManualEntries(
            [.. situation.Competition.Entries.Select(entry => entry.Id)],
            _clock);

        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        competitions.Add(situation.Competition);
        stages.Add(cup);
        stages.Add(groups);
        await unitOfWork.SaveChangesAsync();
        return (cup.Id, groups.Id, situation.Competition.Id.Value);
    }

    private async Task<(StageId CupStageId, StageId SourceStageId, Guid RoundId, Guid CompetitionId)>
        SeedKnockoutFeedingCupTreeAsync(
            PlayUpWebApplicationFactory factory,
            bool thirdPlace = false)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Prog PUT guard", _clock).WithTeams(10);
        situation.WithStructure(StructureIntent.CupTree(4, 3, thirdPlaceEnabled: thirdPlace));
        var cup = situation.RequirePrimaryStage();
        var source = AddCompetitionStage.Execute(
            situation.Competition,
            StructureIntent.Cup(2, "Playoff"),
            _clock);
        var roundId = source.Rounds[0].Id.Value;

        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        competitions.Add(situation.Competition);
        stages.Add(cup);
        stages.Add(source);
        await unitOfWork.SaveChangesAsync();
        return (cup.Id, source.Id, roundId, situation.Competition.Id.Value);
    }

    private async Task<(StageId CupStageId, StageId GroupsStageId, Guid CompetitionId)>
        SeedGroupsQualificationApplyToCupSlotAsync(
            PlayUpWebApplicationFactory factory,
            string slotKey,
            bool thirdPlace = false)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Qual apply guard", _clock).WithTeams(8);
        situation.WithStructure(StructureIntent.CupTree(4, 3, thirdPlaceEnabled: thirdPlace));
        var cup = situation.RequirePrimaryStage();
        var league = AddCompetitionStage.Execute(
            situation.Competition,
            StructureIntent.Championship("League"),
            _clock);
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        league.ReplaceManualEntries(entries, _clock);
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(cup.Id, slotKey))
            ]),
            _clock);
        var matchday = league.AddMatchday(1, _clock);
        var persistedMatches = new List<Match>();
        for (var home = 0; home < entries.Length; home++)
        {
            for (var away = home + 1; away < entries.Length; away++)
            {
                var addFixture = league.AddFixture(matchday.Id, _clock);
                var match = Match.Create(league.CompetitionId, league.Id, entries[home], entries[away], _clock);
                league.AttachMatch(addFixture.Id, match.Id, legIndex: 1, _clock);
                match.Start(_clock);
                match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
                persistedMatches.Add(match);
            }
        }

        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        competitions.Add(situation.Competition);
        stages.Add(cup);
        stages.Add(league);
        foreach (var match in persistedMatches)
        {
            matches.Add(match);
        }

        await unitOfWork.SaveChangesAsync();
        return (cup.Id, league.Id, situation.Competition.Id.Value);
    }

    private async Task<(StageId SourceStageId, FixtureId FixtureId, Guid CompetitionId)>
        SeedKnockoutProgressionApplyToCupSlotAsync(
            PlayUpWebApplicationFactory factory,
            string slotKey,
            bool thirdPlace = false)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Prog apply guard", _clock).WithTeams(2);
        situation.WithStructure(StructureIntent.CupTree(4, 3, thirdPlaceEnabled: thirdPlace));
        var cup = situation.RequirePrimaryStage();
        var source = AddCompetitionStage.Execute(
            situation.Competition,
            StructureIntent.Cup(2, "Playoff"),
            _clock);
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        source.ReplaceManualEntries(entries, _clock);
        var addFixture = source.FindFixtureByBracketPairKey("P1")
                      ?? source.AddFixture(source.Rounds[0].Id, _clock, source.Slots[0].SlotKey, source.Slots[1].SlotKey, "P1");
        source.ReplaceRegulation(
            source.Regulation.WithProgressionRules(
                new ProgressionRules(
                [
                    new ProgressionPath(
                        addFixture.BracketPairKey ?? "P1",
                        ProgressionOutcome.Winner,
                        PathDestination.ForSlot(cup.Id, slotKey))
                ])),
            _clock);
        var match = Match.Create(source.CompetitionId, source.Id, entries[0], entries[1], _clock);
        source.AttachMatch(addFixture.Id, match.Id, legIndex: 1, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);

        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        competitions.Add(situation.Competition);
        stages.Add(cup);
        stages.Add(source);
        matches.Add(match);
        await unitOfWork.SaveChangesAsync();
        return (source.Id, addFixture.Id, situation.Competition.Id.Value);
    }

    private static string? GetCode(ProblemDetails problem) =>
        !problem.Extensions.TryGetValue("code", out var raw) || raw is null
            ? null
            : raw switch
            {
                string text => text,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
                _ => raw.ToString()
            };
}
