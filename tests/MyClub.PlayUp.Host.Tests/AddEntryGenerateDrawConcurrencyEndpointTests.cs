// -----------------------------------------------------------------------
// <copyright file="AddEntryGenerateDrawConcurrencyEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// A10-REST-6 — AddEntry versus GenerateDraw under competition lock.
/// </summary>
[Collection("host-postgres-1")]
[Trait("Category", "Integration")]
public sealed class AddEntryGenerateDrawConcurrencyEndpointTests(HostPostgresFixture fixture)
{
    private const int StressIterationCount = 50;
    private const string ExtraEntryDisplayName = "REST-6 Extra";

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 23, 18, 30, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task AddEntry_then_generate_imposes_lock_order_and_outcomes_over_many_iterationsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        for (var index = 0; index < StressIterationCount; index++)
        {
            var seed = await SeedDraftDrawReadyToGenerateAsync(factory);
            var (addResponse, generateResponse) =
                await CompetitionOrderedWriterConcurrencySupport.RunOrderedCompetitionWritersAsync(
                    fixture.ConnectionString,
                    seed.CompetitionId,
                    () => client.PostAsJsonAsync(
                        AddEntryUri(seed.CompetitionId),
                        new AddEntryRequest(ExtraEntryDisplayName),
                        HostJson.Options),
                    () => client.PostAsync(GenerateUri(seed.StageId, seed.DrawId), null));

            using (addResponse)
            using (generateResponse)
            {
                CompetitionOrderedWriterConcurrencySupport.AssertNoUnhandledPostgresContention(addResponse);
                CompetitionOrderedWriterConcurrencySupport.AssertNoUnhandledPostgresContention(generateResponse);

                addResponse.StatusCode.Should().Be(HttpStatusCode.OK);
                var view = await addResponse.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
                view!.Participants.Entries.Should().Contain(entry => entry.DisplayName == ExtraEntryDisplayName);

                generateResponse.StatusCode.Should().Be(HttpStatusCode.OK);

                using var scope = factory.Services.CreateScope();
                await scope.ServiceProvider
                    .GetRequiredService<IStageRepository>()
                    .GetByIdForUpdateAsync(seed.StageId);
                var stageDraws = await factory.LoadDrawsAsync(seed.StageId);
                var draw = stageDraws.GetDraw(seed.DrawId);
                draw.Resolution.State.Should().Be(DrawResolutionState.Resolved);
                draw.Resolution.SlotResults.Select(placement => placement.EntryId)
                    .Should()
                    .BeEquivalentTo([seed.SeedEntryA, seed.SeedEntryB]);
            }
        }
    }

    [IntegrationFact]
    public async Task Generate_then_addEntry_imposes_lock_order_and_outcomes_over_many_iterationsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        for (var index = 0; index < StressIterationCount; index++)
        {
            var seed = await SeedDraftDrawReadyToGenerateAsync(factory);
            var (generateResponse, addResponse) =
                await CompetitionOrderedWriterConcurrencySupport.RunOrderedCompetitionWritersAsync(
                    fixture.ConnectionString,
                    seed.CompetitionId,
                    () => client.PostAsync(GenerateUri(seed.StageId, seed.DrawId), null),
                    () => client.PostAsJsonAsync(
                        AddEntryUri(seed.CompetitionId),
                        new AddEntryRequest(ExtraEntryDisplayName),
                        HostJson.Options));

            using (generateResponse)
            using (addResponse)
            {
                CompetitionOrderedWriterConcurrencySupport.AssertNoUnhandledPostgresContention(generateResponse);
                CompetitionOrderedWriterConcurrencySupport.AssertNoUnhandledPostgresContention(addResponse);

                generateResponse.StatusCode.Should().Be(HttpStatusCode.OK);
                addResponse.StatusCode.Should().Be(HttpStatusCode.OK);

                var view = await addResponse.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
                view!.Participants.Entries.Should().Contain(entry => entry.DisplayName == ExtraEntryDisplayName);

                using var scope = factory.Services.CreateScope();
                await scope.ServiceProvider
                    .GetRequiredService<IStageRepository>()
                    .GetByIdForUpdateAsync(seed.StageId);
                var stageDraws = await factory.LoadDrawsAsync(seed.StageId);
                var draw = stageDraws.GetDraw(seed.DrawId);
                draw.Resolution.State.Should().Be(DrawResolutionState.Resolved);
                draw.Resolution.SlotResults.Select(placement => placement.EntryId)
                    .Should()
                    .BeEquivalentTo([seed.SeedEntryA, seed.SeedEntryB]);
            }
        }
    }

    private async Task<AddEntryGenerateSeed> SeedDraftDrawReadyToGenerateAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var stageDrawsRepository = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(
            new CompetitionName("REST-6 add-generate"),
            SampleRegulations.Standard(),
            _clock);
        competitions.Add(competition);

        var entryA = EntryId.New();
        var entryB = EntryId.New();
        competition.AddEntry(TeamId.New(), "Seed A", entryA, _clock);
        competition.AddEntry(TeamId.New(), "Seed B", entryB, _clock);

        var stage = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        stage.AddSlot("A");
        stage.AddSlot("B");
        stage.ReplaceManualEntries([entryA, entryB], _clock);
        var draws = new StageDraws(stage.Id);
        var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
        StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, DrawInputs.ForSlot([entryA, entryB]));

        competition.AddStage(stage.Id, _clock);
        stages.Add(stage);
        stageDrawsRepository.AddDraws(draws);
        await unitOfWork.SaveChangesAsync();

        return new AddEntryGenerateSeed(competition.Id, stage.Id, draw.Id, entryA, entryB);
    }

    private static Uri AddEntryUri(CompetitionId competitionId) =>
        new($"/api/competitions/{competitionId.Value}/entries", UriKind.Relative);

    private static Uri GenerateUri(StageId stageId, DrawId drawId) =>
        new($"/api/stages/{stageId.Value}/draws/{drawId.Value}/generate", UriKind.Relative);

    private sealed record AddEntryGenerateSeed(
        CompetitionId CompetitionId,
        StageId StageId,
        DrawId DrawId,
        EntryId SeedEntryA,
        EntryId SeedEntryB);
}
