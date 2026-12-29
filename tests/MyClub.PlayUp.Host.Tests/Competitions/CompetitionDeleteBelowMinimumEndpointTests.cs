// -----------------------------------------------------------------------
// <copyright file="CompetitionDeleteBelowMinimumEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-1")]
[Trait("Category", "Integration")]
public sealed class CompetitionDeleteBelowMinimumEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 29, 10, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Delete_on_Ready_reloads_Draft_and_blocks_competition_and_stage_startAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var situation = TestCompetition.Create("Delete Ready", _clock)
            .WithTeams("Alpha", "Bravo")
            .WithStructure(StructureIntent.Championship(stageName: "League"))
            .PrepareCompetition();
        await PersistAsync(factory, situation);

        var competitionId = situation.Competition.Id;
        var stageId = situation.RequirePrimaryStage().Id;
        var deleted = situation.Competition.Entries[0].Id;

        using (var delete = await client.PostAsync(
                   $"/api/competitions/{competitionId.Value}/entries/{deleted.Value}/delete",
                   null))
        {
            delete.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var loaded = await ReloadCompetitionAsync(factory, competitionId);
        loaded.Status.Should().Be(CompetitionStatus.Draft);
        loaded.Entries.Should().ContainSingle();

        using (var startCompetition = await client.PostAsync(
                   $"/api/competitions/{competitionId.Value}/start",
                   null))
        {
            startCompetition.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await HostProblemDetails.ReadCodeAsync(startCompetition)).Should()
                .Be(CompetitionErrorCodes.InvalidTransition);
        }

        using (var prepareStage = await client.PostAsync($"/api/stages/{stageId.Value}/prepare", null))
        {
            prepareStage.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var startStage = await client.PostAsync($"/api/stages/{stageId.Value}/start", null);
        startStage.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(startStage)).Should()
            .Be(ApplicationErrorCodes.StartBlockedCompetitionBelowMinimumTeams);
    }

    [IntegrationFact]
    public async Task Delete_lot_on_Ready_reloads_DraftAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var situation = TestCompetition.Create("Delete lot Ready", _clock)
            .WithTeams("Alpha", "Bravo")
            .WithStructure(StructureIntent.Championship(stageName: "League"))
            .PrepareCompetition();
        await PersistAsync(factory, situation);

        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{situation.Competition.Id.Value}/entry-lots/delete",
            new EntryIdsRequest([.. situation.Competition.Entries.Select(entry => entry.Id.Value)]),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var loaded = await ReloadCompetitionAsync(factory, situation.Competition.Id);
        loaded.Status.Should().Be(CompetitionStatus.Draft);
        loaded.Entries.Should().BeEmpty();
    }

    [IntegrationFact]
    public async Task Delete_lot_refused_on_second_entry_reloads_ReadyAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var situation = TestCompetition.Create("Lot refuse Ready", _clock)
            .WithTeams("Draft A", "Draft B", "Ready A", "Ready B");
        var draftStage = situation.AddKnockoutStage("Draft cup", "Tour 1", ["S1", "S2"]);
        var readyStage = situation.AddKnockoutStage("Ready cup", "Tour 1", ["S1", "S2"]);
        var entries = situation.Competition.Entries.ToArray();
        draftStage.ReplaceManualEntries([entries[0].Id, entries[1].Id], _clock);
        readyStage.ReplaceManualEntries([entries[2].Id, entries[3].Id], _clock);
        readyStage.AssignEntryToSlot("S1", entries[2].Id, CompetitionInboundFeeds.For(readyStage, situation.Stages), _clock);
        readyStage.AssignEntryToSlot("S2", entries[3].Id, CompetitionInboundFeeds.For(readyStage, situation.Stages), _clock);
        situation.PrepareCompetition();
        StageLifecycleTestSupport.EnsureReadyForMaterialize(
            situation.Competition,
            readyStage,
            situation.DrawsByStage,
            situation.Stages,
            _clock);
        await PersistAsync(factory, situation);

        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{situation.Competition.Id.Value}/entry-lots/delete",
            new EntryIdsRequest([entries[0].Id.Value, entries[2].Id.Value]),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await HostProblemDetails.ReadCodeAsync(response)).Should().Be(StageErrorCodes.StructureLocked);

        var loaded = await ReloadCompetitionAsync(factory, situation.Competition.Id);
        loaded.Status.Should().Be(CompetitionStatus.Ready);
        loaded.Entries.Should().HaveCount(4);
    }

    private static async Task PersistAsync(PlayUpWebApplicationFactory factory, TestCompetition situation)
    {
        using var scope = factory.Services.CreateScope();
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
    }

    private static async Task<Competition> ReloadCompetitionAsync(
        PlayUpWebApplicationFactory factory,
        CompetitionId competitionId)
    {
        using var scope = factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>()
            .GetByIdForUpdateAsync(competitionId))!;
    }
}
