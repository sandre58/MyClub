// -----------------------------------------------------------------------
// <copyright file="DeleteCompetitionEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Infrastructure.Persistence;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-1")]
[Trait("Category", "Integration")]
public sealed class DeleteCompetitionEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Delete_returns_204_then_404Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var competitionId = await SeedAsync(factory, started: false);
        using var client = factory.CreateClient();
        (await CanDeleteAsync(client, competitionId)).Should().BeTrue();

        using var response = await client.DeleteAsync(CompetitionUri(competitionId));

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var overview = await client.GetAsync(OverviewUri(competitionId));
        overview.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await CountDeletedEventsAsync(factory, competitionId)).Should().Be(1);

        using var second = await client.DeleteAsync(CompetitionUri(competitionId));
        second.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await second.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem!.Extensions["code"]!.ToString().Should().Be(ApplicationErrorCodes.CompetitionNotFound);
    }

    [IntegrationFact]
    public async Task Delete_with_a_started_stage_returns_409_and_keeps_the_competitionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var competitionId = await SeedAsync(factory, started: true);
        using var client = factory.CreateClient();
        (await CanDeleteAsync(client, competitionId)).Should().BeFalse();

        using var response = await client.DeleteAsync(CompetitionUri(competitionId));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem!.Extensions["code"]!.ToString().Should().Be(CompetitionErrorCodes.DeletionNotAllowed);

        using var overview = await client.GetAsync(OverviewUri(competitionId));
        overview.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static Uri CompetitionUri(CompetitionId competitionId) =>
        new($"/api/competitions/{competitionId.Value}", UriKind.Relative);

    private static Uri OverviewUri(CompetitionId competitionId) =>
        new($"/api/competitions/{competitionId.Value}/overview", UriKind.Relative);

    private static async Task<bool> CanDeleteAsync(HttpClient client, CompetitionId competitionId)
    {
        using var document = JsonDocument.Parse(await client.GetStringAsync(OverviewUri(competitionId)));
        return document.RootElement.GetProperty("canDelete").GetBoolean();
    }

    private static async Task<int> CountDeletedEventsAsync(
        PlayUpWebApplicationFactory factory,
        CompetitionId competitionId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PlayUpDbContext>().Database
            .SqlQuery<int>(
                $"""
                 SELECT count(*)::int AS "Value" FROM outbox_messages
                 WHERE event_type = 'playup.competition.deleted.v1' AND aggregate_id = {competitionId.Value}
                 """)
            .SingleAsync();
    }

    private async Task<CompetitionId> SeedAsync(PlayUpWebApplicationFactory factory, bool started)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Delete Cup", _clock)
            .WithTeams("Alpha", "Bravo")
            .WithStructure(StructureIntent.Championship(stageName: "League"))
            .PrepareCompetition();
        if (started)
        {
            situation.PreparePrimaryStage().StartPrimaryStage();
        }

        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return situation.Competition.Id;
    }
}
