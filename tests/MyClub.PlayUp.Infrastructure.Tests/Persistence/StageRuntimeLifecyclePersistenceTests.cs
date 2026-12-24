// -----------------------------------------------------------------------
// <copyright file="StageRuntimeLifecyclePersistenceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.Tests.Common;
using Npgsql;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

[Collection("postgres")]
[Trait("Category", "Integration")]
public sealed class StageRuntimeLifecyclePersistenceTests(PostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 14, 18, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Draw_published_inputs_and_resolution_round_trip_on_postgresAsync()
    {
        StageId stageId;
        DrawId drawId;
        var entryA = EntryId.New();
        var entryB = EntryId.New();
        var inputs = DrawInputs.ForSlot(
            [entryA, entryB],
            new SeedMap(new Dictionary<EntryId, int> { [entryA] = 1, [entryB] = 2 }),
            new PotMembership(new Dictionary<EntryId, int> { [entryA] = 1 }),
            [new SlotDrawPlacement(entryA, "SF1")]);
        var resolution = DrawResolution.ResolvedSlots(
        [
            new SlotDrawPlacement(entryA, "SF1"),
            new SlotDrawPlacement(entryB, "SF2")
        ]);

        using (var scope = fixture.CreateScope())
        {
            var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

            var stageDrawsRepository = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();

            var stageSchedulesRepository = scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();

            var stageStandingPenaltiesRepository = scope.ServiceProvider.GetRequiredService<IStageStandingPenaltiesRepository>();
            var stageSchedules = scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();
            var stageStandingPenalties = scope.ServiceProvider.GetRequiredService<IStageStandingPenaltiesRepository>();
            var stageDraws = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
            competitions.Add(competition);
            var stage = Stage.Create(competition.Id, new StageName("Knockout"), SampleRegulations.Standard(), _clock);
            stage.AddSlot("SF1");
            stage.AddSlot("SF2");
            var draws = new StageDraws(stage.Id);
            var draw = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
            StageDrawService.ConfigureDrawInputs(stage, draws, draw.Id, inputs);
            StageDrawService.RecordDrawResolution(stage, draws, draw.Id, resolution, _clock);
            StageDrawService.PublishDraw(stage, draws, draw.Id, _clock);
            stageId = stage.Id;
            drawId = draw.Id;
            stages.Add(stage);
            stageDrawsRepository.AddDraws(draws);
            await unitOfWork.SaveChangesAsync();
        }

        using (var scope = fixture.CreateScope())
        {
            var loaded = await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId);
            loaded.Should().NotBeNull();
            var loadedDraws = await scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>().FindDrawsForUpdateAsync(stageId);
            loadedDraws.Should().NotBeNull();
            var draw = loadedDraws.Draws.Single(candidate => candidate.Id == drawId);
            draw.Status.Should().Be(DrawStatus.Published);
            draw.Inputs!.Entries.Should().Equal(entryA, entryB);
            draw.Inputs.SeedMap!.Seeds[entryA].Should().Be(1);
            draw.Resolution.SlotResults.Should().Equal(
                new SlotDrawPlacement(entryA, "SF1"),
                new SlotDrawPlacement(entryB, "SF2"));
        }
    }

    [IntegrationFact]
    public async Task Draw_no_solution_and_cancelled_round_trip_on_postgresAsync()
    {
        StageId stageId;
        DrawId noSolutionId;
        DrawId cancelledId;

        using (var scope = fixture.CreateScope())
        {
            var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

            var stageDrawsRepository = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();

            var stageSchedulesRepository = scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();

            var stageStandingPenaltiesRepository = scope.ServiceProvider.GetRequiredService<IStageStandingPenaltiesRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
            competitions.Add(competition);
            var stage = Stage.Create(competition.Id, new StageName("Knockout"), SampleRegulations.Standard(), _clock);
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
            stages.Add(stage);
            stageDrawsRepository.AddDraws(draws);
            await unitOfWork.SaveChangesAsync();
        }

        using (var scope = fixture.CreateScope())
        {
            var loaded = await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId);
            loaded.Should().NotBeNull();
            var loadedDraws = await scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>().FindDrawsForUpdateAsync(stageId);
            loadedDraws.Should().NotBeNull();
            loadedDraws.Draws.Single(draw => draw.Id == noSolutionId).Resolution.State.Should()
                .Be(DrawResolutionState.NoSolution);
            loadedDraws.Draws.Single(draw => draw.Id == cancelledId).Status.Should().Be(DrawStatus.Cancelled);
        }
    }

    [IntegrationFact]
    public async Task Penalty_create_remove_round_trip_on_postgresAsync()
    {
        StageId stageId;
        var entryId = EntryId.New();

        using (var scope = fixture.CreateScope())
        {
            var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

            var stageDrawsRepository = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();

            var stageSchedulesRepository = scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();

            var stageStandingPenaltiesRepository = scope.ServiceProvider.GetRequiredService<IStageStandingPenaltiesRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var competition = Competition.Create(new CompetitionName("League"), SampleRegulations.Standard(), _clock);
            competitions.Add(competition);
            var stage = Stage.Create(competition.Id, new StageName("Groups"), SampleRegulations.Standard(), _clock);
            var penalties = new StageStandingPenalties(stage.Id);
            penalties.AddPenalty(stage.Capabilities, entryId, 2, _clock, "Admin");
            stageId = stage.Id;
            stages.Add(stage);
            stageStandingPenaltiesRepository.AddStandingPenalties(penalties);
            await unitOfWork.SaveChangesAsync();
        }

        using (var scope = fixture.CreateScope())
        {
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

            var stageDrawsRepository = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();

            var stageSchedulesRepository = scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();

            var stageStandingPenaltiesRepository = scope.ServiceProvider.GetRequiredService<IStageStandingPenaltiesRepository>();
            var loaded = await stages.GetByIdForUpdateAsync(stageId);
            loaded.Should().NotBeNull();
            var loadedPenalties = await stageStandingPenaltiesRepository.FindStandingPenaltiesForUpdateAsync(stageId);
            loadedPenalties.Should().NotBeNull();
            loadedPenalties.Penalties.Should().ContainSingle();
            loadedPenalties.RemovePenalty(loaded.Capabilities, loadedPenalties.Penalties[0].Id, _clock);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        using (var scope = fixture.CreateScope())
        {
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

            var stageDrawsRepository = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();

            var stageSchedulesRepository = scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();

            var stageStandingPenaltiesRepository = scope.ServiceProvider.GetRequiredService<IStageStandingPenaltiesRepository>();
            var reloaded = await stages.GetByIdForUpdateAsync(stageId);
            reloaded.Should().NotBeNull();
            var reloadedPenalties = await stageStandingPenaltiesRepository.FindStandingPenaltiesForUpdateAsync(stageId);
            (reloadedPenalties?.Penalties ?? []).Should().BeEmpty();
        }
    }

    [IntegrationFact]
    public async Task MatchPlacement_round_trip_on_postgresAsync()
    {
        StageId stageId;
        MatchId matchId;
        var resourceId = ResourceId.New();
        var start = new DateTimeOffset(2026, 10, 1, 20, 0, 0, TimeSpan.Zero);

        using (var scope = fixture.CreateScope())
        {
            var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

            var stageDrawsRepository = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();

            var stageSchedulesRepository = scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();

            var stageStandingPenaltiesRepository = scope.ServiceProvider.GetRequiredService<IStageStandingPenaltiesRepository>();
            var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
            competitions.Add(competition);
            var stage = Stage.Create(competition.Id, new StageName("Final"), SampleRegulations.Standard(), _clock);
            var round = stage.AddRound("Final", _clock);
            var addFixture = stage.AddFixture(round.Id, _clock);
            var match = Match.Create(competition.Id, stage.Id, EntryId.New(), EntryId.New(), _clock);
            matchId = match.Id;
            stage.AttachMatch(addFixture.Id, match.Id, legIndex: 1, _clock);
            var schedule = new StageSchedule(stage.Id);
            schedule.ApplyMatchPlacements([new MatchPlacement(match.Id, start, resourceId)], [match.Id], stage.AttachedMatchIds);
            stageSchedulesRepository.AddSchedule(schedule);
            stageId = stage.Id;
            stages.Add(stage);
            matches.Add(match);
            await unitOfWork.SaveChangesAsync();
        }

        using (var scope = fixture.CreateScope())
        {
            var loaded = await scope.ServiceProvider.GetRequiredService<IStageRepository>().GetByIdForUpdateAsync(stageId);
            loaded.Should().NotBeNull();
            var loadedSchedule = await scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>()
                .FindScheduleForUpdateAsync(stageId);
            loadedSchedule.Should().NotBeNull();
            loadedSchedule.Placements.Should().ContainSingle()
                .Which.Should().Be(new MatchPlacement(matchId, start, resourceId));
        }
    }

    [IntegrationFact]
    public async Task Delete_match_with_placement_is_restrictedAsync()
    {
        MatchId matchId;

        using (var scope = fixture.CreateScope())
        {
            var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

            var stageDrawsRepository = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();

            var stageSchedulesRepository = scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();

            var stageStandingPenaltiesRepository = scope.ServiceProvider.GetRequiredService<IStageStandingPenaltiesRepository>();
            var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
            competitions.Add(competition);
            var stage = Stage.Create(competition.Id, new StageName("Final"), SampleRegulations.Standard(), _clock);
            var round = stage.AddRound("Final", _clock);
            var addFixture = stage.AddFixture(round.Id, _clock);
            var match = Match.Create(competition.Id, stage.Id, EntryId.New(), EntryId.New(), _clock);
            matchId = match.Id;
            stage.AttachMatch(addFixture.Id, match.Id, 1, _clock);
            var schedule = new StageSchedule(stage.Id);
            schedule.ApplyMatchPlacements(
                [new MatchPlacement(match.Id, DateTimeOffset.UtcNow, ResourceId.New())],
                [match.Id],
                stage.AttachedMatchIds);
            stageSchedulesRepository.AddSchedule(schedule);
            stages.Add(stage);
            matches.Add(match);
            await unitOfWork.SaveChangesAsync();
        }

        using (var scope = fixture.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();

            // Isolate match_placements RESTRICT from fixture_attachments RESTRICT.
            await context.Database.ExecuteSqlRawAsync(
                "DELETE FROM fixture_attachments WHERE match_id = {0}",
                matchId.Value);

            var act = async () => await context.Database.ExecuteSqlRawAsync(
                "DELETE FROM matches WHERE id = {0}",
                matchId.Value);

            var exception = await act.Should().ThrowAsync<PostgresException>();
            exception.Which.SqlState.Should().Be(PostgresErrorCodes.RestrictViolation);
            exception.Which.ConstraintName.Should().Be("FK_match_placements_matches_match_id");
        }
    }

    [IntegrationFact]
    public async Task Delete_stage_cascades_draws_and_penalties_without_matchAsync()
    {
        StageId stageId;

        using (var scope = fixture.CreateScope())
        {
            var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

            var stageDrawsRepository = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();

            var stageSchedulesRepository = scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>();

            var stageStandingPenaltiesRepository = scope.ServiceProvider.GetRequiredService<IStageStandingPenaltiesRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var competition = Competition.Create(new CompetitionName("League"), SampleRegulations.Standard(), _clock);
            competitions.Add(competition);
            var stage = Stage.Create(competition.Id, new StageName("Groups"), SampleRegulations.Standard(), _clock);
            var draws = new StageDraws(stage.Id);
            StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
            var penalties = new StageStandingPenalties(stage.Id);
            penalties.AddPenalty(stage.Capabilities, EntryId.New(), 1, _clock);
            stageId = stage.Id;
            stages.Add(stage);
            stageDrawsRepository.AddDraws(draws);
            stageStandingPenaltiesRepository.AddStandingPenalties(penalties);
            await unitOfWork.SaveChangesAsync();
        }

        using (var scope = fixture.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            var stage = await context.Set<Stage>().SingleAsync(candidate => candidate.Id == stageId);
            context.Remove(stage);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        using (var scope = fixture.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            var drawCount = await context.Database.SqlQueryRaw<CountRow>(
                    """
                    SELECT COUNT(*)::int AS "Value"
                    FROM draws
                    WHERE stage_id = {0}
                    """,
                    stageId.Value)
                .SingleAsync();
            var penaltyCount = await context.Database.SqlQueryRaw<CountRow>(
                    """
                    SELECT COUNT(*)::int AS "Value"
                    FROM penalties
                    WHERE stage_id = {0}
                    """,
                    stageId.Value)
                .SingleAsync();
            drawCount.Value.Should().Be(0);
            penaltyCount.Value.Should().Be(0);
        }
    }

    [SuppressMessage("ReSharper", "ClassNeverInstantiated.Local", Justification = "Test")]
    private sealed record CountRow(int Value);
}
