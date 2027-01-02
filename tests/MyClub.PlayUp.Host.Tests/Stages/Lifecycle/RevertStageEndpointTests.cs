// -----------------------------------------------------------------------
// <copyright file="RevertStageEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Tests.Support;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-1")]
[Trait("Category", "Integration")]
public sealed class RevertStageEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 12, 14, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Revert_to_draft_from_Ready_persists_DraftAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedReadyWithoutMatchesAsync(factory);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(RevertToDraftUri(stageId), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(stageId);
        loaded!.Status.Should().Be(StageStatus.Draft);
    }

    [IntegrationFact]
    public async Task Ready_stage_takes_new_defaults_only_when_it_returns_to_DraftAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (competitionId, stageId) = await SeedReadyWithOwnExtraTimeAsync(factory);
        using var client = factory.CreateClient();

        using var replaced = await client.PutAsJsonAsync(
            $"/api/competitions/{competitionId.Value}/regulation",
            new ReplaceRegulationRequest(
                MinimumTeams: 2,
                MaximumTeams: 16,
                DurationPerPeriod: 40,
                NumberOfPeriods: 2,
                HalfTimeDuration: 10,
                WinPoints: 2,
                DrawPoints: 1,
                LossPoints: 0,
                ExpectedVersion: await HostRegulationHttpHelpers.ReadRegulationVersionAsync(client, competitionId.Value)),
            HostJson.Options);

        replaced.StatusCode.Should().Be(HttpStatusCode.OK);
        var ready = await LoadStageAsync(factory, stageId);
        ready.Regulation.MatchRules.Duration.DurationPerPeriod.Should().Be(45);
        ready.Regulation.StandingRules!.Points.WinPoints.Should().Be(3);

        using var reverted = await client.PostAsync(RevertToDraftUri(stageId), content: null);

        reverted.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var draft = await LoadStageAsync(factory, stageId);
        draft.Regulation.MatchRules.Duration.DurationPerPeriod.Should().Be(40);
        draft.Regulation.StandingRules!.Points.WinPoints.Should().Be(2);
        draft.Regulation.MatchRules.ExtraTimePolicy.Should().Be(new ExtraTimePolicy(5, 2));
        draft.DefaultsBinding.IsBound(HeritableRegulationPart.ExtraTime).Should().BeFalse();
    }

    [IntegrationFact]
    public async Task Suspend_from_Running_keeps_attached_matchesAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (stageId, matchCount) = await SeedRunningWithMaterializedMatchesAsync(factory);

        using var client = factory.CreateClient();
        using var response = await client.PostAsync(SuspendUri(stageId), content: null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(stageId);
        loaded!.Status.Should().Be(StageStatus.Suspended);
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var stageMatches = await matches.ListByStageForUpdateAsync(stageId);
        stageMatches.Should().HaveCount(matchCount);
    }

    private static Uri RevertToDraftUri(StageId stageId) =>
        new($"/api/stages/{stageId.Value}/revert-to-draft", UriKind.Relative);

    private static Uri SuspendUri(StageId stageId) =>
        new($"/api/stages/{stageId.Value}/suspend", UriKind.Relative);

    private async Task<StageId> SeedReadyWithoutMatchesAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Revert Draft Host", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Championship(stageName: "League"))
            .PreparePrimaryStage();
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return situation.RequirePrimaryStage().Id;
    }

    private static async Task<Stage> LoadStageAsync(PlayUpWebApplicationFactory factory, StageId stageId)
    {
        using var scope = factory.Services.CreateScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(stageId);
        return loaded!;
    }

    private async Task<(CompetitionId CompetitionId, StageId StageId)> SeedReadyWithOwnExtraTimeAsync(
        PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Revert Catch Up Host", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Championship(stageName: "League"));
        var stage = situation.RequirePrimaryStage();
        var match = stage.Regulation.MatchRules;
        stage.ReplaceMatchRules(
            new MatchRules(
                match.Duration,
                match.AdministrativeResultPolicy,
                new ExtraTimePolicy(5, 2),
                match.PenaltyShootoutPolicy),
            _clock);
        situation.PreparePrimaryStage();
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return (situation.Competition.Id, stage.Id);
    }

    private async Task<(StageId StageId, int MatchCount)> SeedRunningWithMaterializedMatchesAsync(
        PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Revert Ready Host", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Championship(stageName: "League"))
            .PreparePrimaryStage();
        var stage = situation.RequirePrimaryStage();
        var materialized = MaterializeMatches.Execute(situation.Competition, stage, new StageDraws(stage.Id), [], _clock, situation.Stages);
        foreach (var match in materialized.CreatedMatches)
        {
            situation.TrackMatch(match);
        }

        stage.Start(_clock, []);
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return (stage.Id, materialized.CreatedMatches.Count);
    }
}
