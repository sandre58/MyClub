// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutorScheduleOrderTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Scheduling;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;
using DomainMatch = MyClub.PlayUp.Domain.Matches.Match;

namespace MyClub.PlayUp.Application.Tests.Pipeline;

public sealed class UseCaseExecutorScheduleOrderTests
{
    private static readonly DateTimeOffset H0 = new(2026, 9, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Pitch = Guid.Parse("0193a1b2-0000-7000-8000-000000000001");
    private static readonly Guid OtherPitch = Guid.Parse("0193a1b2-0000-7000-8000-000000000002");

    private readonly FakeClock _clock = new(H0.AddDays(-30));

    [Fact]
    public async Task Generate_does_not_target_finished_live_or_cancelled_matchesAsync()
    {
        var world = CreateLeague(5);
        world.Matches[0].Start(_clock);
        world.Matches[0].Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        world.Matches[1].Start(_clock);
        world.Matches[2].Cancel(_clock);
        world.Matches[3].Postpone(_clock);

        var proposal = await GenerateAsync(world);

        proposal.Outcome.Should().Be(SchedulingOutcome.Success);
        proposal.Assignments.Select(a => a.MatchId).Should()
            .BeEquivalentTo([world.Matches[3].Id.Value, world.Matches[4].Id.Value]);
    }

    [Fact]
    public async Task Generate_rejects_an_explicit_finished_targetAsync()
    {
        var world = CreateLeague(2);
        world.Matches[0].Start(_clock);
        world.Matches[0].Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);

        var act = async () => await GenerateAsync(world, [world.Matches[0].Id.Value]);

        (await act.Should().ThrowAsync<ApplicationFailureException>())
            .Which.Code.Should().Be(ApplicationErrorCodes.ScheduleGenerationFailure);
    }

    [Fact]
    public async Task Generate_ignores_a_finished_match_placed_before_the_horizonAsync()
    {
        var world = CreateLeague(2);
        world.Matches[0].Start(_clock);
        world.Matches[0].Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        world.Place(0, H0.AddDays(-7), Pitch);

        var proposal = await GenerateAsync(world);

        proposal.Outcome.Should().Be(SchedulingOutcome.Success);
        proposal.Assignments.Should().ContainSingle().Which.MatchId.Should().Be(world.Matches[1].Id.Value);
    }

    [Fact]
    public async Task Generate_places_the_first_leg_before_the_second_whatever_the_target_orderAsync()
    {
        var world = CreateTwoLegTie();

        var proposal = await GenerateAsync(world, [world.Matches[1].Id.Value, world.Matches[0].Id.Value]);

        Start(proposal, world.Matches[1]).Should().BeOnOrAfter(Start(proposal, world.Matches[0]).AddMinutes(90));
    }

    [Fact]
    public async Task Generate_places_the_second_leg_after_a_first_leg_outside_the_horizonAsync()
    {
        var world = CreateTwoLegTie();
        world.Place(0, H0.AddDays(1), OtherPitch);

        var proposal = await GenerateAsync(world, [world.Matches[1].Id.Value], horizon: TimeSpan.FromHours(20));

        proposal.Outcome.Should().Be(SchedulingOutcome.NoSolution);
    }

    [Fact]
    public async Task Generate_places_the_final_after_the_semi_finals_and_the_third_place_after_themAsync()
    {
        var world = CreateCup();

        var proposal = await GenerateAsync(
            world,
            [.. world.Matches.Select(m => m.Id.Value).Reverse()],
            resources: [Pitch, OtherPitch]);

        var semisEnd = new[] { Start(proposal, world.Matches[0]), Start(proposal, world.Matches[1]) }.Max().AddMinutes(90);
        Start(proposal, world.Matches[2]).Should().BeOnOrAfter(semisEnd);
        Start(proposal, world.Matches[3]).Should().BeOnOrAfter(semisEnd);
    }

