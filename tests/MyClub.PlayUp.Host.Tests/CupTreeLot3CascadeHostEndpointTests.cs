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
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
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
    public async Task Cup_tree_lot3_four_round_quarter_corrected_cascade_persists_after_reloadAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedCupTreeAsync(factory, StructureIntent.CupTree(4, 3, thirdPlaceEnabled: false), teamCount: 8);
        using var client = factory.CreateClient();

        await HostSeedCupTreeEntriesAsync(factory, stageId, 8);
        await PostOkAsync(client, HostUris.Prepare(stageId));
        await PostJsonOkAsync(
            client,
            HostUris.MaterializeFromSlots(stageId),
            new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));

        foreach (var pairKey in new[] { "P1", "P2", "P3", "P4" })
        {
            await PlayAndApplyProgressionViaHttpAsync(factory, client, stageId, pairKey, _clock);
        }

        foreach (var pairKey in new[] { "T2-P1", "T2-P2" })
        {
            await PostJsonOkAsync(
                client,
                HostUris.MaterializeFromSlots(stageId),
                new MaterializeCupFromOccupiedSlotsRequest(PairKeys: [pairKey]));
            await PlayAndApplyProgressionViaHttpAsync(factory, client, stageId, pairKey, _clock);
        }

        await PostJsonOkAsync(
            client,
            HostUris.MaterializeFromSlots(stageId),
            new MaterializeCupFromOccupiedSlotsRequest(PairKeys: ["T3-P1"]));
        await PlayAndApplyProgressionViaHttpAsync(factory, client, stageId, "T3-P1", _clock);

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

        await PostOkAsync(client, HostUris.Start(stageId));
        await CorrectMatchViaHttpAsync(
            client,
            quarterMatchId,
            new FinishMatchRequest(ResultType.Played, HomeGoals: 0, AwayGoals: 1));

        var previewToken = await PreviewCascadeAsync(client, stageId, staleEntryId, "T2-S1");
        previewToken.Should().NotBeNullOrWhiteSpace();
        var confirmResponse = await ConfirmCascadeAsync(client, stageId, staleEntryId, "T2-S1", previewToken);
        confirmResponse.VersionToken.Should().NotBeNullOrWhiteSpace();
        confirmResponse.VersionToken.Should().Be(previewToken);

        await using var reloaded = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using (var scope = reloaded.Services.CreateScope())
        {
            var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
            stage.FindSlot("T2-S1")!.EntryId.Should().NotBe(staleEntryId);
            stage.FindSlot("T3-S1")!.EntryId.Should().BeNull();
            var finalFixture = stage.FindFixtureByBracketPairKey("T3-P1")!;
            var match = (await scope.ServiceProvider.GetRequiredService<IMatchRepository>().ListByStageForUpdateAsync(stageId))
                .Single(m => finalFixture.MatchIds.Contains(m.Id));
            match.Result.Should().BeNull();
            match.Status.Should().Be(MatchStatus.Scheduled);
        }
    }

    [IntegrationFact]
    public async Task Cup_tree_lot3_semi_third_place_corrected_cascade_persists_after_reloadAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedCupTreeAsync(factory, StructureIntent.CupTree(4, 3, thirdPlaceEnabled: true), teamCount: 8);
        using var client = factory.CreateClient();

        await HostSeedCupTreeEntriesAsync(factory, stageId, 8);
        await PostOkAsync(client, HostUris.Prepare(stageId));
        await PostJsonOkAsync(
            client,
            HostUris.MaterializeFromSlots(stageId),
            new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));

        foreach (var pairKey in new[] { "P1", "P2", "P3", "P4" })
        {
            await PlayAndApplyProgressionViaHttpAsync(factory, client, stageId, pairKey, _clock);
        }

        foreach (var pairKey in new[] { "T2-P1", "T2-P2" })
        {
            await PostJsonOkAsync(
                client,
                HostUris.MaterializeFromSlots(stageId),
                new MaterializeCupFromOccupiedSlotsRequest(PairKeys: [pairKey]));
            await PlayAndApplyProgressionViaHttpAsync(factory, client, stageId, pairKey, _clock);
        }

        var terminalPairs = await ListBracketPairKeysAsync(factory, stageId, roundNumber: 3);
        await PostJsonOkAsync(
            client,
            HostUris.MaterializeFromSlots(stageId),
            new MaterializeCupFromOccupiedSlotsRequest(PairKeys: terminalPairs.ToArray()));
        foreach (var pairKey in terminalPairs)
        {
            await PlayAndApplyProgressionViaHttpAsync(factory, client, stageId, pairKey, _clock);
        }

        Guid semiMatchId;
        Guid staleEntryId;
        using (var scope = factory.Services.CreateScope())
        {
            var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
            var semiFixture = stage.FindFixtureByBracketPairKey("T2-P1")!;
            var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().ListByStageForUpdateAsync(stageId);
            semiMatchId = matches.Single(m => semiFixture.MatchIds.Contains(m.Id)).Id.Value;
            staleEntryId = stage.FindSlot("T3-S1")!.EntryId!.Value.Value;
        }

        await PostOkAsync(client, HostUris.Start(stageId));
        await CorrectMatchViaHttpAsync(
            client,
            semiMatchId,
            new FinishMatchRequest(ResultType.Played, HomeGoals: 0, AwayGoals: 1));

        var previewToken = await PreviewCascadeAsync(client, stageId, staleEntryId, "T3-S1");
        var confirmResponse = await ConfirmCascadeAsync(client, stageId, staleEntryId, "T3-S1", previewToken);
        confirmResponse.VersionToken.Should().NotBeNullOrWhiteSpace();

        await using var reloaded = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using (var scope = reloaded.Services.CreateScope())
        {
            var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
            var semi = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(new MatchId(semiMatchId));
            semi!.Result.Should().NotBeNull();
            stage.FindSlot("T3-S1")!.EntryId.Should().NotBe(staleEntryId);
            var pfFixture = stage.FindFixtureByBracketPairKey("PF-P1")!;
            var pf = (await scope.ServiceProvider.GetRequiredService<IMatchRepository>().ListByStageForUpdateAsync(stageId))
                .Single(m => pfFixture.MatchIds.Contains(m.Id));
            pf.Result.Should().BeNull();
        }
    }

    [IntegrationFact(Skip = "Inter-phase sortie prepare gate blocks full HTTP seeding; peer exit cascade is covered by application Tree_12_6_3 tests.")]
    public async Task Cup_tree_lot3_round1_correction_cascades_to_peer_exit_with_tokenAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (cupStageId, peerStageId) = await SeedCupTreeWithPeerAsync(
            factory,
            StructureIntent.CupTree(4, 2, thirdPlaceEnabled: false),
            teamCount: 8);
        using var client = factory.CreateClient();

        Guid p1MatchId;
        Guid peerBefore;
        using (var scope = factory.Services.CreateScope())
        {
            var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var cup = (await stages.GetByIdForUpdateAsync(cupStageId))!;
            var peer = (await stages.GetByIdForUpdateAsync(peerStageId))!;
            var competition = (await competitions.GetByIdForUpdateAsync(cup.CompetitionId))!;
            var entries = competition.Entries.Take(8).ToArray();
            cup.ReplaceAffectationAuthoring(entries.Select(entry => entry.Id).ToArray(), _clock);
            for (var i = 0; i < 8; i++)
            {
                cup.ApplyResolvedEntry($"S{i + 1}", entries[i].Id, _clock);
            }

            PrepareStage.Execute(cup, [cup, peer], _clock);
            var materialized = MaterializeCupFromOccupiedSlots.Execute(
                competition,
                cup,
                ["P1"],
                [],
                _clock,
                [cup, peer]);
            var match = materialized.CreatedMatches[0];
            matches.Add(match);
            match.Start(_clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
            var p1 = cup.FindFixtureByBracketPairKey("P1")!;
            ApplyProgressionOutcome.Execute(cup, p1.Id, [match], [cup, peer], _clock, [match]);
            peerBefore = peer.FindSlot("S1")!.EntryId!.Value.Value;
            p1MatchId = match.Id.Value;
            await unitOfWork.SaveChangesAsync();
        }

        await PostOkAsync(client, HostUris.Start(cupStageId));
        await CorrectMatchViaHttpAsync(
            client,
            p1MatchId,
            new FinishMatchRequest(ResultType.Played, HomeGoals: 0, AwayGoals: 1));

        Guid staleEntryId;
        string staleSlotKey;
        using (var scope = factory.Services.CreateScope())
        {
            var cup = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(cupStageId))!;
            var peer = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(peerStageId))!;
            var competition = (await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().GetByIdForUpdateAsync(cup.CompetitionId))!;
            var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().ListByStageForUpdateAsync(cupStageId);
            var stale = ResolutionFreshnessDetector
                .Inspect(
                    competition,
                    [cup, peer],
                    matches
                        .GroupBy(match => match.StageId)
                        .ToDictionary(
                            group => group.Key,
                            group => (IReadOnlyList<MatchSummaryRow>)[
                                .. group.Select(match => new MatchSummaryRow(
                                    match.Id,
                                    match.StageId,
                                    match.Status,
                                    match.HomeEntryId,
                                    match.AwayEntryId,
                                    match.Result,
                                    match.HasObservedLive))
                            ]))
                .Single(assessment =>
                    assessment.StageId == peerStageId.Value
                    && assessment.State == StructureResolutionFreshness.Perime);
            staleEntryId = stale.EntryId;
            staleSlotKey = stale.SlotKey!;
        }

        var previewToken = await PreviewCascadeAsync(client, peerStageId, staleEntryId, staleSlotKey);
        previewToken.Should().NotBeNullOrWhiteSpace();
        var confirmResponse = await ConfirmCascadeAsync(client, peerStageId, staleEntryId, staleSlotKey, previewToken);
        confirmResponse.VersionToken.Should().NotBeNullOrWhiteSpace();

        await using var reloaded = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using (var scope = reloaded.Services.CreateScope())
        {
            var peer = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(peerStageId))!;
            peer.FindSlot("S1")!.EntryId!.Value.Value.Should().NotBe(peerBefore);
        }
    }

    private static async Task<CascadeReplaceResponse> PreviewAndConfirmCascadeAsync(
        HttpClient client,
        StageId stageId,
        Guid staleEntryId,
        string slotKey)
    {
        var previewToken = await PreviewCascadeAsync(client, stageId, staleEntryId, slotKey);
        return await ConfirmCascadeAsync(client, stageId, staleEntryId, slotKey, previewToken);
    }

    private static async Task<string> PreviewCascadeAsync(
        HttpClient client,
        StageId stageId,
        Guid staleEntryId,
        string slotKey)
    {
        using var preview = await client.PostAsJsonAsync(
            HostUris.CascadePreview(stageId),
            new CascadeReplacePreviewRequest(
                StructureResolutionOccupantTarget.Slot,
                staleEntryId,
                slotKey,
                null),
            HostJson.Options);
        preview.StatusCode.Should().Be(HttpStatusCode.OK);
        var previewResponse = await preview.Content.ReadFromJsonAsync<CascadeReplaceResponse>(HostJson.Options);
        previewResponse.Should().NotBeNull();
        previewResponse!.PlayedMatches.Should().NotBeEmpty();
        return previewResponse.VersionToken;
    }

    private static async Task<CascadeReplaceResponse> ConfirmCascadeAsync(
        HttpClient client,
        StageId stageId,
        Guid staleEntryId,
        string slotKey,
        string previewToken)
    {
        using var confirm = await client.PostAsJsonAsync(
            HostUris.CascadeConfirm(stageId),
            new CascadeReplaceConfirmRequest(
                StructureResolutionOccupantTarget.Slot,
                staleEntryId,
                slotKey,
                null,
                previewToken),
            HostJson.Options);
        confirm.StatusCode.Should().Be(HttpStatusCode.OK);
        var confirmResponse = await confirm.Content.ReadFromJsonAsync<CascadeReplaceResponse>(HostJson.Options);
        confirmResponse.Should().NotBeNull();
        return confirmResponse!;
    }

    private static async Task CorrectMatchViaHttpAsync(HttpClient client, Guid matchId, FinishMatchRequest request)
    {
        using var correct = await client.PutAsJsonAsync($"/matches/{matchId}/result", request, HostJson.Options);
        if (correct.StatusCode != HttpStatusCode.NoContent)
        {
            var detail = await correct.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"PUT /matches/{matchId}/result returned {(int)correct.StatusCode}: {detail}");
        }
    }

    private static async Task PlayAndApplyProgressionViaHttpAsync(
        PlayUpWebApplicationFactory factory,
        HttpClient client,
        StageId stageId,
        string pairKey,
        IClock clock)
    {
        FixtureId fixtureId;
        if (await TryFindFixtureIdAsync(factory, stageId, pairKey) is not { } resolvedFixtureId)
        {
            await PostJsonOkAsync(
                client,
                HostUris.MaterializeFromSlots(stageId),
                new MaterializeCupFromOccupiedSlotsRequest(PairKeys: [pairKey]));
            fixtureId = (await TryFindFixtureIdAsync(factory, stageId, pairKey))
                ?? throw new InvalidOperationException($"Fixture {pairKey} missing after materialize.");
        }
        else
        {
            fixtureId = resolvedFixtureId;
        }

        using (var scope = factory.Services.CreateScope())
        {
            var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
            var fixture = stage.FindFixtureByBracketPairKey(pairKey)!;
            var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().ListByStageForUpdateAsync(stageId);
            var match = matches.Single(m => fixture.MatchIds.Contains(m.Id));
            match.Start(clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), clock);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        await PostOkAsync(client, HostUris.ApplyProgression(stageId, fixtureId));
    }

    private static async Task<FixtureId?> TryFindFixtureIdAsync(
        PlayUpWebApplicationFactory factory,
        StageId stageId,
        string pairKey)
    {
        using var scope = factory.Services.CreateScope();
        var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId);
        return stage?.FindFixtureByBracketPairKey(pairKey)?.Id;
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

    private async Task<(StageId CupStageId, StageId PeerStageId)> SeedCupTreeWithPeerAsync(
        PlayUpWebApplicationFactory factory,
        StructureIntent intent,
        int teamCount)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Cup tree lot3 cascade peer", _clock).WithTeams(teamCount);
        situation.WithStructure(intent);
        var cup = situation.RequirePrimaryStage();
        var peer = situation.AddBareStage("Peer exit");
        var entryRound = cup.Rounds.Single(round => round.CupTreeRoundNumber == 1);
        var entryPairCount = cup.BracketPairs.Count(pair => pair.RoundNumber == 1);
        for (var i = 1; i <= entryPairCount; i++)
        {
            peer.AddSlot($"S{i}");
        }

        ReplaceStageProgressionRules.Execute(
            cup,
            [
                new ProgressionIntentSpec(
                    IntentId: null,
                    Order: 1,
                    RoundId: entryRound.Id,
                    Outcome: ProgressionOutcome.Loser,
                    DestinationStageId: peer.Id,
                    DestinationSlotKeys: peer.Slots.Select(slot => slot.SlotKey).ToArray())
            ],
            _clock,
            [cup, peer]);
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return (cup.Id, peer.Id);
    }

    private static async Task<IReadOnlyList<string>> ListBracketPairKeysAsync(
        PlayUpWebApplicationFactory factory,
        StageId stageId,
        int roundNumber)
    {
        using var scope = factory.Services.CreateScope();
        var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
        return stage.BracketPairs
            .Where(pair => pair.RoundNumber == roundNumber)
            .Select(pair => pair.PairKey)
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();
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

        public static Uri Start(StageId stageId) =>
            new($"/stages/{stageId.Value}/start", UriKind.Relative);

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
