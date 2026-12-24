// -----------------------------------------------------------------------
// <copyright file="CupEntryRoundSlotMatchSyncIntegrationFactsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

[Collection("DevelopmentPostgres")]
[Trait("Category", "Integration")]
public sealed class CupEntryRoundSlotMatchSyncIntegrationFactsTests(DevelopmentPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 6, 15, 0, 0, TimeSpan.Zero));

    private static string[] DeferredPairSlots(Stage stage, Match match)
    {
        foreach (var round in stage.Rounds)
        {
            foreach (var fixture in round.Fixtures)
            {
                if (fixture.Attachments.Any(attachment => attachment.MatchId.Equals(match.Id)))
                {
                    return [fixture.SlotAKey!, fixture.SlotBKey!];
                }
            }
        }

        throw new InvalidOperationException($"No fixture found for match '{match.Id}'.");
    }

    [Fact]
    public async Task Persisted_assign_and_clear_sync_deferred_match_participantsAsync()
    {
        var seed = await PersistPartialCupAsync();

        using (var scope = fixture.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            var unitOfWork = services.GetRequiredService<IUnitOfWork>();
            unitOfWork.ClearTrackedChanges();
            var stages = services.GetRequiredService<IStageRepository>();
            var stageDrawsRepository = services.GetRequiredService<IStageDrawsRepository>();
            var matches = services.GetRequiredService<IMatchRepository>();
            var stage = (await stages.GetByIdForUpdateAsync(seed.StageId))!;
            var stageMatches = await matches.ListByStageForUpdateAsync(seed.StageId);
            var draws = await stageDrawsRepository.FindDrawsForUpdateAsync(seed.StageId) ?? new StageDraws(seed.StageId);

            foreach (var placement in seed.Placements)
            {
                AssignEntryToSlot.Execute(
                    stage,
                    draws,
                    placement.SlotKey,
                    placement.EntryId,
                    null,
                    CompetitionInboundFeeds.CompetitionOwning(_clock, stage),
                    [stage],
                    _clock,
                    stageMatches);
            }

            await unitOfWork.SaveChangesAsync();
        }

        var afterAssign = await ReloadMatchAsync(seed.DeferredMatchId);
        afterAssign.ParticipantsResolved.Should().BeTrue();

        using (var scope = fixture.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            var unitOfWork = services.GetRequiredService<IUnitOfWork>();
            unitOfWork.ClearTrackedChanges();
            var stages = services.GetRequiredService<IStageRepository>();
            var stageDrawsRepository = services.GetRequiredService<IStageDrawsRepository>();
            var matches = services.GetRequiredService<IMatchRepository>();
            var stage = (await stages.GetByIdForUpdateAsync(seed.StageId))!;
            var stageMatches = await matches.ListByStageForUpdateAsync(seed.StageId);
            var draws = await stageDrawsRepository.FindDrawsForUpdateAsync(seed.StageId) ?? new StageDraws(seed.StageId);
            var first = seed.Placements[0];

            ClearSlotAssignment.Execute(stage, draws, first.SlotKey, first.EntryId, _clock, stageMatches)
                .Should().BeTrue();
            await unitOfWork.SaveChangesAsync();
        }

        var afterClear = await ReloadMatchAsync(seed.DeferredMatchId);
        afterClear.ParticipantsResolved.Should().BeFalse();
        afterClear.HomeEntryId.Should().BeNull();
        afterClear.AwayEntryId.Should().NotBeNull();
    }

    private async Task<Match> ReloadMatchAsync(MatchId matchId)
    {
        using var scope = fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<IUnitOfWork>().ClearTrackedChanges();
        var matches = services.GetRequiredService<IMatchRepository>();
        return (await matches.GetByIdForUpdateAsync(matchId))!;
    }

    private async Task<Seed> PersistPartialCupAsync()
    {
        using var scope = fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var situation = TestCompetition.Create("Cup-dev-sync", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Cup(8));
        var competition = situation.Competition;
        var stage = situation.RequirePrimaryStage();
        var entries = competition.Entries.Select(entry => entry.Id).ToArray();
        ReplaceStageManualEntries.Execute(stage, new StageDraws(stage.Id), competition, entries, _clock, [stage]);
        var firstPair = stage.BracketPairs[0];
        stage.ApplyResolvedEntry(firstPair.SlotAKey, entries[0], _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry(firstPair.SlotBKey, entries[1], _clock, ResolutionProvenance.Unverified());
        situation.PreparePrimaryStage();

        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            new StageDraws(stage.Id),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        var deferred = materialized.CreatedMatches.First(match => !match.ParticipantsResolved);
        var deferredSlots = DeferredPairSlots(stage, deferred);
        var occupied = stage.Slots
            .Where(slot => slot.EntryId is not null)
            .Select(slot => slot.EntryId!.Value)
            .ToHashSet();
        var vacantEntries = entries.Where(id => !occupied.Contains(id)).Take(2).ToArray();
        var placements = deferredSlots
            .Select((slotKey, index) => new Placement(slotKey, vacantEntries[index]))
            .ToArray();

        var competitions = services.GetRequiredService<ICompetitionRepository>();
        var stages = services.GetRequiredService<IStageRepository>();
        var matches = services.GetRequiredService<IMatchRepository>();
        var unitOfWork = services.GetRequiredService<IUnitOfWork>();
        competitions.Add(competition);
        stages.Add(stage);
        foreach (var match in materialized.CreatedMatches)
        {
            matches.Add(match);
        }

        await unitOfWork.SaveChangesAsync();
        return new Seed(stage.Id, deferred.Id, placements);
    }

    private sealed record Placement(string SlotKey, EntryId EntryId);

    private sealed record Seed(StageId StageId, MatchId DeferredMatchId, Placement[] Placements);
}
