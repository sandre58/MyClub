// -----------------------------------------------------------------------
// <copyright file="WithdrawnChampionshipEntryEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class WithdrawnChampionshipEntryEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Championship_generates_and_starts_after_a_withdrawalAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        Guid competitionId;
        Guid withdrawn;
        StageId stageId;
        using (var scope = factory.Services.CreateScope())
        {
            var situation = TestCompetition.Create("Withdrawal", _clock).WithTeams("A", "B", "C")
                .WithStructure(StructureIntent.Championship());
            var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
            var league = situation.RequirePrimaryStage();
            league.ReplaceManualEntries(entries, _clock);
            league.Prepare(_clock);
            situation.Competition.Prepare(_clock);
            situation.Competition.Start(_clock);
            await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);

            competitionId = situation.Competition.Id.Value;
            withdrawn = entries[0].Value;
            stageId = league.Id;
        }

        using var client = factory.CreateClient();
        await PostAsync(client, $"/competitions/{competitionId}/entries/{withdrawn}/withdraw");
        await PostAsync(client, $"/stages/{stageId.Value}/matches/materialize");
        await PostAsync(client, $"/stages/{stageId.Value}/start");

        using var check = factory.Services.CreateScope();
        var matches = check.ServiceProvider.GetRequiredService<IMatchRepository>();
        var created = await matches.ListByStageForUpdateAsync(stageId);
        created.Should().HaveCount(3);
        created.Where(match => match.Involves(new EntryId(withdrawn)))
            .Should().HaveCount(2).And.OnlyContain(match => match.Status == MatchStatus.Finished);
    }

    private static async Task PostAsync(HttpClient client, string path)
    {
        using var response = await client.PostAsync(new Uri(path, UriKind.Relative), null);
        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Created, HttpStatusCode.NoContent);
    }
}