    [Fact]
    public async Task Generate_fills_every_pitch_when_rounds_leave_no_slackAsync()
    {
        var world = CreateSwiss(rounds: 5, matchesPerRound: 8);

        // Each round needs four 90-minute slots on two pitches: 30 hours in total.
        var proposal = await GenerateAsync(world, resources: [Pitch, OtherPitch], horizon: TimeSpan.FromHours(30));

        proposal.Outcome.Should().Be(SchedulingOutcome.Success);
    }

    [Fact]
    public async Task Apply_rejects_a_team_playing_two_overlapping_matchesAsync()
    {
        var world = CreateLeague(2, sharedHome: true);

        await AssertConflictAsync(act, world);
        return;

        Task act() => ApplyAsync(world, (0, H0, Pitch), (1, H0.AddMinutes(30), OtherPitch));
    }

    [Fact]
    public async Task Apply_rejects_two_overlapping_matches_on_one_resourceAsync()
    {
        var world = CreateLeague(2);
        world.Place(0, H0, Pitch);

        await AssertConflictAsync(act, world);
        return;

        Task act() => ApplyAsync(world, (1, H0.AddMinutes(60), Pitch));
    }

    [Fact]
    public async Task Apply_checks_overlaps_with_the_requested_durationAsync()
    {
        var world = CreateLeague(2);
        world.Place(0, H0, Pitch);

        await ApplyAsync(world, 60, (1, H0.AddMinutes(60), Pitch));

        world.Schedule.Placements.Should().HaveCount(2);
    }

    [Fact]
    public async Task Apply_rejects_a_second_leg_before_the_first_oneAsync()
    {
        var world = CreateTwoLegTie();

        await AssertConflictAsync(act, world);
        return;

        Task act() => ApplyAsync(world, (0, H0.AddDays(2), Pitch), (1, H0, Pitch));
    }

    [Fact]
    public async Task Apply_rejects_moving_a_finished_matchAsync()
    {
        var world = CreateLeague(1);
        world.Matches[0].Start(_clock);
        world.Matches[0].Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        world.Place(0, H0, Pitch);

        await AssertConflictAsync(act, world);
        return;

        Task act() => ApplyAsync(world, (0, H0.AddDays(1), Pitch));
    }

    [Fact]
    public async Task Apply_accepts_a_change_beside_an_existing_conflictAsync()
    {
        var world = CreateLeague(3);
        world.Place(0, H0, Pitch);
        world.Place(1, H0, Pitch);

        await ApplyAsync(world, (2, H0.AddDays(1), Pitch));

        world.Schedule.Placements.Should().HaveCount(3);
    }

    private static DateTimeOffset Start(ScheduleProposalDto proposal, DomainMatch match) =>
        proposal.Assignments.Single(a => a.MatchId == match.Id.Value).Start;

