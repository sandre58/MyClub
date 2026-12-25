// -----------------------------------------------------------------------
// <copyright file="CupSlotPlacementGOps3B1EndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-1")]
[Trait("Category", "Integration")]
public sealed class CupSlotPlacementGOps3B1EndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 16, 16, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Delete_assignment_when_slot_draw_applied_returns_409_AppliedDrawSlotPlacementProtectedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedCupWithAppliedSlotDrawAsync(factory);
        using var client = factory.CreateClient();

        using var response = await client.DeleteAsync(
            AssignmentUri(seed.StageId, seed.ProtectedSlot, seed.ProtectedEntry));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.AppliedDrawSlotPlacementProtected);
    }

    [IntegrationFact]
    public async Task Put_assignment_when_slot_draw_applied_changes_protected_entry_returns_409Async()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seed = await SeedCupWithAppliedSlotDrawAsync(factory);
        using var client = factory.CreateClient();

        using var response = await client.PutAsJsonAsync(
            AssignmentUri(seed.StageId, seed.ProtectedSlot),
            new AssignEntryToSlotRequest(seed.OtherEntry.Value, seed.ProtectedEntry.Value),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem!).Should().Be(ApplicationErrorCodes.AppliedDrawSlotPlacementProtected);
    }

    private static Uri AssignmentUri(StageId stageId, string slotKey, EntryId? expectedEntryId = null)
    {
        var path = $"/api/stages/{stageId.Value}/slots/{Uri.EscapeDataString(slotKey)}/assignment";
        if (expectedEntryId is { } expected)
        {
            path += $"?expectedEntryId={expected.Value}";
        }

        return new Uri(path, UriKind.Relative);
    }

    private static string? GetCode(ProblemDetails problem) =>
        !problem.Extensions.TryGetValue("code", out var raw) || raw is null
            ? null
            : raw switch
            {
                string text => text,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
                _ => raw.ToString()
            };

    private async Task<CupB1Seed> SeedCupWithAppliedSlotDrawAsync(PlayUpWebApplicationFactory factory)
    {
        var competition = CreateCompetition.Execute("G-OPS3-B1-host", _clock);
        for (var i = 0; i < 4; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(4), _clock, [], new Dictionary<StageId, StageDraws>()).Stage;
        var entryIds = competition.Entries.Select(e => e.Id).ToArray();
        stage.ReplaceManualEntries(entryIds, _clock);
        var draws = new StageDraws(stage.Id);
        ReplaceStageDrawRules.Execute(stage, draws, competition, new DrawRules(DrawMode.Random), _clock);

        var draw = CreateDraw.Execute(stage, draws, DrawResolutionKind.Slot, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            draws,
            draw.Id,
            DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Slot),
            [stage]);
        var slotTargets = stage.Slots.Select(slot => slot.SlotKey).ToArray();
        GenerateDrawResolution.Execute(stage, draws, draw.Id, _clock, [stage], slotTargets)
            .IsResolved.Should().BeTrue();
        PublishDraw.Execute(stage, draws, draw.Id, _clock);
        ApplyDraw.Execute(stage, draws, draw.Id, _clock);
        DrawAppliedState.IsApplied(draw, stage).Should().BeTrue();

        var protectedSlot = draw.Resolution.SlotResults[0].SlotKey;
        var protectedEntry = draw.Resolution.SlotResults[0].EntryId;
        var otherEntry = entryIds.First(id => !id.Equals(protectedEntry));

        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

        var stageDrawsRepository = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();
        scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        competitions.Add(competition);
        stages.Add(stage);
        stageDrawsRepository.AddDraws(draws);
        await unitOfWork.SaveChangesAsync();

        return new CupB1Seed(stage.Id, protectedSlot, protectedEntry, otherEntry);
    }

    private sealed record CupB1Seed(
        StageId StageId,
        string ProtectedSlot,
        EntryId ProtectedEntry,
        EntryId OtherEntry);
}
