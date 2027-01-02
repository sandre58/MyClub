// -----------------------------------------------------------------------
// <copyright file="CascadeReplaceMaterializeDuplicateEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-4")]
[Trait("Category", "Integration")]
public sealed class CascadeReplaceMaterializeDuplicateEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 28, 18, 0, 0, TimeSpan.Zero));

    private static readonly EntryId[] FixedIds =
    [
        new(Guid.Parse("00000000-0000-0000-0000-000000000001")),
        new(Guid.Parse("00000000-0000-0000-0000-000000000002")),
        new(Guid.Parse("00000000-0000-0000-0000-000000000003")),
        new(Guid.Parse("00000000-0000-0000-0000-000000000004"))
    ];

    [IntegrationFact]
    public async Task Cascade_then_materialize_creates_no_duplicate_championship_matchesAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seeded = await SeedAsync(factory);
        using var client = factory.CreateClient();

        foreach (var matchId in seeded.FirstTeamMatchIds)
        {
            using var detailResponse = await client.GetAsync($"/api/matches/{matchId}");
            detailResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var detail = await detailResponse.Content.ReadFromJsonAsync<MatchDetailDto>(HostJson.Options);
            var firstIsHome = detail!.Home.EntryId == seeded.FirstTeamId;
            using var correct = await client.PutAsJsonAsync(
                $"/api/matches/{matchId}/result",
                await CorrectionRequests.OfCurrentAsync(client, matchId, new FinishMatchRequest(ResultType.Played, firstIsHome ? 0 : 2, firstIsHome ? 2 : 0)),
                HostJson.Options);
            correct.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        var previewBody = new CascadeReplacePreviewRequest(
            StructureResolutionOccupantTarget.Population,
            seeded.FirstTeamId,
            null,
            null);
        using var preview = await client.PostAsJsonAsync(
            $"/api/stages/{seeded.DestinationStageId}/resolution/cascade-preview",
            previewBody,
            HostJson.Options);
        preview.StatusCode.Should().Be(HttpStatusCode.OK);
        var previewResult = await preview.Content.ReadFromJsonAsync<CascadeReplaceResponse>(HostJson.Options);

        using var confirm = await client.PostAsJsonAsync(
            $"/api/stages/{seeded.DestinationStageId}/resolution/cascade-replace",
            new CascadeReplaceConfirmRequest(
                StructureResolutionOccupantTarget.Population,
                seeded.FirstTeamId,
                null,
                null,
                previewResult!.VersionToken),
            HostJson.Options);
        confirm.StatusCode.Should().Be(HttpStatusCode.OK);

        using var structureResponse = await client.GetAsync($"/api/competitions/{seeded.CompetitionId}/structure");
        structureResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var structure = await structureResponse.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        var destination = structure!.Stages.Single(stage => stage.StageId == seeded.DestinationStageId);
        destination.Materialize.Should().NotBeNull();
        destination.Materialize!.EligibleCount.Should().Be(0);

        using var materialize = await client.PostAsync(
            $"/api/stages/{seeded.DestinationStageId}/matches/materialize",
            null);
        materialize.StatusCode.Should().Be(HttpStatusCode.OK);
        var materialized = await materialize.Content.ReadFromJsonAsync<MaterializeMatchesResponse>(HostJson.Options);
        materialized!.CreatedCount.Should().Be(0);

        using var listed = await client.GetAsync($"/api/stages/{seeded.DestinationStageId}/matches");
        listed.StatusCode.Should().Be(HttpStatusCode.OK);
        var matches = await listed.Content.ReadFromJsonAsync<MatchSummaryDto[]>(HostJson.Options);
        matches.Should().HaveCount(3);
        matches!
            .Select(match => Unordered(match.Home.EntryId!.Value, match.Away.EntryId!.Value))
            .Should()
            .OnlyHaveUniqueItems();
    }

    private async Task<Seed> SeedAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var draws = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = CreateCompetition.Execute($"Cascade-858 {Guid.NewGuid():N}", _clock);
        foreach (var (id, index) in FixedIds.Select((id, index) => (id, index)))
        {
            AddEntry.Execute(competition, $"T{index}", _clock, entryId: id);
        }

        var source = ConfigureStructure.Execute(
                competition,
                null,
                StructureIntent.Championship("Source"),
                _clock,
                [],
                new Dictionary<StageId, StageDraws>())
            .Stage;
        var destination = Stage.Create(
            competition.Id,
            new StageName("Next"),
            competition.Regulation,
            _clock);
        destination.AddMatchday(1, _clock);
        competition.AddStage(destination.Id, _clock);
        var competitionStages = new[] { source, destination };
        var sourceDraws = new StageDraws(source.Id);
        var destinationDraws = new StageDraws(destination.Id);
        var drawsByStage = new Dictionary<StageId, StageDraws>
        {
            [source.Id] = sourceDraws,
            [destination.Id] = destinationDraws
        };

        ReplaceStageQualificationRules.Execute(
            source,
            sourceDraws,
            [
                new QualificationIntentSpec(
                    Guid.NewGuid(),
                    1,
                    QualificationIntentSourceKind.Overall,
                    1,
                    3,
                    destination.Id.Value,
                    DestinationForm: true)
            ],
            _clock,
            competitionStages);

        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            competition,
            source,
            drawsByStage,
            competitionStages,
            _clock);
        var sourceCreated = MaterializeMatches.Execute(
            competition,
            source,
            sourceDraws,
            [],
            _clock,
            competitionStages);
        FinishByIdOrder(sourceCreated.CreatedMatches);

        ApplyQualification.Execute(
            source,
            CalculateStanding.Execute(FixedIds, sourceCreated.CreatedMatches, source.Regulation.StandingRules!, []),
            competitionStages,
            new Dictionary<StageId, StageStandingPenalties>(),
            _clock);

        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            competition,
            destination,
            drawsByStage,
            competitionStages,
            _clock);
        var destinationCreated = MaterializeMatches.Execute(
            competition,
            destination,
            destinationDraws,
            [],
            _clock,
            competitionStages);
        source.Start(_clock, []);

        competitions.Add(competition);
        stages.Add(source);
        stages.Add(destination);
        draws.AddDraws(sourceDraws);
        draws.AddDraws(destinationDraws);
        foreach (var match in sourceCreated.CreatedMatches.Concat(destinationCreated.CreatedMatches))
        {
            matches.Add(match);
        }

        await unitOfWork.SaveChangesAsync();
        return new Seed(
            competition.Id.Value,
            destination.Id.Value,
            FixedIds[0].Value,
            [
                .. sourceCreated.CreatedMatches
                    .Where(match =>
                        match.HomeEntryId.Equals(FixedIds[0]) || match.AwayEntryId.Equals(FixedIds[0]))
                    .Select(match => match.Id.Value)
            ]);
    }

    private void FinishByIdOrder(IReadOnlyList<Match> created)
    {
        var rank = FixedIds.Select((id, index) => (id, index)).ToDictionary(pair => pair.id, pair => pair.index);
        foreach (var match in created)
        {
            var homeWins = rank[match.HomeEntryId!.Value] < rank[match.AwayEntryId!.Value];
            match.Finish(
                new MatchResult(ResultType.Played, homeWins ? new Score(2, 0) : new Score(0, 2)),
                _clock);
        }
    }

    private static (Guid Left, Guid Right) Unordered(Guid home, Guid away) =>
        home.CompareTo(away) <= 0 ? (home, away) : (away, home);

    private sealed record Seed(
        Guid CompetitionId,
        Guid DestinationStageId,
        Guid FirstTeamId,
        Guid[] FirstTeamMatchIds);
}
