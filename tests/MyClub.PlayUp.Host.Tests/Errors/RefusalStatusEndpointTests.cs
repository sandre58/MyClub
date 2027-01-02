// -----------------------------------------------------------------------
// <copyright file="RefusalStatusEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Tests.Support;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-2")]
[Trait("Category", "Integration")]
public sealed class RefusalStatusEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Put_regulation_returns_400_for_team_limits_outside_the_static_limitsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "Limits");

        foreach (var (minimum, maximum) in new[] { (0, 16), (8, 4), (2, 257) })
        {
            using var response = await client.PutAsJsonAsync(
                $"/api/competitions/{competitionId}/regulation",
                new ReplaceRegulationRequest(minimum, maximum, 45, 2, 15, 3, 1, 0, await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId)),
                HostJson.Options);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(ApplicationErrorCodes.EntryRulesOutOfRange);
        }
    }

    [IntegrationFact]
    public async Task Put_swiss_settings_returns_400_for_a_team_count_outside_the_static_limitsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await CreateStageAsync(
            client,
            new ConfigureStructureRequest(StructureFormatKind.Swiss, SwissRoundCount: 3, SwissTeamCount: 8));

        foreach (var teamCount in new[] { 1, 257 })
        {
            using var response = await client.PutAsJsonAsync(
                $"/api/stages/{stageId}/swiss-settings",
                new ReplaceStageSwissSettingsRequest(3, teamCount),
                HostJson.Options);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(ApplicationErrorCodes.InvalidStructureIntent);
        }
    }

    [IntegrationFact]
    public async Task Put_cup_shape_returns_409_on_a_stage_that_is_not_a_cup_treeAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await CreateStageAsync(client, new ConfigureStructureRequest(StructureFormatKind.Cup, BracketSize: 8));

        using var response = await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/cup-shape",
            new ReplaceCupShapeRequest(2, false),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(ApplicationErrorCodes.CupShapeNotApplicable);
    }

    [IntegrationFact]
    public async Task Apply_progression_returns_409_on_a_swiss_matchday_fixtureAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "Progression");
        StructureViewDto? view = null;
        for (var index = 0; index < 4; index++)
        {
            using var added = await client.PostAsJsonAsync(
                $"/api/competitions/{competitionId}/entries",
                new AddEntryRequest($"Team {index}"),
                HostJson.Options);
            added.EnsureSuccessStatusCode();
            view = await added.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        }

        var entries = view!.Participants.Entries.Select(entry => entry.EntryId).ToArray();
        using var configured = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Swiss, SwissRoundCount: 3, SwissTeamCount: 4),
            HostJson.Options);
        configured.EnsureSuccessStatusCode();
        var stageId = (await configured.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Format.PrimaryStageId!.Value;
        (await client.PutAsJsonAsync($"/api/stages/{stageId}/manual-entries", new ReplaceStageManualEntriesRequest(entries, []), HostJson.Options))
            .EnsureSuccessStatusCode();
        for (var index = 0; index < entries.Length; index++)
        {
            (await client.PutAsJsonAsync(
                $"/api/stages/{stageId}/slots/S{index + 1}/assignment",
                new AssignEntryToSlotRequest(entries[index], null),
                HostJson.Options)).EnsureSuccessStatusCode();
        }

        (await HostStageHttpHelpers.PostPrepareAsync(client, stageId)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/matches/materialize-from-slots",
            new MaterializeCupFromOccupiedSlotsRequest(null, true),
            HostJson.Options)).EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(new StageId(stageId));
        var fixtureId = stage!.Matchdays.Single().Fixtures[0].Id.Value;

        using var response = await client.PostAsync(
            $"/api/stages/{stageId}/fixtures/{fixtureId}/apply-progression",
            null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(ApplicationErrorCodes.ProgressionRequiresRound);
    }

    [IntegrationFact]
    public async Task Static_match_and_standing_rule_values_return_400Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "Values");
        var stageId = await CreateStageAsync(client, new ConfigureStructureRequest(StructureFormatKind.Championship));
        var regulationRequest = new ReplaceRegulationRequest(2, 16, 45, 2, 15, 3, 1, 0, await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId));
        var matchRulesRequest = new ReplaceStageMatchRulesRequest(45, 2, 15);
        var replaceStageStandingRulesRequest = new ReplaceStageStandingRulesRequest(3, 1, 0, [RankingCriterion.Points]);

        var cases = new (string Url, object Body, string Code)[]
        {
            (regulation(), regulationRequest with { DurationPerPeriod = 0 }, RulesErrorCodes.MatchDurationInvalid),
            (regulation(), regulationRequest with { NumberOfPeriods = 0 }, RulesErrorCodes.MatchDurationInvalid),
            (regulation(), regulationRequest with { ForfeitWinnerGoals = -1 }, RulesErrorCodes.AdministrativeResultPolicyInvalid),
            (regulation(), regulationRequest with { HasPenaltyShootout = true, PenaltyInitialKicksPerTeam = 0 }, RulesErrorCodes.PenaltyShootoutPolicyInvalid),
            (regulation(), regulationRequest with { HasExtraTime = true, ExtraTimeDurationPerPeriod = 0, ExtraTimeNumberOfPeriods = 2 }, RulesErrorCodes.ExtraTimePolicyInvalid),
            (regulation(), regulationRequest with { RankingCriteria = [RankingCriterion.Points, RankingCriterion.Points] }, RulesErrorCodes.RankingCriteriaInvalid),
            (regulation(), regulationRequest with { HeadToHeadMode = (HeadToHeadMode)99 }, RulesErrorCodes.HeadToHeadModeInvalid),
            (regulation(), regulationRequest with { AllowedTypes = [DisciplinaryType.Red, DisciplinaryType.Red] }, RulesErrorCodes.DisciplinaryRulesInvalid),
            (stage("match-rules"), matchRulesRequest with { HalfTimeDuration = -1 }, RulesErrorCodes.MatchDurationInvalid),
            (stage("standing-rules"), replaceStageStandingRulesRequest with { RankingCriteria = [] }, RulesErrorCodes.RankingCriteriaInvalid),
            (stage("standing-rules"), new { winPoints = 3, drawPoints = 1, lossPoints = 0 }, RulesErrorCodes.RankingCriteriaInvalid)
        };

        foreach (var (url, body, code) in cases)
        {
            using var response = await client.PutAsJsonAsync(url, body, HostJson.Options);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, code);
            (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(code);
        }

        return;

        string regulation() => $"/api/competitions/{competitionId}/regulation";
        string stage(string rules) => $"/api/stages/{stageId}/{rules}";
    }

    [IntegrationFact]
    public async Task Static_tie_format_and_draw_rule_values_return_400Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await CreateStageAsync(client, new ConfigureStructureRequest(StructureFormatKind.Cup, BracketSize: 8));

        using var tieFormat = await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/tie-format",
            new ReplaceStageDefaultTieFormatRequest(NumberOfLegs: 3),
            HostJson.Options);
        using var edits = await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/tie-format-edits",
            new ApplyStageTieFormatEditsRequest(true, new ReplaceStageDefaultTieFormatRequest(HasAwayGoalsRule: true)),
            HostJson.Options);
        using var round = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/rounds",
            new AddStageRoundRequest("Extra", 2, false),
            HostJson.Options);
        using var drawRules = await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/draw-rules",
            new ReplaceStageDrawRulesRequest(Mode: DrawMode.Random, NumberOfPots: 1),
            HostJson.Options);

        foreach (var response in new[] { tieFormat, edits, round })
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(RulesErrorCodes.TieFormatInvalid);
        }

        drawRules.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HostProblemDetails.ReadCodeAsync(drawRules)).Should().Be(RulesErrorCodes.DrawRulesInvalid);
    }

    [IntegrationFact]
    public async Task Add_group_returns_400_for_a_capacity_below_twoAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await CreateStageAsync(
            client,
            new ConfigureStructureRequest(StructureFormatKind.Groups, GroupCount: 2, ParticipantsPerGroup: 4));

        using var response = await client.PostAsJsonAsync($"/api/stages/{stageId}/groups", new AddStageGroupRequest("C", 1), HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(ApplicationErrorCodes.GroupCapacityOutOfRange);
    }

    [IntegrationFact]
    public async Task Put_cup_shape_separates_impossible_shapes_from_the_stored_tree_limitsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await CreateStageAsync(
            client,
            new ConfigureStructureRequest(StructureFormatKind.Cup, FirstRoundConfrontations: 4, RoundCount: 3));

        foreach (var (roundCount, thirdPlace) in new[] { (0, false), (9, false), (1, true) })
        {
            using var invalid = await client.PutAsJsonAsync(
                $"/api/stages/{stageId}/cup-shape",
                new ReplaceCupShapeRequest(roundCount, thirdPlace),
                HostJson.Options);

            invalid.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await HostProblemDetails.ReadCodeAsync(invalid)).Should().Be(ApplicationErrorCodes.CupShapeOutOfRange);
        }

        using var refused = await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/cup-shape",
            new ReplaceCupShapeRequest(4, false),
            HostJson.Options);

        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(refused)).Should().Be(StageErrorCodes.CupTreeInvalid);
    }

    private static async Task<Guid> CreateCompetitionAsync(HttpClient client, string prefix)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/competitions",
            new CreateCompetitionRequest($"{prefix} {Guid.CreateVersion7():N}"),
            HostJson.Options);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options))!.Id;
    }

    private static async Task<Guid> CreateStageAsync(HttpClient client, ConfigureStructureRequest request)
    {
        var competitionId = await CreateCompetitionAsync(client, request.Format.ToString());
        using var response = await client.PostAsJsonAsync($"/api/competitions/{competitionId}/structure", request, HostJson.Options);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Format.PrimaryStageId!.Value;
    }
}