    private static async Task AssertConflictAsync(Func<Task> act, World world)
    {
        var before = world.Schedule.Placements.ToArray();

        (await act.Should().ThrowAsync<ApplicationFailureException>())
            .Which.Code.Should().Be(ApplicationErrorCodes.ScheduleApplyConflict);
        world.Schedule.Placements.Should().BeEquivalentTo(before);
        world.UnitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private Task ApplyAsync(World world, params (int Match, DateTimeOffset Start, Guid Resource)[] changes) =>
        ApplyAsync(world, 90, changes);

    private Task ApplyAsync(World world, int duration, params (int Match, DateTimeOffset Start, Guid Resource)[] changes) =>
        CreateExecutor(world).ApplyScheduleAsync(
            world.Stage.Id,
            [.. changes.Select(c => new ScheduleAssignmentDto(world.Matches[c.Match].Id.Value, c.Start, c.Resource))],
            [.. changes.Select(c => world.Matches[c.Match].Id.Value)],
            duration);

    private Task<ScheduleProposalDto> GenerateAsync(
        World world,
        IReadOnlyList<Guid>? targets = null,
        IReadOnlyList<Guid>? resources = null,
        TimeSpan? horizon = null) =>
        CreateExecutor(world).GenerateScheduleAsync(
            world.Stage.Id,
            H0,
            H0 + (horizon ?? TimeSpan.FromDays(2)),
            granularityMinutes: 30,
            targets,
            resources ?? [Pitch],
            matchDurationMinutes: 90);

    private UseCaseExecutor CreateExecutor(World world)
    {
        var stageId = world.Stage.Id;
        var competition = world.Competition;
        var stages = new Mock<IStageRepository>().WithDraws();
        stages.Setup(r => r.GetByIdReadOnlyAsync(stageId, It.IsAny<StageLoadProfile>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(world.Stage);
        stages.Setup(r => r.GetByIdForUpdateAsync(stageId, It.IsAny<CancellationToken>())).ReturnsAsync(world.Stage);
        stages.Setup(r => r.GetCompetitionIdReadOnlyAsync(stageId, It.IsAny<CancellationToken>())).ReturnsAsync(competition.Id);
        stages.Setup(r => r.GetSchedulesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageSchedule> { [stageId] = world.Schedule });
        stages.Setup(r => r.FindScheduleForUpdateAsync(stageId, It.IsAny<CancellationToken>())).ReturnsAsync(world.Schedule);

        var matches = new Mock<IMatchRepository>();
        matches.Setup(r => r.ListByStageIdsReadOnlyAsync(It.IsAny<IReadOnlyList<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, IReadOnlyList<DomainMatch>> { [stageId] = world.Matches });
        matches.Setup(r => r.ListByStageForUpdateAsync(stageId, It.IsAny<CancellationToken>())).ReturnsAsync(world.Matches);

        var competitions = new Mock<ICompetitionRepository>();
        competitions.Setup(r => r.GetByIdForUpdateAsync(competition.Id, It.IsAny<CancellationToken>())).ReturnsAsync(competition);
        competitions.Setup(r => r.GetByIdReadOnlyAsync(competition.Id, It.IsAny<CancellationToken>())).ReturnsAsync(competition);

        world.UnitOfWork.Setup(u => u.ExecuteExclusiveAsync(
                It.IsAny<CompetitionId>(),
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()))
            .Returns((CompetitionId _, Func<CancellationToken, Task> write, CancellationToken token) => write(token));

        return new UseCaseExecutor(
            stages.Object,
            matches.Object,
            competitions.Object,
            world.UnitOfWork.Object,
            _clock,
            AlwaysExistingMedia.Instance,
            VersionSevenIdentityGenerator.Instance,
            new SystemRandomSource(),
            NullLogger<UseCaseExecutor>.Instance);
    }

    private (Competition Competition, Stage Stage) CreateStage()
    {
        var competition = Competition.Create(new CompetitionName("Schedule"), SampleRegulations.Standard(), _clock);
        var stage = Stage.Create(competition.Id, new StageName("Phase"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        return (competition, stage);
    }

    private World Finish(Competition competition, Stage stage, List<DomainMatch> matches)
    {
        stage.Prepare(_clock);
        StartStageTestSupport.ExecuteForLoadedMatches(stage, _clock, matches);
        competition.Prepare(_clock);
        competition.Start(_clock);
        return new World(competition, stage, matches);
    }

    private DomainMatch Attach(Competition competition, Stage stage, FixtureId fixtureId, EntryId home, EntryId away, int leg = 1)
    {
        var match = DomainMatch.Create(competition.Id, stage.Id, home, away, _clock);
        stage.AttachMatch(fixtureId, match.Id, leg, _clock);
        return match;
    }

    private World CreateLeague(int count, bool sharedHome = false)
    {
        var (competition, stage) = CreateStage();
        stage.AddMatchday(1, _clock);
        var shared = competition.AddEntry(TeamId.New(), "Shared", _clock).Id;
        var matches = new List<DomainMatch>();
        for (var index = 0; index < count; index++)
        {
            var home = sharedHome ? shared : competition.AddEntry(TeamId.New(), $"H{index}", _clock).Id;
            var away = competition.AddEntry(TeamId.New(), $"A{index}", _clock).Id;
            matches.Add(Attach(competition, stage, stage.AddFixture(stage.Matchdays[0].Id, _clock).Id, home, away));
        }

        return Finish(competition, stage, matches);
    }

    private World CreateSwiss(int rounds, int matchesPerRound)
    {
        var (competition, stage) = CreateStage();
        stage.SetSwissSettings(new SwissSettings(rounds, matchesPerRound * 2));
        var entries = Enumerable.Range(0, matchesPerRound * 2)
            .Select(index => competition.AddEntry(TeamId.New(), $"T{index}", _clock).Id)
            .ToArray();
        var matches = new List<DomainMatch>();
        for (var number = 1; number <= rounds; number++)
        {
            var matchday = stage.AddMatchday(number, _clock).Id;
            for (var index = 0; index < matchesPerRound; index++)
            {
                var fixture = stage.AddFixture(matchday, _clock).Id;
                matches.Add(Attach(competition, stage, fixture, entries[2 * index], entries[(2 * index) + 1]));
            }
        }

        // Ready is enough to schedule, and does not require a filled Swiss entry round.
        stage.Prepare(_clock);
        return new World(competition, stage, matches);
    }

    private World CreateTwoLegTie()
    {
        var (competition, stage) = CreateStage();
        var round = stage.AddRound("Final", _clock);
        var home = competition.AddEntry(TeamId.New(), "H", _clock).Id;
        var away = competition.AddEntry(TeamId.New(), "A", _clock).Id;
        var fixture = stage.AddFixture(round.Id, _clock).Id;
        return Finish(
            competition,
            stage,
            [Attach(competition, stage, fixture, home, away), Attach(competition, stage, fixture, away, home, 2)]);
    }

    // Matches: two semi-finals, final, third place. Distinct entries, so only the round order links them.
    private World CreateCup()
    {
        var (competition, stage) = CreateStage();
        CompetitionInboundFeeds.MaterializeCupTree(stage, CupShape.Create(2, 2, true), _clock, [stage]);
        var matches = new List<DomainMatch>();
        foreach (var pair in stage.BracketPairs.OrderBy(p => p.IsThirdPlace ? 3 : p.RoundNumber))
        {
            var round = stage.Rounds.Single(r => r.CupTreeRoundNumber == pair.RoundNumber);
            var fixture = stage.AddFixture(round.Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey).Id;
            var home = competition.AddEntry(TeamId.New(), $"H{matches.Count}", _clock).Id;
            var away = competition.AddEntry(TeamId.New(), $"A{matches.Count}", _clock).Id;
            if (pair.RoundNumber == 1)
            {
                stage.AddResolvedPopulationEntry(home, _clock, ResolutionProvenance.Unverified());
                stage.AddResolvedPopulationEntry(away, _clock, ResolutionProvenance.Unverified());
                stage.AssignEntryToSlot(pair.SlotAKey, home, CompetitionInboundFeeds.For(stage, stage), _clock);
                stage.AssignEntryToSlot(pair.SlotBKey, away, CompetitionInboundFeeds.For(stage, stage), _clock);
            }

            matches.Add(Attach(competition, stage, fixture, home, away));
        }

        return Finish(competition, stage, matches);
    }

    private sealed class World(Competition competition, Stage stage, List<DomainMatch> matches)
    {
        public Competition Competition { get; } = competition;

        public Stage Stage { get; } = stage;

        public List<DomainMatch> Matches { get; } = matches;

        public StageSchedule Schedule { get; } = new(stage.Id);

        public Mock<IUnitOfWork> UnitOfWork { get; } = new();

        public void Place(int match, DateTimeOffset start, Guid resource) =>
            Schedule.ApplyMatchPlacements(
                [new MatchPlacement(Matches[match].Id, start, new ResourceId(resource))],
                [Matches[match].Id],
                Stage.AttachedMatchIds);
    }
}
