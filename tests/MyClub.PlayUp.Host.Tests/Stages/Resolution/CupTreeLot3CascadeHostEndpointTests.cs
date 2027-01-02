// -----------------------------------------------------------------------
// <copyright file="CupTreeLot3CascadeHostEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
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
[Collection("host-postgres-2")]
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
        await HostEnsureKnockoutTieDecidableAsync(factory, stageId);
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

        await MaterializeCupPairViaHttpOrThrowAsync(client, stageId, "T3-P1");
        await PlayAndApplyProgressionViaHttpAsync(factory, client, stageId, "T3-P1", _clock);
        await MaterializeCupPairViaHttpOrThrowAsync(client, stageId, "PF-P1");
        await PlayAndApplyProgressionViaHttpAsync(factory, client, stageId, "PF-P1", _clock);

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
        confirmResponse.VersionToken.Should().Be(previewToken);

        await using var reloaded = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using (var scope = reloaded.Services.CreateScope())
        {
            var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
            var semi = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().GetByIdForUpdateAsync(new MatchId(semiMatchId));
            semi!.Result.Should().NotBeNull();
            var newWinnerId = semi.AwayEntryId!.Value.Value;
            var newLoserId = semi.HomeEntryId!.Value.Value;
            stage.FindSlot("T3-S1")!.EntryId.Should().NotBe(staleEntryId);
            stage.FindSlot("T3-S1")!.EntryId!.Value.Value.Should().Be(newWinnerId);
            stage.FindSlot("PF-S1")!.EntryId!.Value.Value.Should().Be(newLoserId);
            var pfFixture = stage.FindFixtureByBracketPairKey("PF-P1")!;
            var finalFixture = stage.FindFixtureByBracketPairKey("T3-P1")!;
            var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().ListByStageForUpdateAsync(stageId);
            matches.Single(m => pfFixture.MatchIds.Contains(m.Id)).Result.Should().BeNull();
            matches.Single(m => finalFixture.MatchIds.Contains(m.Id)).Result.Should().BeNull();
        }
    }

    [IntegrationFact]
    public async Task Cup_tree_lot3_round1_correction_cascades_to_peer_exit_with_tokenAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await Seed12X6X3TerminalPeerSortiesPlayedInProcessAsync(factory);
        using var client = factory.CreateClient();

        await PostOkAsync(client, HostUris.Start(seed.CupStageId));
        await CorrectMatchViaHttpAsync(
            client,
            seed.P1MatchId,
            new FinishMatchRequest(ResultType.Played, HomeGoals: 0, AwayGoals: 1));

        var previewToken = await PreviewCascadeAsync(
            client,
            seed.CupStageId,
            seed.StaleT2S1EntryId,
            "T2-S1");
        previewToken.Should().NotBeNullOrWhiteSpace();
        var confirmResponse = await ConfirmCascadeAsync(
            client,
            seed.CupStageId,
            seed.StaleT2S1EntryId,
            "T2-S1",
            previewToken);
        confirmResponse.VersionToken.Should().Be(previewToken);

        await using var reloaded = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var scope = reloaded.Services.CreateScope();
        var cup = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(seed.CupStageId))!;
        var peer = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(seed.PeerStageId))!;
        cup.FindSlot("T2-S1")!.EntryId.Should().NotBe(seed.StaleT2S1EntryId);
        cup.Slots
            .Where(slot => slot.SlotKey.StartsWith("T3-S", StringComparison.Ordinal))
            .Select(slot => slot.EntryId)
            .Should()
            .NotBeEquivalentTo(seed.T3OccupantsBefore);
        peer.Slots
            .Select(slot => slot.EntryId)
            .Should()
            .NotBeEquivalentTo(seed.PeerOccupantsBefore);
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
        previewResponse.PlayedMatches.Should().NotBeEmpty();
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
        return confirmResponse;
    }

    private static async Task CorrectMatchViaHttpAsync(HttpClient client, Guid matchId, FinishMatchRequest request)
    {
        using var correct = await client.PutAsJsonAsync(
            $"/api/matches/{matchId}/result",
            await CorrectionRequests.OfCurrentAsync(client, matchId, request),
            HostJson.Options);
        if (correct.StatusCode != HttpStatusCode.NoContent)
        {
            var detail = await correct.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"PUT /api/matches/{matchId}/result returned {(int)correct.StatusCode}: {detail}");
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

    private static async Task MaterializeCupPairViaHttpOrThrowAsync(HttpClient client, StageId stageId, string pairKey)
    {
        try
        {
            await PostJsonOkAsync(
                client,
                HostUris.MaterializeFromSlots(stageId),
                new MaterializeCupFromOccupiedSlotsRequest(PairKeys: [pairKey]));
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("Application.MaterializationFailure", StringComparison.Ordinal))
        {
            throw new Xunit.Sdk.XunitException(
                $"HTTP materialize for '{pairKey}' failed with Application.MaterializationFailure: {ex.Message}");
        }
    }

    private static async Task PostJsonOkAsync<T>(HttpClient client, Uri uri, T body)
    {
        using var response = await client.PostAsJsonAsync(uri, body, HostJson.Options);
        if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.NoContent))
        {
            var detail = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"POST {uri} returned {(int)response.StatusCode}: {detail}");
        }
    }

    private sealed record Lot3PeerSeedResult(
        StageId CupStageId,
        StageId PeerStageId,
        Guid P1MatchId,
        Guid StaleT2S1EntryId,
        EntryId?[] T3OccupantsBefore,
        EntryId?[] PeerOccupantsBefore);

    private async Task<Lot3PeerSeedResult> Seed12X6X3TerminalPeerSortiesPlayedInProcessAsync(
        PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var situation = TestCompetition.Create("Cup tree lot3 12x6x3 peer", _clock).WithTeams(24);
        situation.WithStructure(StructureIntent.CupTree(12, 3, thirdPlaceEnabled: false));
        var cup = situation.RequirePrimaryStage();
        cup.ReplaceRegulation(
            cup.Regulation.WithTieFormat(SampleRegulations.KnockoutTieDecidable()),
            _clock);
        var peer = situation.AddBareStage("Peer exit");
        var terminalRound = cup.Rounds.Single(round => round.CupTreeRoundNumber == 3);
        var terminalPairCount = cup.BracketPairs.Count(pair => pair is { RoundNumber: 3, IsThirdPlace: false });
        for (var i = 1; i <= terminalPairCount; i++)
        {
            peer.AddSlot($"S{i}");
        }

        ReplaceStageProgressionRules.Execute(
            cup,
            [
                new ProgressionIntentSpec(
                    IntentId: null,
                    Order: 1,
                    RoundId: terminalRound.Id,
                    Outcome: ProgressionOutcome.Winner,
                    DestinationStageId: peer.Id,
                    DestinationSlotKeys: [.. peer.Slots.Select(slot => slot.SlotKey)])
            ],
            _clock,
            CompetitionInboundFeeds.CompetitionOwning(_clock, cup, peer),
            [cup, peer],
            new Dictionary<StageId, StageDraws>());

        var competition = situation.Competition;
        var entries = competition.Entries.Take(24).ToArray();
        cup.ReplaceManualEntries([.. entries.Select(entry => entry.Id)], _clock);
        for (var i = 0; i < 24; i++)
        {
            cup.ApplyResolvedEntry($"S{i + 1}", entries[i].Id, _clock, ResolutionProvenance.Unverified());
        }

        var competitionStages = new List<Stage> { cup, peer };
        var playedMatches = new List<Match>();
        PrepareStage.Execute(cup, new Dictionary<StageId, StageDraws>(), competitionStages, _clock);
        playedMatches.AddRange(
            MaterializeCupFromOccupiedSlots.Execute(
                competition,
                cup,
                new StageDraws(cup.Id),
                null,
                [],
                _clock,
                competitionStages,
                new Dictionary<StageId, StageStandingPenalties>(),
                planEntireRound: true).CreatedMatches);

        for (var round = 1; round <= 3; round++)
        {
            foreach (var pairKey in cup.BracketPairs
                         .Where(pair => pair.RoundNumber == round && !pair.IsThirdPlace)
                         .Select(pair => pair.PairKey)
                         .OrderBy(key => key, StringComparer.Ordinal))
            {
                var bracketPairKey = cup.FindFixtureByBracketPairKey(pairKey);
                if (bracketPairKey is null)
                {
                    playedMatches.AddRange(
                        MaterializeCupFromOccupiedSlots.Execute(
                            competition,
                            cup,
                            new StageDraws(cup.Id),
                            [pairKey],
                            playedMatches,
                            _clock,
                            competitionStages,
                            new Dictionary<StageId, StageStandingPenalties>()).CreatedMatches);
                    bracketPairKey = cup.FindFixtureByBracketPairKey(pairKey)!;
                }

                var legMatches = playedMatches
                    .Where(match => bracketPairKey.MatchIds.Contains(match.Id))
                    .OrderBy(match => bracketPairKey.Attachments.First(a => a.MatchId.Equals(match.Id)).LegIndex)
                    .ToArray();
                var primary = legMatches[0];
                primary.Start(_clock);
                primary.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
                ApplyProgressionOutcome.Execute(
                    cup,
                    bracketPairKey.Id,
                    legMatches,
                    competitionStages,
                    _clock,
                    playedMatches);
            }
        }

        var peerBefore = peer.Slots.Select(slot => slot.EntryId).ToArray();
        var t3Before = cup.Slots
            .Where(slot => slot.SlotKey.StartsWith("T3-S", StringComparison.Ordinal))
            .Select(slot => slot.EntryId)
            .ToArray();
        var p1Fixture = cup.FindFixtureByBracketPairKey("P1")!;
        var p1Match = playedMatches.Single(match => p1Fixture.MatchIds.Contains(match.Id));
        var staleT2S1 = cup.FindSlot("T2-S1")!.EntryId!.Value.Value;
        foreach (var match in playedMatches)
        {
            situation.TrackMatch(match);
        }

        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return new Lot3PeerSeedResult(cup.Id, peer.Id, p1Match.Id.Value, staleT2S1, t3Before, peerBefore);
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

    private static async Task HostEnsureKnockoutTieDecidableAsync(PlayUpWebApplicationFactory factory, StageId stageId)
    {
        using var scope = factory.Services.CreateScope();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var stage = (await stages.GetByIdForUpdateAsync(stageId))!;
        stage.ReplaceRegulation(
            stage.Regulation.WithTieFormat(SampleRegulations.KnockoutTieDecidable()),
            clock);
        await unitOfWork.SaveChangesAsync();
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
        stage.ReplaceManualEntries([.. entries.Select(entry => entry.Id)], clock);
        for (var i = 0; i < slotCount; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i].Id, clock, ResolutionProvenance.Unverified());
        }

        await unitOfWork.SaveChangesAsync();
    }

    private static class HostUris
    {
        public static Uri Prepare(StageId stageId) =>
            new($"/api/stages/{stageId.Value}/prepare", UriKind.Relative);

        public static Uri Start(StageId stageId) =>
            new($"/api/stages/{stageId.Value}/start", UriKind.Relative);

        public static Uri MaterializeFromSlots(StageId stageId) =>
            new($"/api/stages/{stageId.Value}/matches/materialize-from-slots", UriKind.Relative);

        public static Uri ApplyProgression(StageId stageId, FixtureId fixtureId) =>
            new($"/api/stages/{stageId.Value}/fixtures/{fixtureId.Value}/apply-progression", UriKind.Relative);

        public static Uri CascadePreview(StageId stageId) =>
            new($"/api/stages/{stageId.Value}/resolution/cascade-preview", UriKind.Relative);

        public static Uri CascadeConfirm(StageId stageId) =>
            new($"/api/stages/{stageId.Value}/resolution/cascade-replace", UriKind.Relative);
    }
}
