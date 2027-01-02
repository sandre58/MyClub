// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneSlotFeedEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Tests.Support;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-2")]
[Trait("Category", "Integration")]
public sealed class SwissRoundOneSlotFeedEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 17, 11, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Put_qualification_to_a_missing_swiss_case_returns_404_slot_not_foundAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (sourceId, swissId) = await SeedAsync(factory);

        using var client = factory.CreateClient();
        using var response = await client.PutAsJsonAsync(
            new Uri($"/api/stages/{sourceId.Value}/qualification-rules", UriKind.Relative),
            new ReplaceStageQualificationRulesRequest(
            await HostStageRulesHttpHelpers.QualificationVersionAsync(factory, sourceId.Value),
            [
                new QualificationIntentRequest(
                    Guid.NewGuid(),
                    1,
                    QualificationIntentSourceKind.Overall,
                    1,
                    1,
                    swissId.Value,
                    DestinationSlotKeys: ["S9"])
            ]),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        Code(problem!).Should().Be(StageErrorCodes.SlotNotFound);
    }

    private async Task<(StageId SourceId, StageId SwissId)> SeedAsync(PlayUpWebApplicationFactory factory)
    {
        var competition = CreateCompetition.Execute($"swiss-slot-{Guid.NewGuid():N}", _clock);
        var source = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, [], new Dictionary<StageId, StageDraws>()).Stage;
        var swiss = AddCompetitionStage.Execute(competition, StructureIntent.Swiss(3, 4), _clock);

        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().Add(competition);
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        stages.Add(source);
        stages.Add(swiss);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        return (source.Id, swiss.Id);
    }

    private static string? Code(ProblemDetails problem) =>
        !problem.Extensions.TryGetValue("code", out var raw) || raw is null
            ? null
            : raw switch
            {
                string text => text,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
                _ => raw.ToString()
            };
}
