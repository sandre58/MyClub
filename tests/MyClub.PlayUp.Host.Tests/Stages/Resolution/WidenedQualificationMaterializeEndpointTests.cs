// -----------------------------------------------------------------------
// <copyright file="WidenedQualificationMaterializeEndpointTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Host.Tests.Support;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-4")]
[Trait("Category", "Integration")]
public sealed class WidenedQualificationMaterializeEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 30, 18, 0, 0, TimeSpan.Zero));

    private static readonly EntryId[] FixedIds =
    [
        new(Guid.Parse("00000000-0000-0000-0883-000000000001")),
        new(Guid.Parse("00000000-0000-0000-0883-000000000002")),
        new(Guid.Parse("00000000-0000-0000-0883-000000000003")),
        new(Guid.Parse("00000000-0000-0000-0883-000000000004"))
    ];

    [IntegrationFact]
    public async Task Materialize_after_widening_the_qualification_books_no_team_twice_on_a_matchdayAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seeded = await SeedAsync(factory);
        using var client = factory.CreateClient();

        using var rules = await client.PutAsJsonAsync(
            $"/api/stages/{seeded.SourceStageId}/qualification-rules",
            new ReplaceStageQualificationRulesRequest(
            await HostStageRulesHttpHelpers.QualificationVersionAsync(factory, seeded.SourceStageId),
            [
                new QualificationIntentRequest(
                    seeded.IntentId,
                    1,
                    QualificationIntentSourceKind.Overall,
                    1,
                    4,
                    seeded.DestinationStageId,
                    DestinationForm: true)
            ]),
            HostJson.Options);
        rules.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var apply = await client.PostAsync($"/api/stages/{seeded.SourceStageId}/qualification/apply", null);
        apply.StatusCode.Should().Be(HttpStatusCode.OK);

        using var materialize = await client.PostAsync(
            $"/api/stages/{seeded.DestinationStageId}/matches/materialize",
            null);
        materialize.StatusCode.Should().Be(HttpStatusCode.OK);
        var materialized = await materialize.Content.ReadFromJsonAsync<MaterializeMatchesResponse>(HostJson.Options);
        materialized!.CreatedCount.Should().Be(3);

        using var listed = await client.GetAsync($"/api/stages/{seeded.DestinationStageId}/matches");
        listed.StatusCode.Should().Be(HttpStatusCode.OK);
        var matches = await listed.Content.ReadFromJsonAsync<MatchSummaryDto[]>(HostJson.Options);
        matches.Should().HaveCount(6);

        using var scope = factory.Services.CreateScope();
        var destination = await scope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(new StageId(seeded.DestinationStageId));
        var teamsByMatch = matches!.ToDictionary(
            match => match.MatchId,
            match => new[] { match.Home.EntryId!.Value, match.Away.EntryId!.Value });
        foreach (var matchday in destination!.Matchdays)
        {
            matchday.Fixtures
                .SelectMany(entry => entry.MatchIds)
                .SelectMany(matchId => teamsByMatch[matchId.Value])
                .Should()
                .OnlyHaveUniqueItems($"matchday {matchday.Number}");
        }

        destination.Matchdays.Should().HaveCount(3);
    }

    private async Task<Seed> SeedAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var draws = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = CreateCompetition.Execute($"Widening-883 {Guid.NewGuid():N}", _clock);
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

        var intentId = Guid.NewGuid();
        ReplaceStageQualificationRules.Execute(
            source,
            sourceDraws,
            [
                new QualificationIntentSpec(
                    intentId,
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
        return new Seed(source.Id.Value, destination.Id.Value, intentId);
    }

    private void FinishByIdOrder(IReadOnlyList<Match> created)
    {
        // The smallest identity finishes fourth: widening brings it in and reshuffles the rounds.
        var rank = FixedIds.Skip(1).Append(FixedIds[0])
            .Select((id, index) => (id, index))
            .ToDictionary(pair => pair.id, pair => pair.index);
        foreach (var match in created)
        {
            var homeWins = rank[match.HomeEntryId!.Value] < rank[match.AwayEntryId!.Value];
            match.Finish(
                new MatchResult(ResultType.Played, homeWins ? new Score(2, 0) : new Score(0, 2)),
                _clock);
        }
    }

    private sealed record Seed(Guid SourceStageId, Guid DestinationStageId, Guid IntentId);
}
