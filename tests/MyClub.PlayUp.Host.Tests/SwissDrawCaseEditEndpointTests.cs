// -----------------------------------------------------------------------
// <copyright file="SwissDrawCaseEditEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class SwissDrawCaseEditEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 5, 10, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Swiss_case_assign_clear_sequence_persists_through_overview_readsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (stageId, initialDrawId, _, entryIds) =
            await SwissHostTestSeed.SeedReadySwissWithDraftRandomDrawAsync(factory, _clock, seed: 100);
        using var client = factory.CreateClient();

        var before = await LoadActiveDraftSwissDrawAsync(client, stageId.Value);
        before.DrawId.Should().Be(initialDrawId);
        var firstCase = "M1-H";
        var secondCase = "M1-A";
        var firstExpected = before.Cases[firstCase];
        var replacement = PickEntryForCase(entryIds, before.Cases, firstCase);

        using (var put = await client.PutAsJsonAsync(
                   $"/stages/{stageId.Value}/draws/{before.DrawId}/swiss-cases/{firstCase}",
                   new AssignSwissDrawCaseRequest(replacement, firstExpected),
                   HostJson.Options))
        {
            put.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        var afterFirst = await LoadActiveDraftSwissDrawAsync(client, stageId.Value);
        afterFirst.Cases[firstCase].Should().Be(replacement);

        var secondExpected = afterFirst.Cases[secondCase];
        var secondReplacement = PickEntryForCase(entryIds, afterFirst.Cases, secondCase);

        using (var put = await client.PutAsJsonAsync(
                   $"/stages/{stageId.Value}/draws/{afterFirst.DrawId}/swiss-cases/{secondCase}",
                   new AssignSwissDrawCaseRequest(secondReplacement, secondExpected),
                   HostJson.Options))
        {
            put.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        var afterSecond = await LoadActiveDraftSwissDrawAsync(client, stageId.Value);
        afterSecond.Cases[secondCase].Should().Be(secondReplacement);

        using (var delete = await client.DeleteAsync(
                   $"/stages/{stageId.Value}/draws/{afterSecond.DrawId}/swiss-cases/{secondCase}?expectedEntryId={secondReplacement}"))
        {
            delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        var afterClear = await LoadActiveDraftSwissDrawAsync(client, stageId.Value);
        afterClear.Cases[secondCase].Should().BeNull();
        afterClear.Cases[firstCase].Should().Be(replacement);
    }

    [IntegrationFact]
    public async Task Random_draft_manual_fork_preserves_other_casesAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (stageId, initialDrawId, _, entryIds) =
            await SwissHostTestSeed.SeedReadySwissWithDraftRandomDrawAsync(factory, _clock, seed: 101);
        using var client = factory.CreateClient();

        var before = await LoadActiveDraftSwissDrawAsync(client, stageId.Value);
        var targetCase = "M2-A";
        var expected = before.Cases[targetCase];
        var entry = PickEntryForCase(entryIds, before.Cases, targetCase);

        using var put = await client.PutAsJsonAsync(
            $"/stages/{stageId.Value}/draws/{before.DrawId}/swiss-cases/{targetCase}",
            new AssignSwissDrawCaseRequest(entry, expected),
            HostJson.Options);
        put.EnsureSuccessStatusCode();

        var after = await LoadActiveDraftSwissDrawAsync(client, stageId.Value);
        after.DrawId.Should().NotBe(initialDrawId);
        foreach (var (caseKey, occupant) in before.Cases)
        {
            if (string.Equals(caseKey, targetCase, StringComparison.OrdinalIgnoreCase))
            {
                after.Cases[caseKey].Should().Be(entry);
                continue;
            }

            after.Cases[caseKey].Should().Be(occupant);
        }
    }

    [IntegrationFact]
    public async Task Stale_expected_occupant_on_assign_returns_409Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (stageId, drawId, _, entryIds) =
            await SwissHostTestSeed.SeedReadySwissWithDraftRandomDrawAsync(factory, _clock, seed: 102);
        using var client = factory.CreateClient();

        using var response = await client.PutAsJsonAsync(
            $"/stages/{stageId.Value}/draws/{drawId}/swiss-cases/M1-H",
            new AssignSwissDrawCaseRequest(entryIds[0], ExpectedEntryId: Guid.NewGuid()),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem!.Extensions["code"]!.ToString().Should().Be(ApplicationErrorCodes.SlotAssignmentStale);
    }

    [IntegrationFact]
    public async Task Clear_random_draft_forks_manual_line_and_clears_caseAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (stageId, initialDrawId, _, _) =
            await SwissHostTestSeed.SeedReadySwissWithDraftRandomDrawAsync(factory, _clock, seed: 103);
        using var client = factory.CreateClient();

        var before = await LoadActiveDraftSwissDrawAsync(client, stageId.Value);
        var targetCase = before.Cases.First(pair => pair.Value is not null).Key;
        var expected = before.Cases[targetCase];

        using var delete = await client.DeleteAsync(
            $"/stages/{stageId.Value}/draws/{initialDrawId}/swiss-cases/{targetCase}?expectedEntryId={expected}");
        delete.EnsureSuccessStatusCode();

        var after = await LoadActiveDraftSwissDrawAsync(client, stageId.Value);
        after.DrawId.Should().NotBe(initialDrawId);
        after.Cases[targetCase].Should().BeNull();
        foreach (var (caseKey, occupant) in before.Cases)
        {
            if (string.Equals(caseKey, targetCase, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            after.Cases[caseKey].Should().Be(occupant);
        }
    }

    [IntegrationFact]
    public async Task Unknown_case_key_returns_409_without_persistingAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var (stageId, drawId, _, entryIds) =
            await SwissHostTestSeed.SeedReadySwissWithDraftRandomDrawAsync(factory, _clock, seed: 104);
        using var client = factory.CreateClient();

        var snapshot = await LoadActiveDraftSwissDrawAsync(client, stageId.Value);
        using var response = await client.PutAsJsonAsync(
            $"/stages/{stageId.Value}/draws/{drawId}/swiss-cases/M99-H",
            new AssignSwissDrawCaseRequest(entryIds[0], ExpectedEntryId: null),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        problem!.Extensions["code"]!.ToString().Should().Be(StageErrorCodes.SwissDrawCaseKeyUnknown);

        var after = await LoadActiveDraftSwissDrawAsync(client, stageId.Value);
        after.DrawId.Should().Be(snapshot.DrawId);
        after.Cases.Should().Equal(snapshot.Cases);
    }

    [IntegrationFact]
    public async Task Consumed_swiss_draw_not_obsolete_on_overview_after_withdrawAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var stageId = await SwissHostTestSeed.SeedRunningSwissWithPublishedDrawAsync(factory, _clock);
        using var client = factory.CreateClient();
        var generate = await client.PostAsync($"/stages/{stageId.Value}/swiss/generate-next-round", content: null);
        generate.EnsureSuccessStatusCode();

        var overview = await client.GetFromJsonAsync<StageOverviewDto>(
            $"/stages/{stageId.Value}",
            HostJson.Options);
        overview.Should().NotBeNull();
        var withdrawn = overview!.Draws
            .SelectMany(draw => draw.SwissCasePlacements ?? [])
            .Select(placement => placement.EntryId)
            .First(id => id is not null)!
            .Value;

        using var withdraw = await client.PostAsync(
            $"/competitions/{overview.CompetitionId}/entries/{withdrawn}/withdraw",
            content: null);
        withdraw.EnsureSuccessStatusCode();

        var refreshed = await client.GetFromJsonAsync<StageOverviewDto>(
            $"/stages/{stageId.Value}",
            HostJson.Options);
        var published = refreshed!.Draws.Single(draw =>
            draw is { Kind: DrawResolutionKind.Swiss, Status: DrawStatus.Published });
        published.IsObsoleteForConsumption.Should().BeFalse();
    }

    private static async Task<(Guid DrawId, Dictionary<string, Guid?> Cases)> LoadActiveDraftSwissDrawAsync(
        HttpClient client,
        Guid stageId)
    {
        var overview = await client.GetFromJsonAsync<StageOverviewDto>(
            $"/stages/{stageId}",
            HostJson.Options);
        overview.Should().NotBeNull();
        var draw = overview!.Draws.Single(candidate =>
            candidate is { Kind: DrawResolutionKind.Swiss, Status: DrawStatus.Draft });
        var cases = (draw.SwissCasePlacements ?? [])
            .ToDictionary(
                placement => placement.CaseKey,
                placement => placement.EntryId,
                StringComparer.OrdinalIgnoreCase);
        return (draw.Id, cases);
    }

    private static Guid PickEntryForCase(
        Guid[] entryIds,
        Dictionary<string, Guid?> cases,
        string caseKey)
    {
        var usedElsewhere = cases
            .Where(pair => !string.Equals(pair.Key, caseKey, StringComparison.OrdinalIgnoreCase))
            .Select(pair => pair.Value)
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .ToHashSet();
        return entryIds.First(id => !usedElsewhere.Contains(id));
    }
}
