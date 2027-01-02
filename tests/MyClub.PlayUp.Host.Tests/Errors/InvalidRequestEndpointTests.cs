// -----------------------------------------------------------------------
// <copyright file="InvalidRequestEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Tests.Support;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-3")]
[Trait("Category", "Integration")]
public sealed class InvalidRequestEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Omitted_or_null_members_return_400_in_developmentAsync() =>
        await AssertOmittedOrNullMembersAreRefusedAsync("Development");

    [IntegrationFact]
    public async Task Omitted_or_null_members_return_400_in_productionAsync() =>
        await AssertOmittedOrNullMembersAreRefusedAsync("Production");

    private async Task AssertOmittedOrNullMembersAreRefusedAsync(string environment)
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString, environment: environment);
        using var client = factory.CreateClient();
        var (competitionId, championship, entryId) = await CreateStageAsync(client, new ConfigureStructureRequest(StructureFormatKind.Championship));
        var (_, cup, _) = await CreateStageAsync(client, new ConfigureStructureRequest(StructureFormatKind.Cup, BracketSize: 4));
        var competition = $"/api/competitions/{competitionId}";
        var entry = $"{competition}/entries/{entryId}";

        var cases = new (string Method, string Url, string Body)[]
        {
            ("POST", "/api/competitions", "{}"),
            ("POST", "/api/competitions", """{"name":null}"""),
            ("POST", $"{competition}/entries", "{}"),
            ("POST", $"{entry}/rename", "{}"),
            ("POST", $"{entry}/declared-members", "{}"),
            ("POST", $"{entry}/declared-members/{Guid.NewGuid()}/rename", "{}"),
            ("POST", $"{entry}/declared-member-lots/remove", "{}"),
            ("POST", $"{competition}/entry-lots/delete", "{}"),
            ("POST", $"{competition}/entry-lots/withdraw", "{}"),
            ("POST", $"{competition}/complete", "{}"),
            ("POST", $"{competition}/structure", "{}"),
            ("POST", $"{competition}/stages", "{}"),
            ("POST", $"{competition}/stages/insert", $$"""{"anchorStageId":"{{championship}}","position":"After"}"""),
            ("PUT", $"/api/stages/{championship}/structure", "{}"),
            ("POST", $"/api/stages/{cup}/rounds", "{}"),
            ("POST", $"/api/stages/{championship}/rename", "{}"),
            ("POST", $"/api/stages/{championship}/bind-to-competition", "{}"),
            ("PUT", $"/api/stages/{championship}/manual-entries", "{}"),
            ("POST", $"/api/stages/{cup}/draws", "{}"),
            ("POST", $"/api/stages/{championship}/schedule/generate", "{}"),
            ("POST", $"/api/stages/{championship}/schedule/apply", "{}"),
            ("POST", $"/api/stages/{championship}/schedule/apply", """{"assignments":[null],"targetMatchIds":[]}"""),
            ("POST", $"/api/stages/{cup}/resolution/cascade-replace", "{}"),
            ("POST", $"/api/stages/{cup}/resolution/release", "{}"),
            ("POST", $"/api/stages/{cup}/resolution/release-definitive", """{"versionToken":"v","places":[null]}"""),
            ("POST", $"/api/stages/{cup}/resolution/release-definitive-deleted", """{"versionToken":"v","places":[null]}"""),
            ("PUT", $"/api/stages/{championship}/qualification-rules", """{"expectedVersion":"v","intents":[null]}"""),
            ("PUT", $"/api/stages/{cup}/progression-rules", """{"expectedVersion":"v","intents":[null]}"""),
            ("PUT", $"/api/stages/{cup}/final-ranking-rules", """{"expectedVersion":"v","paths":[null]}"""),
            ("PUT", $"/api/stages/{cup}/final-ranking-rules", """{"expectedVersion":"v","paths":[{"outcome":"Winner","rank":1}]}"""),
            ("PUT", $"/api/stages/{cup}/tie-format-edits", """{"roundEdits":[null]}""")
        };

        foreach (var (method, url, body) in cases)
        {
            using var response = await SendAsync(client, method, url, body);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, $"{method} {url} {body}");
        }
    }

    [IntegrationFact]
    public async Task A_body_without_a_required_value_is_refused_before_the_resource_is_readAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var id = Guid.NewGuid();
        var match = $"/api/matches/{id}";
        var stage = $"/api/stages/{id}";

        // Each body omits exactly one required member.
        var cases = new (string Method, string Url, string Body)[]
        {
            ("POST", $"{match}/declared-participations", $$"""{"memberId":"{{id}}","compositionStatus":"Bench"}"""),
            ("POST", $"{match}/declared-participations", $$"""{"memberId":"{{id}}","side":"Away"}"""),
            ("PUT", $"{match}/declared-participations/{id}/composition-status", "{}"),
            ("POST", $"{match}/recorded-goals", $$"""{"scorerMemberId":"{{id}}"}"""),
            ("PUT", $"{match}/recorded-goals/{id}", $$"""{"scorerMemberId":"{{id}}"}"""),
            ("POST", $"{match}/recorded-substitutions", $$"""{"outMemberId":"{{id}}","inMemberId":"{{Guid.NewGuid()}}"}"""),
            ("POST", $"{match}/recorded-disciplinary-events", $$"""{"memberId":"{{id}}"}"""),
            ("PUT", $"{stage}/cup-shape", """{"roundCount":2}"""),
            ("PUT", $"{stage}/standing-rules", """{"winPoints":3,"drawPoints":1,"rankingCriteria":["Points"]}"""),
            ("PUT", $"{stage}/match-rules", """{"durationPerPeriod":45,"numberOfPeriods":2}"""),
            ("PUT", $"{stage}/final-ranking-rules", """{"expectedVersion":"v","paths":[{"rank":1,"sourcePairKey":"P1"}]}"""),
            ("PUT", $"{stage}/progression-rules", $$"""{"expectedVersion":"v","intents":[{"order":1,"roundId":"{{id}}","destinationStageId":"{{id}}"}]}"""),
            ("PUT", $"{stage}/qualification-rules", """{"clear":true}"""),
            ("PUT", $"{stage}/progression-rules", """{"clear":true}"""),
            ("PUT", $"{stage}/final-ranking-rules", """{"clear":true}"""),
            ("POST", $"{stage}/schedule/apply", $$"""{"assignments":[{"matchId":"{{id}}","resourceId":"{{id}}"}],"targetMatchIds":["{{id}}"]}"""),
            ("PUT", $"/api/competitions/{id}/regulation", """{"minimumTeams":2,"maximumTeams":8,"durationPerPeriod":45,"numberOfPeriods":2,"halfTimeDuration":15,"winPoints":3,"drawPoints":1,"expectedVersion":"v"}"""),
            ("PUT", $"/api/competitions/{id}/regulation", """{"minimumTeams":2,"maximumTeams":8,"durationPerPeriod":45,"numberOfPeriods":2,"halfTimeDuration":15,"winPoints":3,"drawPoints":1,"lossPoints":0}"""),
            ("PUT", $"{stage}/manual-entries", """{"entryIds":[]}"""),
            ("PUT", $"{stage}/manual-entries", """{"expectedEntryIds":[]}""")
        };

        foreach (var (method, url, body) in cases)
        {
            using var response = await SendAsync(client, method, url, body);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, $"{method} {url} {body}");
            (await HostProblemDetails.ReadCodeAsync(response)).Should().BeNull($"{method} {url} {body}");
        }
    }

    [IntegrationFact]
    public async Task A_stage_can_still_be_added_without_a_nameAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);

        using var response = await SendAsync(client, "POST", $"/api/competitions/{competitionId}/stages", """{"format":"Championship"}""");

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [IntegrationFact]
    public async Task Static_names_keys_and_identifiers_return_400Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (competitionId, championship, entryId) = await CreateStageAsync(client, new ConfigureStructureRequest(StructureFormatKind.Championship));
        var (_, cup, _) = await CreateStageAsync(client, new ConfigureStructureRequest(StructureFormatKind.Cup, BracketSize: 4));
        var (_, groups, _) = await CreateStageAsync(client, new ConfigureStructureRequest(StructureFormatKind.Groups, GroupCount: 2, ParticipantsPerGroup: 2));
        var competition = $"/api/competitions/{competitionId}";
        var entry = $"{competition}/entries/{entryId}";
        var longName = new string('a', 101);

        var cases = new (string Method, string Url, object Body, string Code)[]
        {
            ("POST", "/api/competitions", new CreateCompetitionRequest(" "), CompetitionErrorCodes.NameInvalid),
            ("POST", "/api/competitions", new CreateCompetitionRequest(longName), CompetitionErrorCodes.NameInvalid),
            ("POST", $"{competition}/entries", new AddEntryRequest(longName), CompetitionErrorCodes.InvalidDisplayName),
            ("POST", $"{competition}/entries", new AddEntryRequest("A", ShortName: "ABCDEF"), CompetitionErrorCodes.InvalidShortName),
            ("POST", $"{competition}/entries", new AddEntryRequest("A", PrimaryColor: "red"), CompetitionErrorCodes.InvalidTeamColor),
            ("POST", $"{entry}/rename", new RenameEntryRequest(" "), CompetitionErrorCodes.InvalidDisplayName),
            ("POST", $"{entry}/presentation", new UpdateEntryPresentationRequest(null, null, null, null), CompetitionErrorCodes.InvalidShortName),
            ("POST", $"{entry}/declared-members", new AddDeclaredMemberRequest(" ", DeclaredMemberRole.Player), CompetitionErrorCodes.InvalidMemberDisplayName),
            ("POST", $"{competition}/presentation", new UpdateCompetitionPresentationRequest("ABCDEF", null), CompetitionErrorCodes.InvalidShortName),
            ("POST", $"{competition}/schedule", new SetCompetitionScheduleRequest(DateTimeOffset.UnixEpoch.AddDays(1), DateTimeOffset.UnixEpoch), CompetitionErrorCodes.InvalidSchedule),
            ("POST", $"/api/stages/{championship}/rename", new RenameStageRequest(longName), StageErrorCodes.NameInvalid),
            ("POST", $"{competition}/stages", new AddCompetitionStageRequest(StructureFormatKind.Championship, longName), StageErrorCodes.NameInvalid),
            ("POST", $"/api/stages/{championship}/matchdays", new AddStageMatchdayRequest(0), StageErrorCodes.MatchdayInvalid),
            ("POST", $"/api/stages/{cup}/slots", new AddStageSlotRequest(longName), StageErrorCodes.SlotKeyInvalid),
            ("PUT", $"/api/stages/{cup}/slots/{longName}/assignment", new AssignEntryToSlotRequest(entryId, null), StageErrorCodes.SlotKeyInvalid),
            ("POST", $"/api/stages/{cup}/rounds", new AddStageRoundRequest(longName), StageErrorCodes.InvalidDisplayName),
            ("POST", $"/api/stages/{groups}/groups", new AddStageGroupRequest(longName, 2), StageErrorCodes.InvalidDisplayName),
            ("PUT", $"/api/matches/{Guid.NewGuid()}/running-score", new SetRunningScoreRequest(-1, 0, new RunningScoreRequest(0, 0)), MatchErrorCodes.InvalidRunningScore),
            ("POST", $"/api/matches/{Guid.NewGuid()}/declared-participations", new AddDeclaredParticipationRequest(Guid.Empty, Side.Home, CompositionStatus.Starter), CommonErrorCodes.IdEmpty),
            ("POST", $"/api/matches/{Guid.NewGuid()}/finish", new FinishMatchRequest(ResultType.Played, -1, 0), MatchErrorCodes.InvalidResult),
            ("PUT", $"/api/matches/{Guid.NewGuid()}/result", CorrectionRequests.Of(new FinishMatchRequest(ResultType.Played, 1, 1, PenaltyShootoutHomeGoals: 3), CorrectionRequests.Unread), MatchErrorCodes.InvalidResult)
        };

        foreach (var (method, url, body, code) in cases)
        {
            using var response = await SendAsync(client, method, url, System.Text.Json.JsonSerializer.Serialize(body, HostJson.Options));

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, $"{method} {url} {code}");
            (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(code, $"{method} {url}");
        }
    }

    [IntegrationFact]
    public async Task Static_qualification_progression_and_final_ranking_values_return_400Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var (_, championship, _) = await CreateStageAsync(client, new ConfigureStructureRequest(StructureFormatKind.Championship));
        var (_, cup, _) = await CreateStageAsync(client, new ConfigureStructureRequest(StructureFormatKind.Cup, BracketSize: 4));
        using var overview = await client.PostAsJsonAsync($"/api/stages/{cup}/rounds", new AddStageRoundRequest("Extra"), HostJson.Options);
        overview.EnsureSuccessStatusCode();
        var roundId = (await overview.Content.ReadFromJsonAsync<AddStageRoundResponse>(HostJson.Options))!.RoundId;
        var intent = new QualificationIntentRequest(Guid.NewGuid(), 1, QualificationIntentSourceKind.Overall, 1, 2, cup);
        var other = intent with { IntentId = Guid.NewGuid(), Order = 2 };
        var progression = new ProgressionIntentRequest(null, 1, roundId, ProgressionOutcome.Winner, championship);
        var path = new FinalRankingPathRequest(ProgressionOutcome.Winner, 1, "P1");
        var qualificationUrl = $"/api/stages/{championship}/qualification-rules";

        var qualificationVersion = await HostStageRulesHttpHelpers.QualificationVersionAsync(factory, championship);
        var cases = new (string Url, object Body, string Code)[]
        {
            (qualificationUrl, qualification(intent with { Order = 0 }), RulesErrorCodes.QualificationIntentInvalid),
            (qualificationUrl, qualification(intent with { PositionFrom = 3 }), RulesErrorCodes.QualificationIntentInvalid),
            (qualificationUrl, qualification(intent with { MinimumPoints = -1 }), RulesErrorCodes.QualificationConditionInvalid),
            (qualificationUrl, qualification(intent with { DestinationSlotKeys = ["S1"] }), RulesErrorCodes.QualificationPathInvalid),
            (qualificationUrl, qualification(intent, intent), RulesErrorCodes.QualificationPathInvalid),
            (qualificationUrl, qualification(intent with { DestinationSlotKeys = ["S1", "S2"] }, other with { DestinationSlotKeys = ["S2", "S3"] }), RulesErrorCodes.QualificationDestinationInvalid),
            ($"/api/stages/{cup}/progression-rules", new ReplaceStageProgressionRulesRequest(await HostStageRulesHttpHelpers.ProgressionVersionAsync(factory, cup), [progression with { Order = 0 }]), RulesErrorCodes.ProgressionRulesInvalid),
            ($"/api/stages/{cup}/progression-rules", new ReplaceStageProgressionRulesRequest(await HostStageRulesHttpHelpers.ProgressionVersionAsync(factory, cup), [progression, progression]), RulesErrorCodes.ProgressionRulesInvalid),
            ($"/api/stages/{cup}/final-ranking-rules", new ReplaceStageFinalRankingRulesRequest(await HostStageRulesHttpHelpers.FinalRankingVersionAsync(factory, cup), [path with { Rank = 0 }]), RulesErrorCodes.FinalRankingRulesInvalid),
            ($"/api/stages/{cup}/final-ranking-rules", new ReplaceStageFinalRankingRulesRequest(await HostStageRulesHttpHelpers.FinalRankingVersionAsync(factory, cup), [path, path]), RulesErrorCodes.FinalRankingRulesInvalid)
        };

        foreach (var (url, body, code) in cases)
        {
            using var response = await client.PutAsJsonAsync(url, body, HostJson.Options);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, code);
            (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(code);
        }

        return;

        ReplaceStageQualificationRulesRequest qualification(params QualificationIntentRequest[] intents) => new(qualificationVersion, intents);
    }

    [IntegrationFact]
    public async Task Slot_assignment_refuses_a_body_that_is_not_json_like_other_endpoints_in_developmentAsync() =>
        await AssertSlotAssignmentRefusesNonJsonBodiesAsync("Development");

    [IntegrationFact]
    public async Task Slot_assignment_refuses_a_body_that_is_not_json_like_other_endpoints_in_productionAsync() =>
        await AssertSlotAssignmentRefusesNonJsonBodiesAsync("Production");

    private async Task AssertSlotAssignmentRefusesNonJsonBodiesAsync(string environment)
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString, environment: environment);
        using var client = factory.CreateClient();
        var (_, cup, entryId) = await CreateStageAsync(client, new ConfigureStructureRequest(StructureFormatKind.Cup, BracketSize: 4));
        var body = $$"""{"entryId":"{{entryId}}","expectedEntryId":null}""";

        var cases = new (string? Body, string? ContentType, HttpStatusCode Expected)[]
        {
            (body, null, HttpStatusCode.UnsupportedMediaType),
            (body, "text/plain", HttpStatusCode.UnsupportedMediaType),
            ("entryId=1", "application/x-www-form-urlencoded", HttpStatusCode.UnsupportedMediaType),
            (null, null, HttpStatusCode.BadRequest)
        };

        foreach (var (content, contentType, expected) in cases)
        {
            using var assignment = await SendRawAsync(client, "PUT", $"/api/stages/{cup}/slots/S1/assignment", content, contentType);
            using var standard = await SendRawAsync(client, "PUT", $"/api/stages/{cup}/cup-shape", content, contentType);

            standard.StatusCode.Should().Be(expected, $"standard binding, content type '{contentType}'");
            assignment.StatusCode.Should().Be(expected, $"slot assignment, content type '{contentType}'");
        }
    }

    private static async Task<HttpResponseMessage> SendRawAsync(
        HttpClient client,
        string method,
        string url,
        string? body,
        string? contentType)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (body is null) return await client.SendAsync(request);
        request.Content = new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        request.Content.Headers.ContentType = contentType is null ? null : new MediaTypeHeaderValue(contentType);

        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string url, string body)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return await client.SendAsync(request);
    }

    private static async Task<Guid> CreateCompetitionAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/competitions",
            new CreateCompetitionRequest($"Invalid {Guid.CreateVersion7():N}"),
            HostJson.Options);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options))!.Id;
    }

    private static async Task<(Guid CompetitionId, Guid StageId, Guid EntryId)> CreateStageAsync(
        HttpClient client,
        ConfigureStructureRequest request)
    {
        var competitionId = await CreateCompetitionAsync(client);
        using var added = await client.PostAsJsonAsync($"/api/competitions/{competitionId}/entries", new AddEntryRequest("Team"), HostJson.Options);
        added.EnsureSuccessStatusCode();
        var view = (await added.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options))!;
        using var response = await client.PostAsJsonAsync($"/api/competitions/{competitionId}/structure", request, HostJson.Options);
        response.EnsureSuccessStatusCode();
        var stageId = (await response.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Format.PrimaryStageId!.Value;
        return (competitionId, stageId, view.Participants.Entries[0].EntryId);
    }
}
