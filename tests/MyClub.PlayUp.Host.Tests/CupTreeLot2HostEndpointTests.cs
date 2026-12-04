// -----------------------------------------------------------------------
// <copyright file="CupTreeLot2HostEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class CupTreeLot2HostEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 30, 19, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Cup_tree_materialize_apply_progression_then_start_persistAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedCupTreeAsync(factory, StructureIntent.CupTree(4, 2, thirdPlaceEnabled: false), teamCount: 8);
        using var client = factory.CreateClient();

        await HostSeedCupTreeEntriesAsync(factory, stageId, 8);
        await PostOkAsync(client, HostUris.Prepare(stageId));
        await PostJsonOkAsync(client, HostUris.MaterializeFromSlots(stageId), new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));

        FixtureId fixtureId;
        using (var scope = factory.Services.CreateScope())
        {
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var stage = await stages.GetByIdForUpdateAsync(stageId);
            var fixture = stage!.FindFixtureByBracketPairKey("P1")!;
            fixtureId = fixture.Id;
            var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>()
                .ListByStageForUpdateAsync(stageId);
            var match = matches.Single(matchCandidate => fixture.MatchIds.Contains(matchCandidate.Id));
            match.Start(_clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        await PostOkAsync(client, HostUris.ApplyProgression(stageId, fixtureId));

        using (var scope = factory.Services.CreateScope())
        {
            var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId);
            stage!.FindSlot("T2-S1")!.EntryId.Should().NotBeNull();
            stage.FindSlot("S1")!.EntryId.Should().NotBeNull();
        }

        await PostOkAsync(client, HostUris.Start(stageId));

        using (var scope = factory.Services.CreateScope())
        {
            var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId);
            stage!.Status.Should().Be(StageStatus.Running);
        }
    }

    [IntegrationFact]
    public async Task Cup_tree_materialize_round2_after_start_with_only_round1_persistAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedCupTreeAsync(factory, StructureIntent.CupTree(4, 2, thirdPlaceEnabled: false), teamCount: 8);
        using var client = factory.CreateClient();

        await HostSeedCupTreeEntriesAsync(factory, stageId, 8);
        await PostOkAsync(client, HostUris.Prepare(stageId));
        await PostJsonOkAsync(client, HostUris.MaterializeFromSlots(stageId), new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));

        int round1FixtureCount;
        using (var scope = factory.Services.CreateScope())
        {
            var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
            round1FixtureCount = stage.Rounds.Single(round => round.CupTreeRoundNumber == 1).Fixtures.Count;
            stage.Rounds.Single(round => round.CupTreeRoundNumber == 2).Fixtures.Should().BeEmpty();
        }

        await PostOkAsync(client, HostUris.Start(stageId));

        await PostJsonOkAsync(
            client,
            HostUris.MaterializeFromSlots(stageId),
            new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));

        using (var scope = factory.Services.CreateScope())
        {
            var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
            stage.Status.Should().Be(StageStatus.Running);
            stage.Rounds.Single(round => round.CupTreeRoundNumber == 1).Fixtures.Should().HaveCount(round1FixtureCount);
            stage.Rounds.Single(round => round.CupTreeRoundNumber == 2).Fixtures.Should().HaveCount(2);
            stage.BracketPairs.Where(pair => pair.RoundNumber == 2)
                .Should()
                .AllSatisfy(pair => stage.FindFixtureByBracketPairKey(pair.PairKey).Should().NotBeNull());
        }
    }

    [IntegrationFact]
    public async Task Cup_tree_materialize_round2_before_progression_persistAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedCupTreeAsync(factory, StructureIntent.CupTree(4, 2, thirdPlaceEnabled: false), teamCount: 8);
        using var client = factory.CreateClient();

        await HostSeedCupTreeEntriesAsync(factory, stageId, 8);
        await PostOkAsync(client, HostUris.Prepare(stageId));
        await PostJsonOkAsync(client, HostUris.MaterializeFromSlots(stageId), new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));
        await PostJsonOkAsync(
            client,
            HostUris.MaterializeFromSlots(stageId),
            new MaterializeCupFromOccupiedSlotsRequest(PairKeys: ["T2-P1"]));

        FixtureId fixtureId;
        using (var scope = factory.Services.CreateScope())
        {
            var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
            var fixture = stage.FindFixtureByBracketPairKey("P1")!;
            fixtureId = fixture.Id;
            var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().ListByStageForUpdateAsync(stageId);
            var match = matches.Single(m => fixture.MatchIds.Contains(m.Id));
            match.Start(_clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        await PostOkAsync(client, HostUris.ApplyProgression(stageId, fixtureId));

        using (var scope = factory.Services.CreateScope())
        {
            var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
            stage.FindSlot("T2-S1")!.EntryId.Should().NotBeNull();
            var round2Fixture = stage.FindFixtureByBracketPairKey("T2-P1")!;
            var round2Match = (await scope.ServiceProvider.GetRequiredService<IMatchRepository>().ListByStageForUpdateAsync(stageId))
                .Single(m => round2Fixture.MatchIds.Contains(m.Id));
            round2Match.HomeEntryId.Should().NotBeNull();
        }
    }

    [IntegrationFact]
    public async Task Cup_tree_12_6_3_persisted_progression_retains_round1_occupancyAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedCupTreeAsync(factory, StructureIntent.CupTree(12, 3, thirdPlaceEnabled: false), teamCount: 24);
        using var client = factory.CreateClient();

        var entryRoundOccupants = await HostSeedCupTreeEntriesAsync(factory, stageId, 24);
        await PostOkAsync(client, HostUris.Prepare(stageId));
        await PostJsonOkAsync(client, HostUris.MaterializeFromSlots(stageId), new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));

        var matchWinners = new List<(string PairKey, EntryId Winner)>();
        var expectedMatches = 0;
        foreach (var roundNumber in new[] { 1, 2, 3 })
        {
            var pairKeys = await ListBracketPairKeysAsync(factory, stageId, roundNumber);
            expectedMatches += pairKeys.Count;
            foreach (var pairKey in pairKeys)
            {
                matchWinners.Add((pairKey, await PlayAndApplyProgressionViaHttpAsync(factory, client, stageId, pairKey)));
            }
        }

        matchWinners.Should().HaveCount(expectedMatches);
        matchWinners.Select(row => row.PairKey).Should().OnlyHaveUniqueItems();

        using (var scope = factory.Services.CreateScope())
        {
            var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
            for (var index = 1; index <= 24; index++)
            {
                var key = $"S{index}";
                stage.FindSlot(key)!.EntryId.Should().Be(
                    entryRoundOccupants[key],
                    $"entry round slot {key} must stay occupied after T1→T2→T3");
            }

            foreach (var slot in stage.Slots.Where(candidate => candidate.SlotKey.StartsWith("T2-", StringComparison.Ordinal)))
            {
                slot.EntryId.Should().NotBeNull($"{slot.SlotKey} must remain occupied");
            }

            foreach (var slot in stage.Slots.Where(candidate => candidate.SlotKey.StartsWith("T3-", StringComparison.Ordinal)))
            {
                slot.EntryId.Should().NotBeNull($"{slot.SlotKey} must remain occupied");
            }

            stage.BracketPairs.Where(pair => pair.RoundNumber == 3).Should().HaveCount(3);
            var t3WinnerSlots = stage.BracketPairs
                .Where(pair => pair.RoundNumber == 3)
                .Select(pair => stage.FindSlot(pair.SlotAKey)!.EntryId!.Value)
                .ToArray();
            t3WinnerSlots.Should().OnlyHaveUniqueItems();
            t3WinnerSlots.Should().HaveCount(3);
            foreach (var (pairKey, winner) in matchWinners)
            {
                var fixture = stage.FindFixtureByBracketPairKey(pairKey)!;
                var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().ListByStageForUpdateAsync(stageId);
                var match = matches.Single(candidate => fixture.MatchIds.Contains(candidate.Id));
                match.Result.Should().NotBeNull();
                match.HomeEntryId.Should().Be(winner, $"winner for {pairKey} must match finished match");
            }
        }
    }

    [IntegrationFact]
    public async Task Cup_tree_plan_entire_round_1_pf_p1_only_after_semis_httpAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedCupTreeAsync(factory, StructureIntent.CupTree(4, 3, thirdPlaceEnabled: true), teamCount: 8);
        using var client = factory.CreateClient();

        await HostSeedCupTreeEntriesAsync(factory, stageId, 8);
        await PostOkAsync(client, HostUris.Prepare(stageId));
        await PostJsonOkAsync(client, HostUris.MaterializeFromSlots(stageId), new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));

        using (var scope = factory.Services.CreateScope())
        {
            var stage = await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId);
            stage!.FindFixtureByBracketPairKey("PF-P1").Should().BeNull();
        }

        foreach (var pairKey in new[] { "P1", "P2", "P3", "P4" })
        {
            await PlayAndApplyProgressionViaHttpAsync(factory, client, stageId, pairKey);
        }

        foreach (var pairKey in new[] { "T2-P1", "T2-P2" })
        {
            await PostJsonOkAsync(
                client,
                HostUris.MaterializeFromSlots(stageId),
                new MaterializeCupFromOccupiedSlotsRequest(PairKeys: [pairKey]));
            await PlayAndApplyProgressionViaHttpAsync(factory, client, stageId, pairKey);
        }

        await PostJsonOkAsync(
            client,
            HostUris.MaterializeFromSlots(stageId),
            new MaterializeCupFromOccupiedSlotsRequest(PairKeys: ["PF-P1"]));

        using (var scope = factory.Services.CreateScope())
        {
            var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
            stage.FindFixtureByBracketPairKey("PF-P1").Should().NotBeNull();
            var matches = await scope.ServiceProvider.GetRequiredService<IMatchRepository>().ListByStageForUpdateAsync(stageId);
            var fixture = stage.FindFixtureByBracketPairKey("PF-P1")!;
            matches.Should().Contain(match => fixture.MatchIds.Contains(match.Id));
        }
    }

    [IntegrationFact]
    public async Task Cup_tree_4x3_third_place_loser_progression_persistAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SeedCupTreeAsync(factory, StructureIntent.CupTree(4, 3, thirdPlaceEnabled: true), teamCount: 8);
        using var client = factory.CreateClient();

        await HostSeedCupTreeEntriesAsync(factory, stageId, 8);
        await PostOkAsync(client, HostUris.Prepare(stageId));
        await PostJsonOkAsync(client, HostUris.MaterializeFromSlots(stageId), new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));

        foreach (var pairKey in new[] { "P1", "P2", "P3", "P4" })
        {
            await PlayAndApplyProgressionViaHttpAsync(factory, client, stageId, pairKey);
        }

        foreach (var pairKey in new[] { "T2-P1", "T2-P2" })
        {
            await PostJsonOkAsync(
                client,
                HostUris.MaterializeFromSlots(stageId),
                new MaterializeCupFromOccupiedSlotsRequest(PairKeys: [pairKey]));
            await PlayAndApplyProgressionViaHttpAsync(factory, client, stageId, pairKey);
        }

        using (var scope = factory.Services.CreateScope())
        {
            var stage = (await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId))!;
            stage.FindSlot("PF-S1")!.EntryId.Should().NotBeNull();
            stage.FindSlot("PF-S2")!.EntryId.Should().NotBeNull();
        }
    }

    private async Task<EntryId> PlayAndApplyProgressionViaHttpAsync(
        PlayUpWebApplicationFactory factory,
        HttpClient client,
        StageId stageId,
        string pairKey)
    {
        FixtureId fixtureId;
        EntryId winner;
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
            match.Start(_clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
            winner = match.HomeEntryId!.Value;
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        await PostOkAsync(client, HostUris.ApplyProgression(stageId, fixtureId));
        return winner;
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
        var situation = TestCompetition.Create("Cup tree lot2", _clock).WithTeams(teamCount);
        situation.WithStructure(intent);
        var stage = situation.RequirePrimaryStage();
        await HostTestPersist.PersistAsync(scope.ServiceProvider, situation);
        return stage.Id;
    }

    private static async Task<IReadOnlyDictionary<string, EntryId>> HostSeedCupTreeEntriesAsync(
        PlayUpWebApplicationFactory factory,
        StageId stageId,
        int slotCount)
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
        var occupants = new Dictionary<string, EntryId>(slotCount, StringComparer.Ordinal);
        for (var i = 0; i < slotCount; i++)
        {
            var key = $"S{i + 1}";
            stage.ApplyResolvedEntry(key, entries[i].Id, clock);
            occupants[key] = entries[i].Id;
        }

        await unitOfWork.SaveChangesAsync();
        return occupants;
    }

    private static class HostUris
    {
        public static Uri Prepare(StageId stageId) =>
            new($"/stages/{stageId.Value}/prepare", UriKind.Relative);

        public static Uri MaterializeFromSlots(StageId stageId) =>
            new($"/stages/{stageId.Value}/matches/materialize-from-slots", UriKind.Relative);

        public static Uri Start(StageId stageId) =>
            new($"/stages/{stageId.Value}/start", UriKind.Relative);

        public static Uri ApplyProgression(StageId stageId, FixtureId fixtureId) =>
            new($"/stages/{stageId.Value}/fixtures/{fixtureId.Value}/apply-progression", UriKind.Relative);
    }
}
