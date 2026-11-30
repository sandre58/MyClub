// -----------------------------------------------------------------------
// <copyright file="CupTreeLot3CascadeHostEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// Lot 3 — cup-tree cascade persisted across reload (Testcontainers).
/// </summary>
[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class CupTreeLot3CascadeHostEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 30, 22, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Cup_tree_lot3_quarter_corrected_cascade_persists_after_reloadAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedCupTreeAsync(factory, StructureIntent.CupTree(2, 2, thirdPlaceEnabled: false), teamCount: 4);
        using var client = factory.CreateClient();

        await HostSeedCupTreeEntriesAsync(factory, stageId, 4);
        await PostOkAsync(client, HostUris.Prepare(stageId));
        await PostJsonOkAsync(
            client,
            HostUris.MaterializeFromSlots(stageId),
            new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));

        foreach (var pairKey in new[] { "P1", "P2" })
        {
            await PlayAndApplyProgressionViaHttpAsync(factory, client, stageId, pairKey);
        }

        await PostJsonOkAsync(
            client,
            HostUris.MaterializeFromSlots(stageId),
            new MaterializeCupFromOccupiedSlotsRequest(PairKeys: ["T2-P1"]));
        await PlayAndApplyProgressionViaHttpAsync(factory, client, stageId, "T2-P1");

        Guid quarterMatchId;
        Guid staleEntryId;
        using (var scope = factory.Services.CreateScope())
        {
            var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
            var fixtureP1 = stage.FindFixtureByBracketPairKey("P1")!;
            var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().ListByStageForUpdateAsync(stageId);
            var quarter = matches.Single(m => fixtureP1.MatchIds.Contains(m.Id));
            quarterMatchId = quarter.Id.Value;
            staleEntryId = stage.FindSlot("T2-S1")!.EntryId!.Value.Value;
        }

        using (var scope = factory.Services.CreateScope())
        {
            var quarter = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
                .GetByIdForUpdateAsync(new MatchId(quarterMatchId));
            quarter!.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        var previewBody = new CascadeReplacePreviewRequest(
            StructureResolutionOccupantTarget.Slot,
            staleEntryId,
            "T2-S1",
            null);
        using var preview = await client.PostAsJsonAsync(
            HostUris.CascadePreview(stageId),
            previewBody,
            HostJson.Options);
        preview.StatusCode.Should().Be(HttpStatusCode.OK);
        var previewResponse = await preview.Content.ReadFromJsonAsync<CascadeReplaceResponse>(HostJson.Options);
        previewResponse.Should().NotBeNull();
        previewResponse!.PlayedMatches.Should().NotBeEmpty();

        using var confirm = await client.PostAsJsonAsync(
            HostUris.CascadeConfirm(stageId),
            new CascadeReplaceConfirmRequest(
                StructureResolutionOccupantTarget.Slot,
                staleEntryId,
                "T2-S1",
                null,
                previewResponse.VersionToken),
            HostJson.Options);
        confirm.StatusCode.Should().Be(HttpStatusCode.OK);
        var confirmResponse = await confirm.Content.ReadFromJsonAsync<CascadeReplaceResponse>(HostJson.Options);
        confirmResponse!.VersionToken.Should().NotBeNullOrWhiteSpace();

        await using var reloaded = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using (var scope = reloaded.Services.CreateScope())
        {
            var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
            stage.FindSlot("T2-S1")!.EntryId.Should().NotBe(staleEntryId);
            var finalFixture = stage.FindFixtureByBracketPairKey("T2-P1")!;
            var match = (await scope.ServiceProvider.GetRequiredService<IMatchRepository>().ListByStageForUpdateAsync(stageId))
                .Single(m => finalFixture.MatchIds.Contains(m.Id));
            match.Result.Should().BeNull();
            match.Status.Should().Be(MatchStatus.Scheduled);
        }
    }

    private async Task PlayAndApplyProgressionViaHttpAsync(
        PlayUpWebApplicationFactory factory,
        HttpClient client,
        StageId stageId,
        string pairKey)
    {
        FixtureId fixtureId;
        using (var scope = factory.Services.CreateScope())
        {
            var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
            var fixture = stage.FindFixtureByBracketPairKey(pairKey)
                ?? throw new InvalidOperationException($"Fixture {pairKey} missing.");
            fixtureId = fixture.Id;
            var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().ListByStageForUpdateAsync(stageId);
            var match = matches.Single(m => fixture.MatchIds.Contains(m.Id));
            match.Start(_clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        await PostOkAsync(client, HostUris.ApplyProgression(stageId, fixtureId));
    }

    private static async Task PostOkAsync(HttpClient client, Uri uri)
    {
        using var response = await client.PostAsync(uri, content: null);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private static async Task PostJsonOkAsync<T>(HttpClient client, Uri uri, T body)
    {
        using var response = await client.PostAsJsonAsync(uri, body);
        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);
    }

    private async Task<StageId> SeedCupTreeAsync(
        PlayUpWebApplicationFactory factory,
        StructureIntent intent,
        int teamCount)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Cup tree lot3 cascade", _clock).WithTeams(teamCount);
        situation.WithStructure(intent);
        var stage = situation.RequirePrimaryStage();
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return stage.Id;
    }

    private static async Task HostSeedCupTreeEntriesAsync(PlayUpWebApplicationFactory factory, StageId stageId, int slotCount)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var stage = (await stages.GetByIdForUpdateAsync(stageId))!;
        var competition = (await competitions.GetByIdForUpdateAsync(stage.CompetitionId))!;
        var entries = competition.Entries.Take(slotCount).ToArray();
        stage.ReplaceAffectationAuthoring(entries.Select(entry => entry.Id).ToArray(), clock);
        for (var i = 0; i < slotCount; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i].Id, clock);
        }

        await unitOfWork.SaveChangesAsync();
    }

    private static class HostUris
    {
        public static Uri Prepare(StageId stageId) =>
            new($"/stages/{stageId.Value}/prepare", UriKind.Relative);

        public static Uri MaterializeFromSlots(StageId stageId) =>
            new($"/stages/{stageId.Value}/matches/materialize-from-slots", UriKind.Relative);

        public static Uri ApplyProgression(StageId stageId, FixtureId fixtureId) =>
            new($"/stages/{stageId.Value}/fixtures/{fixtureId.Value}/apply-progression", UriKind.Relative);

        public static Uri CascadePreview(StageId stageId) =>
            new($"/stages/{stageId.Value}/resolution/cascade-preview", UriKind.Relative);

        public static Uri CascadeConfirm(StageId stageId) =>
            new($"/stages/{stageId.Value}/resolution/cascade-replace", UriKind.Relative);
    }
}
