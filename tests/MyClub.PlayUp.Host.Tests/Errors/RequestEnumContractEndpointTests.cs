// -----------------------------------------------------------------------
// <copyright file="RequestEnumContractEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-3")]
[Trait("Category", "Integration")]
public sealed class RequestEnumContractEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Request_enums_are_read_as_member_names_in_developmentAsync() =>
        await AssertEnumContractAsync("Development");

    [IntegrationFact]
    public async Task Request_enums_are_read_as_member_names_in_productionAsync() =>
        await AssertEnumContractAsync("Production");

    private async Task AssertEnumContractAsync(string environment)
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString, environment: environment);
        using var client = factory.CreateClient();
        var competitionId = Guid.NewGuid();
        var stageId = Guid.NewGuid();
        var matchId = Guid.NewGuid();
        var entryId = Guid.NewGuid();
        var drawId = Guid.NewGuid();
        const string structure = ApplicationErrorCodes.InvalidStructureIntent;

        foreach (var route in StructureRoutes(competitionId, stageId))
        {
            foreach (var alias in new[] { "Championnat", "Groupes", "Coupe" })
            {
                await AssertRefusedAsync(
                    client,
                    environment,
                    route.Method,
                    route.Url,
                    StructureBody(route.Url, $"\"{alias}\""),
                    structure);
            }

            await AssertRefusedAsync(client, environment, route.Method, route.Url, StructureBody(route.Url, "\"Groups,Cup\""), structure);
            await AssertRefusedAsync(client, environment, route.Method, route.Url, StructureBody(route.Url, "1"), structure);
            await AssertRefusedAsync(client, environment, route.Method, route.Url, StructureBody(route.Url, "\"1\""), structure);
            await AssertAcceptedAsync(
                client,
                route.Method,
                route.Url,
                StructureBody(route.Url, "\"championship\""),
                ApplicationErrorCodes.CompetitionNotFound,
                ApplicationErrorCodes.StageNotFound);
            await AssertAcceptedAsync(
                client,
                route.Method,
                route.Url,
                StructureBody(route.Url, "\" Championship \"", "\"\""),
                ApplicationErrorCodes.CompetitionNotFound,
                ApplicationErrorCodes.StageNotFound);
            await AssertAcceptedAsync(
                client,
                route.Method,
                route.Url,
                StructureBody(route.Url, "\"Championship\"", "\" \""),
                ApplicationErrorCodes.CompetitionNotFound,
                ApplicationErrorCodes.StageNotFound);
            await AssertRefusedAsync(
                client,
                environment,
                route.Method,
                route.Url,
                StructureBody(route.Url, "\"Championship\"", "\"1\""),
                structure);
            await AssertRefusedAsync(
                client,
                environment,
                route.Method,
                route.Url,
                StructureBody(route.Url, "\"Championship\"", "\"SingleRoundRobin,DoubleRoundRobin\""),
                structure);
        }

        var formatUrl = $"/api/stages/{stageId}/match-generation-format";
        await AssertRefusedAsync(client, environment, "PUT", formatUrl, """{"format":"Unknown"}""", structure);
        await AssertRefusedAsync(client, environment, "PUT", formatUrl, """{"format":""}""", structure);
        await AssertRefusedAsync(client, environment, "PUT", formatUrl, """{"format":" "}""", structure);
        await AssertRefusedAsync(client, environment, "PUT", formatUrl, """{"format":"1"}""", structure);
        await AssertRefusedAsync(client, environment, "PUT", formatUrl, """{"format":1}""", structure);
        await AssertAcceptedAsync(client, "PUT", formatUrl, """{"format":" singleroundrobin "}""", ApplicationErrorCodes.StageNotFound);

        var completeUrl = $"/api/competitions/{competitionId}/complete";
        await AssertRefusedAsync(client, environment, "POST", completeUrl, """{"mode":""}""", ApplicationErrorCodes.InvalidCompletionMode);
        await AssertRefusedAsync(client, environment, "POST", completeUrl, """{"mode":"Unknown"}""", ApplicationErrorCodes.InvalidCompletionMode);
        await AssertRefusedAsync(client, environment, "POST", completeUrl, """{"mode":1}""", ApplicationErrorCodes.InvalidCompletionMode);
        await AssertAcceptedAsync(client, "POST", completeUrl, """{"mode":" Normal"}""", ApplicationErrorCodes.CompetitionNotFound);
        await AssertAcceptedAsync(client, "POST", completeUrl, """{"mode":"administrative"}""", ApplicationErrorCodes.CompetitionNotFound);

        var drawsUrl = $"/api/stages/{stageId}/draws";
        await AssertRefusedAsync(client, environment, "POST", drawsUrl, """{"kind":"Groups"}""", ApplicationErrorCodes.DrawKindNotSupported);
        await AssertRefusedAsync(client, environment, "POST", drawsUrl, """{"kind":"groups"}""", ApplicationErrorCodes.DrawKindNotSupported);
        await AssertRefusedAsync(client, environment, "POST", drawsUrl, """{"kind":""}""", ApplicationErrorCodes.DrawKindNotSupported);
        await AssertRefusedAsync(client, environment, "POST", drawsUrl, """{"kind":"Slot,Group"}""", ApplicationErrorCodes.DrawKindNotSupported);
        await AssertAcceptedAsync(client, "POST", drawsUrl, """{"kind":" Group "}""", ApplicationErrorCodes.StageNotFound);
        await AssertAcceptedAsync(client, "POST", drawsUrl, """{"kind":"group"}""", ApplicationErrorCodes.StageNotFound);
        await AssertAcceptedAsync(client, "POST", drawsUrl, """{"kind":"slot","intent":""}""", ApplicationErrorCodes.StageNotFound);
        await AssertAcceptedAsync(client, "POST", drawsUrl, """{"kind":"Slot","intent":" "}""", ApplicationErrorCodes.StageNotFound);
        await AssertAcceptedAsync(client, "POST", drawsUrl, """{"kind":"Slot","intent":" Rerun "}""", ApplicationErrorCodes.StageNotFound);
        await AssertRefusedAsync(
            client,
            environment,
            "POST",
            drawsUrl,
            """{"kind":"Slot","intent":"Unknown"}""",
            ApplicationErrorCodes.DrawInputsIntentNotSupported);

        var inputsUrl = $"/api/stages/{stageId}/draws/{drawId}/inputs";
        await AssertAcceptedAsync(client, "POST", inputsUrl, """{"intent":""}""", ApplicationErrorCodes.StageNotFound);
        await AssertRefusedAsync(
            client,
            environment,
            "POST",
            inputsUrl,
            """{"intent":"1"}""",
            ApplicationErrorCodes.DrawInputsIntentNotSupported);

        var insertUrl = $"/api/competitions/{competitionId}/stages/insert";
        var insertPrefix = $$"""{"format":"Championship","name":"B","anchorStageId":"{{stageId}}" """;
        await AssertApplicationRefusedAsync(client, "POST", insertUrl, insertPrefix + "}", structure);
        await AssertApplicationRefusedAsync(client, "POST", insertUrl, insertPrefix + ""","position":null}""", structure);
        await AssertRefusedAsync(client, environment, "POST", insertUrl, insertPrefix + ""","position":""}""", structure);
        await AssertRefusedAsync(client, environment, "POST", insertUrl, insertPrefix + ""","position":" "}""", structure);
        await AssertRefusedAsync(client, environment, "POST", insertUrl, insertPrefix + ""","position":"Beside"}""", structure);
        await AssertAcceptedAsync(
            client,
            "POST",
            insertUrl,
            insertPrefix + ""","position":" After "}""",
            ApplicationErrorCodes.CompetitionNotFound);

        var bindUrl = $"/api/stages/{stageId}/bind-to-competition";
        await AssertAcceptedAsync(client, "POST", bindUrl, """{"scope":"Match"}""", ApplicationErrorCodes.StageNotFound);
        await AssertAcceptedAsync(client, "POST", bindUrl, """{"scope":"standing"}""", ApplicationErrorCodes.StageNotFound);
        await AssertAcceptedAsync(client, "POST", bindUrl, """{"scope":" match "}""", ApplicationErrorCodes.StageNotFound);
        await AssertRefusedAsync(client, environment, "POST", bindUrl, """{"scope":"Unknown"}""", structure);
        await AssertRefusedAsync(client, environment, "POST", bindUrl, """{"scope":"1"}""", structure);
        await AssertRefusedAsync(client, environment, "POST", bindUrl, """{"scope":"Match,Standing"}""", structure);
        await AssertRefusedAsync(client, environment, "POST", bindUrl, """{"scope":""}""", structure);
        await AssertUnreadableWithoutCodeAsync(client, environment, "POST", bindUrl, """{"scope":null}""");
        await AssertUnreadableWithoutCodeAsync(client, environment, "POST", bindUrl, "{}");
        await AssertAcceptedAsync(
            client,
            "POST",
            $"/api/competitions/{competitionId}/structure",
            """{"format":"Championship","matchGenerationFormat":null}""",
            ApplicationErrorCodes.CompetitionNotFound);
        await AssertAcceptedAsync(
            client,
            "POST",
            drawsUrl,
            """{"kind":"Slot","intent":null}""",
            ApplicationErrorCodes.StageNotFound);

        await AssertAcceptedAsync(
            client,
            "POST",
            $"/api/matches/{matchId}/finish",
            """{"type":"played","homeGoals":1,"awayGoals":0}""",
            ApplicationErrorCodes.MatchNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "POST",
            $"/api/matches/{matchId}/finish",
            """{"type":VALUE,"homeGoals":1,"awayGoals":0}""",
            "Played",
            MatchErrorCodes.InvalidResult,
            ApplicationErrorCodes.MatchNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "PUT",
            $"/api/matches/{matchId}/result",
            """{"type":VALUE,"homeGoals":1,"awayGoals":0,"expectedResult":{"type":"Played","homeGoals":0,"awayGoals":0,"extraTimePlayed":false,"shootout":null,"homeEntryId":"11111111-1111-1111-1111-111111111111","awayEntryId":"22222222-2222-2222-2222-222222222222"}}""",
            "Played",
            MatchErrorCodes.InvalidResult,
            ApplicationErrorCodes.MatchNotFound);
        await AssertRefusedAsync(
            client,
            environment,
            "POST",
            $"/api/matches/{matchId}/finish",
            """{"type":"Played, Forfeit","homeGoals":1,"awayGoals":0}""",
            MatchErrorCodes.InvalidResult);
        await AssertRefusedAsync(
            client,
            environment,
            "PUT",
            $"/api/matches/{matchId}/result",
            """{"type":"Forfeit, WalkOver","homeGoals":1,"awayGoals":0,"expectedResult":{"type":"Played","homeGoals":0,"awayGoals":0,"extraTimePlayed":false,"shootout":null,"homeEntryId":"11111111-1111-1111-1111-111111111111","awayEntryId":"22222222-2222-2222-2222-222222222222"}}""",
            MatchErrorCodes.InvalidResult);

        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "POST",
            $"/api/matches/{matchId}/recorded-goals",
            $$"""{"scorerMemberId":"{{entryId}}","creditedSide":VALUE}""",
            "Home",
            ApplicationErrorCodes.InvalidSide,
            ApplicationErrorCodes.MatchNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "POST",
            $"/api/matches/{matchId}/recorded-substitutions",
            $$"""{"outMemberId":"{{entryId}}","inMemberId":"{{Guid.NewGuid()}}","side":VALUE}""",
            "Away",
            ApplicationErrorCodes.InvalidSide,
            ApplicationErrorCodes.MatchNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "POST",
            $"/api/matches/{matchId}/declared-participations",
            $$"""{"memberId":"{{entryId}}","side":VALUE,"compositionStatus":"Starter"}""",
            "Home",
            ApplicationErrorCodes.InvalidSide,
            ApplicationErrorCodes.MatchNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "POST",
            $"/api/matches/{matchId}/declared-participations",
            $$"""{"memberId":"{{entryId}}","side":"Home","compositionStatus":VALUE}""",
            "Bench",
            ApplicationErrorCodes.InvalidCompositionStatus,
            ApplicationErrorCodes.MatchNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "PUT",
            $"/api/matches/{matchId}/declared-participations/{entryId}/composition-status",
            """{"compositionStatus":VALUE}""",
            "Starter",
            ApplicationErrorCodes.InvalidCompositionStatus,
            ApplicationErrorCodes.MatchNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "POST",
            $"/api/competitions/{competitionId}/entries/{entryId}/declared-members",
            """{"displayName":"Ada","role":VALUE}""",
            "Player",
            ApplicationErrorCodes.InvalidDeclaredMemberRole,
            ApplicationErrorCodes.CompetitionNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "POST",
            $"/api/matches/{matchId}/recorded-disciplinary-events",
            $$"""{"memberId":"{{entryId}}","type":VALUE}""",
            "Yellow",
            ApplicationErrorCodes.InvalidDisciplinaryType,
            ApplicationErrorCodes.MatchNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "PUT",
            $"/api/competitions/{competitionId}/regulation",
            """{"minimumTeams":2,"maximumTeams":8,"durationPerPeriod":45,"numberOfPeriods":2,"halfTimeDuration":15,"winPoints":3,"drawPoints":1,"lossPoints":0,"expectedVersion":"v","allowedTypes":[VALUE]}""",
            "Yellow",
            RulesErrorCodes.DisciplinaryRulesInvalid,
            ApplicationErrorCodes.CompetitionNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "PUT",
            $"/api/stages/{stageId}/draw-rules",
            """{"mode":VALUE}""",
            "Random",
            RulesErrorCodes.DrawRulesInvalid,
            ApplicationErrorCodes.StageNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "PUT",
            $"/api/stages/{stageId}/progression-rules",
            $$"""{"expectedVersion":"v","intents":[{"order":1,"roundId":"{{drawId}}","outcome":VALUE,"destinationStageId":"{{stageId}}"}]}""",
            "Winner",
            structure,
            ApplicationErrorCodes.StageNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "PUT",
            $"/api/stages/{stageId}/final-ranking-rules",
            """{"expectedVersion":"v","paths":[{"outcome":VALUE,"rank":1,"sourcePairKey":"P1"}]}""",
            "Loser",
            structure,
            ApplicationErrorCodes.StageNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "PUT",
            $"/api/stages/{stageId}/qualification-rules",
            $$"""{"expectedVersion":"v","intents":[{"intentId":"{{drawId}}","order":1,"sourceKind":VALUE,"positionFrom":1,"positionTo":1,"destinationStageId":"{{stageId}}"}]}""",
            "Overall",
            structure,
            ApplicationErrorCodes.StageNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "PUT",
            $"/api/stages/{stageId}/standing-rules",
            """{"winPoints":3,"drawPoints":1,"lossPoints":0,"expectedVersion":"v","rankingCriteria":[VALUE]}""",
            "Points",
            RulesErrorCodes.RankingCriteriaInvalid,
            ApplicationErrorCodes.StageNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "PUT",
            $"/api/stages/{stageId}/standing-rules",
            """{"winPoints":3,"drawPoints":1,"lossPoints":0,"expectedVersion":"v","rankingCriteria":["Points"],"headToHeadMode":VALUE}""",
            "SinglePass",
            RulesErrorCodes.HeadToHeadModeInvalid,
            ApplicationErrorCodes.StageNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "PUT",
            $"/api/competitions/{competitionId}/regulation",
            """{"minimumTeams":2,"maximumTeams":8,"durationPerPeriod":45,"numberOfPeriods":2,"halfTimeDuration":15,"winPoints":3,"drawPoints":1,"lossPoints":0,"expectedVersion":"v","rankingCriteria":[VALUE]}""",
            "GoalDifference",
            RulesErrorCodes.RankingCriteriaInvalid,
            ApplicationErrorCodes.CompetitionNotFound);
        await AssertTypedEnumFieldAsync(
            client,
            environment,
            "PUT",
            $"/api/competitions/{competitionId}/regulation",
            """{"minimumTeams":2,"maximumTeams":8,"durationPerPeriod":45,"numberOfPeriods":2,"halfTimeDuration":15,"winPoints":3,"drawPoints":1,"lossPoints":0,"expectedVersion":"v","headToHeadMode":VALUE}""",
            "Recursive",
            RulesErrorCodes.HeadToHeadModeInvalid,
            ApplicationErrorCodes.CompetitionNotFound);

        foreach (var url in new[]
                 {
                     $"/api/stages/{stageId}/resolution/cascade-preview",
                     $"/api/stages/{stageId}/resolution/cascade-replace",
                     $"/api/stages/{stageId}/resolution/release-preview",
                     $"/api/stages/{stageId}/resolution/release"
                 })
        {
            await AssertRefusedAsync(
                client,
                environment,
                "POST",
                url,
                $$"""{"target":"Unknown","entryId":"{{entryId}}","versionToken":"v"}""",
                null);
            await AssertRefusedAsync(
                client,
                environment,
                "POST",
                url,
                $$"""{"target":"Slot, Group","entryId":"{{entryId}}","versionToken":"v"}""",
                null);
            await AssertRefusedAsync(
                client,
                environment,
                "POST",
                url,
                $$"""{"target":1,"entryId":"{{entryId}}","versionToken":"v"}""",
                null);
            await AssertAcceptedAsync(
                client,
                "POST",
                url,
                $$"""{"target":" slot ","entryId":"{{entryId}}","slotKey":"S1","versionToken":"v"}""",
                ApplicationErrorCodes.StageNotFound);
        }

        foreach (var url in new[]
                 {
                     $"/api/stages/{stageId}/resolution/release-definitive",
                     $"/api/stages/{stageId}/resolution/release-definitive-deleted"
                 })
        {
            await AssertRefusedAsync(
                client,
                environment,
                "POST",
                url,
                $$"""{"versionToken":"v","places":[{"stageId":"{{stageId}}","target":"Unknown","entryId":"{{entryId}}"}]}""",
                null);
            await AssertAcceptedAsync(
                client,
                "POST",
                url,
                $$"""{"versionToken":"v","places":[{"stageId":"{{stageId}}","target":"Group","entryId":"{{entryId}}","groupId":"{{drawId}}"}]}""",
                ApplicationErrorCodes.StageNotFound);
        }

        await AssertUnreadableWithoutCodeAsync(client, environment, "POST", "/api/competitions", "{");
        await AssertUnreadableWithoutCodeAsync(client, environment, "POST", completeUrl, "{}");
        await AssertUnreadableWithoutCodeAsync(client, environment, "POST", completeUrl, """{"mode":null}""");
        await AssertRefusedAsync(
            client,
            environment,
            "POST",
            $"/api/matches/{matchId}/finish",
            """{"type":true,"homeGoals":1,"awayGoals":0}""",
            MatchErrorCodes.InvalidResult);
    }

    private static string StructureBody(string url, string formatJson, string? matchGenerationFormatJson = null)
    {
        var body = url.Contains("/stages/insert", StringComparison.Ordinal)
            ? $"{{\"format\":{formatJson},\"name\":\"B\",\"anchorStageId\":\"{Guid.NewGuid()}\",\"position\":\"After\""
            : $"{{\"format\":{formatJson}";
        if (matchGenerationFormatJson is not null)
        {
            body += $",\"matchGenerationFormat\":{matchGenerationFormatJson}";
        }

        return body + "}";
    }

    private static IEnumerable<(string Method, string Url)> StructureRoutes(Guid competitionId, Guid stageId) =>
    [
        ("POST", $"/api/competitions/{competitionId}/structure"),
        ("POST", $"/api/competitions/{competitionId}/stages"),
        ("POST", $"/api/competitions/{competitionId}/stages/insert"),
        ("PUT", $"/api/stages/{stageId}/structure")
    ];

    private static async Task AssertTypedEnumFieldAsync(
        HttpClient client,
        string environment,
        string method,
        string url,
        string template,
        string acceptedMember,
        string code,
        string acceptedNotFoundCode)
    {
        foreach (var refused in new[] { "\"Unknown\"", "1", "99", "-1", "\"1\"", "\"0\"", "\"+1\"", "\" 1 \"", "\"Played, Forfeit\"" })
        {
            var value = refused == "\"Played, Forfeit\"" ? $"\"{acceptedMember}, {acceptedMember}\"" : refused;
            await AssertRefusedAsync(client, environment, method, url, template.Replace("VALUE", value, StringComparison.Ordinal), code);
        }

        await AssertAcceptedAsync(
            client,
            method,
            url,
            template.Replace("VALUE", $"\" {acceptedMember} \"", StringComparison.Ordinal),
            acceptedNotFoundCode);
    }

    private static async Task AssertRefusedAsync(
        HttpClient client,
        string environment,
        string method,
        string url,
        string body,
        string? code)
    {
        using var response = await SendAsync(client, method, url, body);
        var scenario = $"{environment} {method} {url} {body}";
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, scenario);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json", scenario);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var problem = document.RootElement;
        problem.GetProperty("status").GetInt32().Should().Be(400, scenario);
        problem.GetProperty("title").GetString().Should().Be(
            environment == "Production" ? "One or more validation errors occurred." : "Bad Request",
            scenario);
        (problem.TryGetProperty("code", out var actual) ? actual.GetString() : null).Should().Be(code, scenario);
    }

    private static async Task AssertAcceptedAsync(
        HttpClient client,
        string method,
        string url,
        string body,
        params string[] notFoundCodes)
    {
        using var response = await SendAsync(client, method, url, body);
        var scenario = $"{method} {url} {body}";
        response.StatusCode.Should().Be(HttpStatusCode.NotFound, scenario);
        notFoundCodes.Should().Contain(await HostProblemDetails.ReadCodeAsync(response), scenario);
    }

    private static async Task AssertApplicationRefusedAsync(
        HttpClient client,
        string method,
        string url,
        string body,
        string code)
    {
        using var response = await SendAsync(client, method, url, body);
        var scenario = $"{method} {url} {body}";
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, scenario);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json", scenario);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var problem = document.RootElement;
        problem.GetProperty("title").GetString().Should().Be("Invalid request", scenario);
        (problem.TryGetProperty("code", out var actual) ? actual.GetString() : null).Should().Be(code, scenario);
        problem.GetProperty("detail").GetString().Should().Be("Position is required (Before or After).", scenario);
    }

    private static async Task AssertUnreadableWithoutCodeAsync(
        HttpClient client,
        string environment,
        string method,
        string url,
        string body)
    {
        using var response = await SendAsync(client, method, url, body);
        var scenario = $"{environment} {method} {url} {body}";
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, scenario);
        (await HostProblemDetails.ReadCodeAsync(response)).Should().BeNull(scenario);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("title").GetString().Should().Be(
            environment == "Production" ? "One or more validation errors occurred." : "Bad Request",
            scenario);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string url, string body)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return await client.SendAsync(request);
    }
}
