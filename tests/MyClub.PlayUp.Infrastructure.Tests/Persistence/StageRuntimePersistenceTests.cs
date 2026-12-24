// -----------------------------------------------------------------------
// <copyright file="StageRuntimePersistenceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence.Repositories;
using MyClub.PlayUp.Infrastructure.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

public sealed class StageRuntimePersistenceTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 14, 17, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Draw_publish_preserves_non_default_status_inputs_and_resolutionAsync()
    {
        var databaseName = Guid.NewGuid().ToString();
        var entryA = EntryId.New();
        var entryB = EntryId.New();
        StageId stageId;
        DrawId drawId;
        var inputs = DrawInputs.ForSlot(
            [entryA, entryB],
            new SeedMap(new Dictionary<EntryId, int> { [entryA] = 1 }),
            fixedPlacements: [new SlotDrawPlacement(entryA, "W1")]);
        var resolution = DrawResolution.ResolvedSlots(
        [
            new SlotDrawPlacement(entryA, "W1"),
            new SlotDrawPlacement(entryB, "W2")
        ]);

        await using (var context = PlayUpInMemory.CreateContext(databaseName))
        {
            var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
            stage.AddSlot("W1");
            stage.AddSlot("W2");
            var draws = new StageDraws(stage.Id);
            var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
            StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, inputs);
            StageDrawService.RecordDrawResolution(stage, draws, draw.Id, resolution, _clock);
            StageDrawService.PublishDraw(stage, draws, draw.Id, _clock);
            stageId = stage.Id;
            drawId = draw.Id;
            new StageRepository(context).Add(stage);
            new StageDrawsRepository(context).AddDraws(draws);
            await ((IUnitOfWork)context).SaveChangesAsync();
        }

        await using (var context = PlayUpInMemory.CreateContext(databaseName))
        {
            var loaded = await new StageRepository(context).GetByIdForUpdateAsync(stageId);
            loaded.Should().NotBeNull();
            var loadedStageDraws = await new StageDrawsRepository(context).FindDrawsForUpdateAsync(stageId);
            loadedStageDraws.Should().NotBeNull();
            var draw = loadedStageDraws.Draws.Should().ContainSingle(candidate => candidate.Id == drawId).Subject;
            draw.Status.Should().Be(DrawStatus.Published);
            draw.Status.Should().NotBe(DrawStatus.Draft);
            draw.Kind.Should().Be(DrawResolutionKind.Slot);
            draw.Inputs!.Entries.Should().Equal(entryA, entryB);
            draw.Inputs.FixedSlots.Should().Equal(new SlotDrawPlacement(entryA, "W1"));
            draw.Resolution.State.Should().Be(DrawResolutionState.Resolved);
            draw.Resolution.SlotResults.Should().Equal(
                new SlotDrawPlacement(entryA, "W1"),
                new SlotDrawPlacement(entryB, "W2"));
        }
    }

    [Fact]
    public async Task Draw_no_solution_and_cancel_round_tripAsync()
    {
        var databaseName = Guid.NewGuid().ToString();
        StageId stageId;
        DrawId noSolutionId;
        DrawId cancelledId;

        await using (var context = PlayUpInMemory.CreateContext(databaseName))
        {
            var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
            var entry = EntryId.New();
            var draws = new StageDraws(stage.Id);
            var noSolution = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
            StageDrawService.ConfigureDrawInputs(stage, draws, noSolution.Id, DrawInputs.ForSlot([entry]));
            StageDrawService.MarkDrawNoSolution(stage, draws, noSolution.Id, _clock);
            StageDrawService.CancelDraw(stage, draws, noSolution.Id, _clock);

            var cancelled = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Group, _clock);
            StageDrawService.CancelDraw(stage, draws, cancelled.Id, _clock);

            stageId = stage.Id;
            noSolutionId = noSolution.Id;
            cancelledId = cancelled.Id;
            new StageRepository(context).Add(stage);
            new StageDrawsRepository(context).AddDraws(draws);
            await ((IUnitOfWork)context).SaveChangesAsync();
        }

        await using (var context = PlayUpInMemory.CreateContext(databaseName))
        {
            var loaded = await new StageRepository(context).GetByIdForUpdateAsync(stageId);
            loaded.Should().NotBeNull();
            var loadedStageDraws = await new StageDrawsRepository(context).FindDrawsForUpdateAsync(stageId);
            loadedStageDraws.Should().NotBeNull();
            loadedStageDraws.Draws.Single(draw => draw.Id == noSolutionId).Resolution.State.Should().Be(DrawResolutionState.NoSolution);
            loadedStageDraws.Draws.Single(draw => draw.Id == cancelledId).Status.Should().Be(DrawStatus.Cancelled);
        }
    }

    [Fact]
    public async Task Penalty_add_and_remove_round_tripAsync()
    {
        var databaseName = Guid.NewGuid().ToString();
        var entryId = EntryId.New();
        StageId stageId;
        PenaltyId keptId;

        await using (var context = PlayUpInMemory.CreateContext(databaseName))
        {
            var stage = Stage.Create(CompetitionId.New(), new StageName("League"), SampleRegulations.Standard(), _clock);
            var penalties = new StageStandingPenalties(stage.Id);
            var kept = penalties.AddPenalty(stage.Capabilities, entryId, 3, _clock, "Fair play");
            var removed = penalties.AddPenalty(stage.Capabilities, EntryId.New(), 1, _clock);
            penalties.RemovePenalty(stage.Capabilities, removed.Id, _clock);
            stageId = stage.Id;
            keptId = kept.Id;
            new StageRepository(context).Add(stage);
            new StageStandingPenaltiesRepository(context).AddStandingPenalties(penalties);
            await ((IUnitOfWork)context).SaveChangesAsync();
        }

        await using (var context = PlayUpInMemory.CreateContext(databaseName))
        {
            var loaded = await new StageRepository(context).GetByIdForUpdateAsync(stageId);
            loaded.Should().NotBeNull();
            var loadedPenalties = await new StageStandingPenaltiesRepository(context).FindStandingPenaltiesForUpdateAsync(stageId);
            loadedPenalties.Should().NotBeNull();
            var penalty = loadedPenalties.Penalties.Should().ContainSingle().Subject;
            penalty.Id.Should().Be(keptId);
            penalty.EntryId.Should().Be(entryId);
            penalty.PointsDeducted.Should().Be(3);
            penalty.Reason.Should().Be("Fair play");
        }
    }

    [Fact]
    public async Task Draw_domain_mutations_mark_status_inputs_and_resolution_modifiedAsync()
    {
        var databaseName = Guid.NewGuid().ToString();
        StageId stageId;
        DrawId drawId;
        var entryA = EntryId.New();
        var entryB = EntryId.New();
        var inputs = DrawInputs.ForSlot(
            [entryA, entryB],
            fixedPlacements: [new SlotDrawPlacement(entryA, "W1")]);
        var resolution = DrawResolution.ResolvedSlots(
        [
            new SlotDrawPlacement(entryA, "W1"),
            new SlotDrawPlacement(entryB, "W2")
        ]);

        await using (var context = PlayUpInMemory.CreateContext(databaseName))
        {
            var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
            stage.AddSlot("W1");
            stage.AddSlot("W2");
            var stageDraws = new StageDraws(stage.Id);
            var draw = StageDrawService.CreateDraw(stage, stageDraws, DrawResolutionKind.Slot, _clock);
            stageId = stage.Id;
            drawId = draw.Id;
            new StageRepository(context).Add(stage);
            new StageDrawsRepository(context).AddDraws(stageDraws);
            await ((IUnitOfWork)context).SaveChangesAsync();
        }

        await using (var context = PlayUpInMemory.CreateContext(databaseName))
        {
            var loaded = await new StageRepository(context).GetByIdForUpdateAsync(stageId);
            loaded.Should().NotBeNull();
            var loadedDraws = await new StageDrawsRepository(context).FindDrawsForUpdateAsync(stageId);
            loadedDraws.Should().NotBeNull();
            StageDrawService.ConfigureDrawInputs(loaded, loadedDraws, drawId, inputs);
            StageDrawService.RecordDrawResolution(loaded, loadedDraws, drawId, resolution, _clock);
            StageDrawService.PublishDraw(loaded, loadedDraws, drawId, _clock);

            var drawEntry = context.Entry(loadedDraws.Draws.Single(candidate => candidate.Id == drawId));
            drawEntry.Property(draw => draw.Status).IsModified.Should().BeTrue();
            drawEntry.Property(draw => draw.Inputs).IsModified.Should().BeTrue();
            drawEntry.Property(draw => draw.Resolution).IsModified.Should().BeTrue();

            await ((IUnitOfWork)context).SaveChangesAsync();
        }

        await using (var context = PlayUpInMemory.CreateContext(databaseName))
        {
            var reloaded = await new StageRepository(context).GetByIdForUpdateAsync(stageId);
            reloaded.Should().NotBeNull();
            var reloadedStageDraws = await new StageDrawsRepository(context).FindDrawsForUpdateAsync(stageId);
            reloadedStageDraws.Should().NotBeNull();
            var draw = reloadedStageDraws.Draws.Single(candidate => candidate.Id == drawId);
            draw.Status.Should().Be(DrawStatus.Published);
            draw.Inputs!.Entries.Should().Equal(entryA, entryB);
            draw.Resolution.SlotResults.Should().Equal(
                new SlotDrawPlacement(entryA, "W1"),
                new SlotDrawPlacement(entryB, "W2"));
        }
    }

    [Fact]
    public async Task MatchPlacement_apply_round_tripsAsync()
    {
        var databaseName = Guid.NewGuid().ToString();
        var matchId = MatchId.New();
        var resourceId = ResourceId.New();
        var start = new DateTimeOffset(2026, 9, 1, 18, 0, 0, TimeSpan.Zero);
        StageId stageId;

        await using (var context = PlayUpInMemory.CreateContext(databaseName))
        {
            var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
            var round = stage.AddRound("Final", _clock);
            var fixture = stage.AddFixture(round.Id, _clock);
            stage.AttachMatch(fixture.Id, matchId, legIndex: 1, _clock);
            var schedule = new StageSchedule(stage.Id);
            schedule.ApplyMatchPlacements(
                [new MatchPlacement(matchId, start, resourceId)],
                [matchId],
                stage.AttachedMatchIds);
            stageId = stage.Id;
            new StageRepository(context).Add(stage);
            new StageScheduleRepository(context).AddSchedule(schedule);
            await ((IUnitOfWork)context).SaveChangesAsync();
        }

        await using (var context = PlayUpInMemory.CreateContext(databaseName))
        {
            var loaded = await new StageRepository(context).GetByIdForUpdateAsync(stageId);
            loaded.Should().NotBeNull();
            var loadedSchedule = await new StageScheduleRepository(context).FindScheduleForUpdateAsync(stageId);
            loadedSchedule.Should().NotBeNull();
            loadedSchedule.Placements.Should().ContainSingle()
                .Which.Should().Be(new MatchPlacement(matchId, start, resourceId));
        }
    }
}
