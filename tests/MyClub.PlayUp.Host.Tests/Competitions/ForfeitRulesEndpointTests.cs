// -----------------------------------------------------------------------
// <copyright file="ForfeitRulesEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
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

namespace MyClub.PlayUp.Host.Tests.Competitions;

[Collection("host-postgres-2")]
[Trait("Category", "Integration")]
public sealed class ForfeitRulesEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 29, 11, 0, 0, TimeSpan.Zero));

    [IntegrationTheory]
    [InlineData(0, 0, false)]
    [InlineData(0, 3, false)]
    [InlineData(2, 2, false)]
    [InlineData(0, 0, true)]
    [InlineData(0, 3, true)]
    [InlineData(2, 2, true)]
    public async Task Put_regulation_and_stage_match_rules_reject_a_non_strict_forfeit_scaleAsync(
        int winnerGoals,
        int loserGoals,
        bool hasPenaltyShootout)
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "Scale");
        var stageId = await CreateStageAsync(client, competitionId);

        using var regulation = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/regulation",
            new ReplaceRegulationRequest(
                2,
                16,
                45,
                2,
                15,
                3,
                1,
                0,
                await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId),
                winnerGoals,
                loserGoals,
                HasPenaltyShootout: hasPenaltyShootout,
                PenaltyInitialKicksPerTeam: hasPenaltyShootout ? 5 : null),
            HostJson.Options);
        using var matchRules = await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/match-rules",
            new ReplaceStageMatchRulesRequest(
                45,
                2,
                15,
                winnerGoals,
                loserGoals,
                HasPenaltyShootout: hasPenaltyShootout,
                PenaltyInitialKicksPerTeam: hasPenaltyShootout ? 5 : null),
            HostJson.Options);

        regulation.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HostProblemDetails.ReadCodeAsync(regulation)).Should()
            .Be(RulesErrorCodes.AdministrativeResultPolicyInvalid);
        matchRules.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HostProblemDetails.ReadCodeAsync(matchRules)).Should()
            .Be(RulesErrorCodes.AdministrativeResultPolicyInvalid);
    }

    [IntegrationTheory]
    [InlineData(1, 0)]
    [InlineData(3, 0)]
    public async Task Put_regulation_and_stage_match_rules_accept_a_strict_forfeit_scaleAsync(
        int winnerGoals,
        int loserGoals)
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "ScaleOk");
        var stageId = await CreateStageAsync(client, competitionId);

        using var regulation = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId}/regulation",
            new ReplaceRegulationRequest(2, 16, 45, 2, 15, 3, 1, 0, await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId), winnerGoals, loserGoals),
            HostJson.Options);
        using var matchRules = await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/match-rules",
            new ReplaceStageMatchRulesRequest(45, 2, 15, winnerGoals, loserGoals),
            HostJson.Options);

        regulation.StatusCode.Should().Be(HttpStatusCode.OK);
        matchRules.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [IntegrationFact]
    public async Task Put_two_leg_cup_match_rules_rejects_an_inverted_forfeit_scaleAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var competitionId = await CreateCompetitionAsync(client, "CupScale");
        using var structure = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Cup, BracketSize: 4),
            HostJson.Options);
        structure.EnsureSuccessStatusCode();
        var stageId = (await structure.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Format.PrimaryStageId!.Value;

        using var response = await client.PutAsJsonAsync(
            $"/api/stages/{stageId}/match-rules",
            new ReplaceStageMatchRulesRequest(45, 2, 15, 0, 3),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HostProblemDetails.ReadCodeAsync(response)).Should()
            .Be(RulesErrorCodes.AdministrativeResultPolicyInvalid);
    }

    [IntegrationTheory]
    [InlineData(ResultType.Forfeit)]
    [InlineData(ResultType.WalkOver)]
    public async Task Finish_and_correct_reject_an_equal_score_forfeit_or_walk_overAsync(ResultType type)
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var matchId = await SeedLiveMatchAsync(factory);
        using var client = factory.CreateClient();

        using var finishEqual = await client.PostAsJsonAsync(
            $"/api/matches/{matchId.Value}/finish",
            new FinishMatchRequest(type, 1, 1, ExpectedRunningScore: new RunningScoreRequest(0, 0)),
            HostJson.Options);
        finishEqual.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HostProblemDetails.ReadCodeAsync(finishEqual)).Should().Be(MatchErrorCodes.InvalidResult);

        using var finishUnequal = await client.PostAsJsonAsync(
            $"/api/matches/{matchId.Value}/finish",
            new FinishMatchRequest(type, 0, 3, ExpectedRunningScore: new RunningScoreRequest(0, 0)),
            HostJson.Options);
        finishUnequal.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var correctEqual = await client.PutAsJsonAsync(
            $"/api/matches/{matchId.Value}/result",
            await CorrectionRequests.OfCurrentAsync(client, matchId.Value, new FinishMatchRequest(type, 2, 2)),
            HostJson.Options);
        correctEqual.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HostProblemDetails.ReadCodeAsync(correctEqual)).Should().Be(MatchErrorCodes.InvalidResult);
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

    private static async Task<Guid> CreateStageAsync(HttpClient client, Guid competitionId)
    {
        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/structure",
            new ConfigureStructureRequest(StructureFormatKind.Championship),
            HostJson.Options);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
            .Structure.Format.PrimaryStageId!.Value;
    }

    private async Task<MatchId> SeedLiveMatchAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Host forfeit"), SampleRegulations.Standard(), _clock);
        competitions.Add(competition);
        var stage = Stage.Create(competition.Id, new StageName("Matchday 1"), SampleRegulations.Standard(), _clock);
        stage.AddMatchday(1, _clock);
        competition.AddStage(stage.Id, _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);
        stages.Add(stage);

        var match = Match.Create(competition.Id, stage.Id, EntryId.New(), EntryId.New(), _clock);
        match.Start(_clock);
        matches.Add(match);
        await unitOfWork.SaveChangesAsync();
        return match.Id;
    }
}
