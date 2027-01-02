// -----------------------------------------------------------------------
// <copyright file="StaleStageRulesEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Tests.Support;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-2")]
[Trait("Category", "Integration")]
public sealed class StaleStageRulesEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 30, 8, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Final_ranking_rules_based_on_an_outdated_version_are_refused_and_write_nothingAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedAsync(factory);
        using var client = factory.CreateClient();
        var read = (await ReadSourceAsync(client, seed)).FinalRankingRulesVersion;

        using var first = await PutFinalRankingAsync(client, seed, read, 2);
        first.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var outdated = await PutFinalRankingAsync(client, seed, read, 3);

        outdated.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(outdated)).Should().Be(ApplicationErrorCodes.ContentStale);
        var stored = await ReadSourceAsync(client, seed);
        stored.FinalRankings.Should().ContainSingle().Which.Rank.Should().Be(2);
        using var reloaded = await PutFinalRankingAsync(client, seed, stored.FinalRankingRulesVersion, 3);
        reloaded.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [IntegrationFact]
    public async Task Final_ranking_rules_already_stored_are_accepted_from_an_outdated_versionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedAsync(factory);
        using var client = factory.CreateClient();
        var read = (await ReadSourceAsync(client, seed)).FinalRankingRulesVersion;

        using var first = await PutFinalRankingAsync(client, seed, read, 2);
        using var repeated = await PutFinalRankingAsync(client, seed, read, 2);

        first.StatusCode.Should().Be(HttpStatusCode.NoContent);
        repeated.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [IntegrationFact]
    public async Task Clearing_progression_rules_from_an_outdated_version_is_refusedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedAsync(factory);
        using var client = factory.CreateClient();

        using var outdated = await client.PutAsJsonAsync(
            $"/api/stages/{seed.SourceId}/progression-rules",
            new ReplaceStageProgressionRulesRequest("outdated", Clear: true),
            HostJson.Options);

        outdated.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(outdated)).Should().Be(ApplicationErrorCodes.ContentStale);
        (await ReadSourceAsync(client, seed)).HasProgressionRules.Should().BeTrue();
    }

    [IntegrationFact]
    public async Task An_outdated_version_is_reported_before_what_the_old_content_makes_invalidAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedAsync(factory);
        using var client = factory.CreateClient();

        using var outdated = await client.PutAsJsonAsync(
            $"/api/stages/{seed.SourceId}/qualification-rules",
            new ReplaceStageQualificationRulesRequest(
                "outdated",
                [new QualificationIntentRequest(Guid.NewGuid(), 1, QualificationIntentSourceKind.Overall, 1, 1, Guid.NewGuid())]),
            HostJson.Options);

        outdated.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(outdated)).Should().Be(ApplicationErrorCodes.ContentStale);
    }

    [IntegrationFact]
    public async Task Rules_read_from_stored_paths_keep_their_version_and_can_be_replacedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedAsync(factory);
        using var client = factory.CreateClient();
        var read = (await ReadSourceAsync(client, seed)).QualificationRulesVersion;

        (await ReadSourceAsync(client, seed)).QualificationRulesVersion.Should().Be(read);
        using var clear = await client.PutAsJsonAsync(
            $"/api/stages/{seed.SourceId}/qualification-rules",
            new ReplaceStageQualificationRulesRequest(read, Clear: true),
            HostJson.Options);

        clear.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ReadSourceAsync(client, seed)).QualificationRulesVersion.Should().NotBe(read);
    }

    [IntegrationFact]
    public async Task Removing_a_destination_phase_makes_the_source_rules_version_outdatedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedAsync(factory);
        using var client = factory.CreateClient();
        var read = (await ReadSourceAsync(client, seed)).ProgressionRulesVersion;

        using var removed = await client.DeleteAsync($"/api/competitions/{seed.CompetitionId}/stages/{seed.DestinationId}");
        removed.IsSuccessStatusCode.Should().BeTrue();

        (await ReadSourceAsync(client, seed)).ProgressionRulesVersion.Should().NotBe(read);
    }

    private static Task<StructureStageHubSummaryDto> ReadSourceAsync(HttpClient client, Seed seed) =>
        HostStageRulesHttpHelpers.ReadStageAsync(client, seed.CompetitionId, seed.SourceId);

    private static Task<HttpResponseMessage> PutFinalRankingAsync(HttpClient client, Seed seed, string expectedVersion, int rank) =>
        client.PutAsJsonAsync(
            $"/api/stages/{seed.SourceId}/final-ranking-rules",
            new ReplaceStageFinalRankingRulesRequest(
                expectedVersion,
                [new FinalRankingPathRequest(ProgressionOutcome.Winner, rank, "P1")]),
            HostJson.Options);

    private async Task<Seed> SeedAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Stale rules", _clock)
            .WithTeams("Home FC", "Away FC");
        var source = situation.AddKnockoutStage("QF", "R1", ["S1", "S2"]);
        var destination = situation.AddBareStage("SF");
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules([new ProgressionPath("P1", ProgressionOutcome.Winner, PathDestination.ForPopulation(destination.Id))]),
            _clock,
            [source, destination]);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(destination.Id))
            ]),
            _clock);
        source.ReplaceFinalRankingRules(
            new FinalRankingRules([new FinalRankingPath("P1", ProgressionOutcome.Winner, 1)]),
            _clock);

        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return new Seed(source.CompetitionId.Value, source.Id.Value, destination.Id.Value);
    }

    private sealed record Seed(Guid CompetitionId, Guid SourceId, Guid DestinationId);
}
