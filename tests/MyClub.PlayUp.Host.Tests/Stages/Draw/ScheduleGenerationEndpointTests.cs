// -----------------------------------------------------------------------
// <copyright file="ScheduleGenerationEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Scheduling;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-1")]
[Trait("Category", "Integration")]
public sealed class ScheduleGenerationEndpointTests(HostPostgresFixture fixture)
{
    private static readonly DateTimeOffset HorizonStart = new(2026, 9, 1, 10, 0, 0, TimeSpan.Zero);

    [IntegrationFact]
    public async Task Unsolvable_request_returns_no_solution_outcomeAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await SeedChampionshipWithSixMatchesAsync(factory, client);

        // 6 matches of 60 minutes, one resource, 5-hour horizon on a 5-minute grid: at most 5 fit.
        using var response = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/schedule/generate",
            new GenerateScheduleRequest(
                HorizonStart,
                HorizonStart.AddHours(5),
                GranularityMinutes: 5,
                TimeZoneId: "Europe/Paris",
                ResourceIds: [Guid.CreateVersion7()],
                MatchDurationMinutes: 60),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var proposal = await ReadScheduleProposalAsync(response, "\"outcome\":\"NoSolution\"");
        proposal.Outcome.Should().Be(SchedulingOutcome.NoSolution);
        proposal.IsNoSolution.Should().BeTrue();
        proposal.IsSuccess.Should().BeFalse();
        proposal.Assignments.Should().BeEmpty();
        proposal.Errors.Should().BeEmpty();
    }

    [IntegrationFact]
    public async Task Solvable_request_returns_success_outcomeAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await SeedChampionshipWithSixMatchesAsync(factory, client);

        using var response = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/schedule/generate",
            new GenerateScheduleRequest(
                HorizonStart,
                HorizonStart.AddDays(7),
                GranularityMinutes: 5,
                TimeZoneId: "Europe/Paris",
                ResourceIds: [Guid.CreateVersion7(), Guid.CreateVersion7()],
                MatchDurationMinutes: 90),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var proposal = await ReadScheduleProposalAsync(response, "\"outcome\":\"Success\"");
        proposal.Outcome.Should().Be(SchedulingOutcome.Success);
        proposal.IsSuccess.Should().BeTrue();
        proposal.Assignments.Should().HaveCount(6);
        proposal.Errors.Should().BeEmpty();
    }

    [IntegrationFact]
    public async Task Duplicate_resource_ids_return_400_before_generationAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await SeedChampionshipWithSixMatchesAsync(factory, client);
        var resourceId = Guid.CreateVersion7();

        using var response = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/schedule/generate",
            new GenerateScheduleRequest(
                HorizonStart,
                HorizonStart.AddDays(7),
                GranularityMinutes: 5,
                TimeZoneId: "Europe/Paris",
                ResourceIds: [resourceId, resourceId],
                MatchDurationMinutes: 90),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetProblemCode(problem).Should().Be(ApplicationErrorCodes.ScheduleRequestDuplicateId);
        GetProblemReasons(problem).Should().ContainSingle()
            .Which.Should().Contain(resourceId.ToString());
    }

    [IntegrationFact]
    public async Task Duplicate_target_match_ids_return_400_before_generationAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await SeedChampionshipWithSixMatchesAsync(factory, client);
        var matchId = Guid.CreateVersion7();

        using var response = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/schedule/generate",
            new GenerateScheduleRequest(
                HorizonStart,
                HorizonStart.AddDays(7),
                GranularityMinutes: 5,
                TimeZoneId: "Europe/Paris",
                ResourceIds: [Guid.CreateVersion7()],
                TargetMatchIds: [matchId, matchId],
                MatchDurationMinutes: 90),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetProblemCode(problem).Should().Be(ApplicationErrorCodes.ScheduleRequestDuplicateId);
        GetProblemReasons(problem).Should().ContainSingle()
            .Which.Should().Contain(matchId.ToString());
    }

    [IntegrationFact]
    public async Task Duplicates_win_over_limits_and_unknown_stage_returns_400Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var resourceId = Guid.CreateVersion7();

        // Above limits (400 days, 1-minute grid) and on an unknown stage: duplicates are reported first.
        using var response = await client.PostAsJsonAsync(
            $"/api/stages/{Guid.CreateVersion7()}/schedule/generate",
            new GenerateScheduleRequest(
                HorizonStart,
                HorizonStart.AddDays(400),
                GranularityMinutes: 1,
                TimeZoneId: "Europe/Paris",
                ResourceIds: [resourceId, resourceId],
                MatchDurationMinutes: 90),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetProblemCode(problem).Should().Be(ApplicationErrorCodes.ScheduleRequestDuplicateId);
    }

    [IntegrationFact]
    public async Task Request_above_limits_returns_400_with_reasonsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await SeedChampionshipWithSixMatchesAsync(factory, client);

        using var response = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/schedule/generate",
            new GenerateScheduleRequest(
                HorizonStart,
                HorizonStart.AddDays(400),
                GranularityMinutes: 1,
                TimeZoneId: "Europe/Paris",
                ResourceIds: [Guid.CreateVersion7()],
                MatchDurationMinutes: 90),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetProblemCode(problem).Should().Be(ApplicationErrorCodes.ScheduleGenerationLimitExceeded);
        GetProblemReasons(problem).Should().HaveCount(2);
    }

    [IntegrationFact]
    public async Task Regeneration_on_other_resources_after_apply_succeeds_for_the_same_matchesAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await SeedChampionshipWithSixMatchesAsync(factory, client);
        var firstResource = Guid.CreateVersion7();
        var secondResource = Guid.CreateVersion7();

        var proposal = await GenerateAsync(client, stageId, [firstResource], null);
        proposal.Outcome.Should().Be(SchedulingOutcome.Success);
        await ApplyAsync(client, stageId, proposal);

        using var response = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/schedule/generate",
            new GenerateScheduleRequest(
                HorizonStart,
                HorizonStart.AddDays(7),
                GranularityMinutes: 5,
                TimeZoneId: "Europe/Paris",
                ResourceIds: [secondResource],
                MatchDurationMinutes: 90),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var regenerated = await ReadScheduleProposalAsync(response, "\"outcome\":\"Success\"");
        regenerated.Outcome.Should().Be(SchedulingOutcome.Success);
        regenerated.Assignments.Should().HaveCount(6);
    }

    [IntegrationFact]
    public async Task Regeneration_for_some_matches_is_blocked_by_placements_of_the_others_with_409Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await SeedChampionshipWithSixMatchesAsync(factory, client);
        var firstResource = Guid.CreateVersion7();

        var proposal = await GenerateAsync(client, stageId, [firstResource], null);
        proposal.Outcome.Should().Be(SchedulingOutcome.Success);
        await ApplyAsync(client, stageId, proposal);

        var someTargets = proposal.Assignments.Take(2).Select(a => a.MatchId).ToArray();
        using var response = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/schedule/generate",
            new GenerateScheduleRequest(
                HorizonStart,
                HorizonStart.AddDays(7),
                GranularityMinutes: 5,
                TimeZoneId: "Europe/Paris",
                ResourceIds: [Guid.CreateVersion7()],
                TargetMatchIds: someTargets,
                MatchDurationMinutes: 90),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem.Should().NotBeNull();
        GetProblemCode(problem).Should().Be(ApplicationErrorCodes.ScheduleBlockedByExistingPlacement);
        GetProblemReasons(problem).Should().HaveCount(4);
    }

    [IntegrationFact]
    public async Task Apply_with_overlapping_matches_returns_409_with_reasons_and_saves_nothingAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await SeedChampionshipWithSixMatchesAsync(factory, client);
        var resourceId = Guid.CreateVersion7();
        var proposal = await GenerateAsync(client, stageId, [resourceId], null);
        ScheduleAssignmentDto[] edited = [.. proposal.Assignments.Select(a => a with { Start = HorizonStart })];

        using var response = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/schedule/apply",
            new ApplyScheduleRequest(edited, [.. edited.Select(a => a.MatchId)]),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetProblemCode(problem!).Should().Be(ApplicationErrorCodes.ScheduleApplyConflict);
        GetProblemReasons(problem!).Should().NotBeEmpty();

        // Nothing was stored: generating on another resource is not blocked by any placement.
        var regenerated = await GenerateAsync(
            client,
            stageId,
            [Guid.CreateVersion7()],
            [proposal.Assignments[0].MatchId]);
        regenerated.Outcome.Should().Be(SchedulingOutcome.Success);
    }

    [IntegrationFact]
    public async Task Request_without_resource_returns_400_ScheduleResourceRequiredAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await SeedChampionshipWithSixMatchesAsync(factory, client);

        using var response = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/schedule/generate",
            new GenerateScheduleRequest(
                HorizonStart,
                HorizonStart.AddDays(7),
                GranularityMinutes: 5,
                TimeZoneId: "Europe/Paris",
                ResourceIds: [],
                MatchDurationMinutes: 90),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetProblemCode(problem!).Should().Be(ApplicationErrorCodes.ScheduleResourceRequired);
    }

    [IntegrationFact]
    public async Task Stage_without_attached_match_returns_409_ScheduleGenerationFailureAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var stageId = await SeedChampionshipWithSixMatchesAsync(factory, client);
        using var dematerialize = await client.PostAsync($"/api/stages/{stageId}/matches/dematerialize", null);
        dematerialize.StatusCode.Should().Be(HttpStatusCode.OK);

        using var response = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/schedule/generate",
            new GenerateScheduleRequest(
                HorizonStart,
                HorizonStart.AddDays(7),
                GranularityMinutes: 5,
                TimeZoneId: "Europe/Paris",
                ResourceIds: [Guid.CreateVersion7()],
                MatchDurationMinutes: 90),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetProblemCode(problem!).Should().Be(ApplicationErrorCodes.ScheduleGenerationFailure);
    }

    private static async Task<ScheduleProposalDto> GenerateAsync(
        HttpClient client,
        Guid stageId,
        IReadOnlyList<Guid> resourceIds,
        IReadOnlyList<Guid>? targetMatchIds)
    {
        using var response = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/schedule/generate",
            new GenerateScheduleRequest(
                HorizonStart,
                HorizonStart.AddDays(7),
                GranularityMinutes: 5,
                TimeZoneId: "Europe/Paris",
                ResourceIds: resourceIds,
                TargetMatchIds: targetMatchIds,
                MatchDurationMinutes: 90),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await ReadScheduleProposalAsync(response, "\"outcome\":\"Success\"");
    }

    private static async Task ApplyAsync(HttpClient client, Guid stageId, ScheduleProposalDto proposal)
    {
        using var response = await client.PostAsJsonAsync(
            $"/api/stages/{stageId}/schedule/apply",
            new ApplyScheduleRequest(
                proposal.Assignments,
                [.. proposal.Assignments.Select(a => a.MatchId)]),
            HostJson.Options);
        response.IsSuccessStatusCode.Should().BeTrue();
    }

    private static async Task<Guid> SeedChampionshipWithSixMatchesAsync(PlayUpWebApplicationFactory factory, HttpClient client)
    {
        using var createResponse = await client.PostAsJsonAsync(
            "/api/competitions",
            new CreateCompetitionRequest($"Schedule {Guid.CreateVersion7():N}"),
            HostJson.Options);
        createResponse.IsSuccessStatusCode.Should().BeTrue();
        var competitionId = (await createResponse.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options))!.Id;

        for (var i = 0; i < 4; i++)
        {
            using var entryResponse = await client.PostAsJsonAsync(
                $"/api/competitions/{competitionId}/entries",
                new AddEntryRequest($"Team {i}"),
                HostJson.Options);
            entryResponse.IsSuccessStatusCode.Should().BeTrue();
        }

        using var structureResponse = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Championship),
            HostJson.Options);
        structureResponse.IsSuccessStatusCode.Should().BeTrue();
        var stageId = (await structureResponse.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Format.PrimaryStageId!.Value;

        await HostStageHttpHelpers.FillRootCompositionFromActiveEntriesAsync(factory, competitionId, stageId);

        using (var prepare = await HostStageHttpHelpers.PostPrepareAsync(client, stageId))
        {
            prepare.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var materializeResponse = await client.PostAsync($"/api/stages/{stageId}/matches/materialize", null);
        materializeResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        return stageId;
    }

    private static async Task<ScheduleProposalDto> ReadScheduleProposalAsync(
        HttpResponseMessage response,
        string expectedOutcomeJsonFragment)
    {
        var json = await response.Content.ReadAsStringAsync();
        json.Should().Contain(expectedOutcomeJsonFragment);
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return (await JsonSerializer.DeserializeAsync<ScheduleProposalDto>(stream, HostJson.Options))!;
    }

    private static string? GetProblemCode(ProblemDetails problem) =>
        !problem.Extensions.TryGetValue("code", out var raw) || raw is null
            ? null
            : raw switch
            {
                string text => text,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
                _ => raw.ToString()
            };

    private static IReadOnlyList<string> GetProblemReasons(ProblemDetails problem) =>
        !problem.Extensions.TryGetValue("reasons", out var raw) || raw is null
            ? []
            : raw switch
            {
                JsonElement { ValueKind: JsonValueKind.Array } element => [
                    .. element.EnumerateArray().Select(item => item.GetString()!)
                ]!,
                IEnumerable<string> texts => [.. texts],
                _ => []
            };
}
