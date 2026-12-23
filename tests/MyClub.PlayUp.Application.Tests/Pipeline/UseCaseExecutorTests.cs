// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutorTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;
using DomainMatch = MyClub.PlayUp.Domain.Matches.Match;
using DomainMatchResult = MyClub.PlayUp.Domain.Matches.MatchResult;
using DomainScore = MyClub.PlayUp.Domain.Matches.Score;
using MatchErrorCodes = MyClub.PlayUp.Domain.Matches.MatchErrorCodes;

namespace MyClub.PlayUp.Application.Tests.Pipeline;

public sealed class UseCaseExecutorTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 14, 17, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task PrepareStageAsync_loads_executes_and_saves_onceAsync()
    {
        var scenario = CreateDraftChampionshipOnCompetition();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(scenario.Stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario.Stage);
        stages
            .Setup(repository => repository.GetByIdsForUpdateAsync(
                It.Is<IReadOnlyList<StageId>>(ids => ids.SequenceEqual(new[] { scenario.Stage.Id })),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([scenario.Stage]);
        competitions
            .Setup(repository =>
                repository.GetByIdForUpdateAsync(scenario.Competition.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario.Competition);
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, scenario.Stage.Id, scenario.Competition.Id);

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        await executor.PrepareStageAsync(scenario.Stage.Id);

        scenario.Stage.Status.Should().Be(StageStatus.Ready);
        stages.Verify(repository => repository.GetByIdForUpdateAsync(scenario.Stage.Id, It.IsAny<CancellationToken>()),
            Times.Once);
        stages.Verify(
            repository => repository.GetByIdsForUpdateAsync(
                It.Is<IReadOnlyList<StageId>>(ids => ids.SequenceEqual(new[] { scenario.Stage.Id })),
                It.IsAny<CancellationToken>()),
            Times.Once);
        competitions.Verify(
            repository => repository.GetByIdForUpdateAsync(scenario.Competition.Id, It.IsAny<CancellationToken>()),
            Times.Once);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PrepareStageAsync_when_missing_throws_and_does_not_saveAsync()
    {
        var stageId = StageId.New();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        SetupCompetitionId(stages, stageId, null);

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        var act = async () => await executor.PrepareStageAsync(stageId);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.StageNotFound);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PrepareStageAsync_when_domain_rejects_does_not_saveAsync()
    {
        var scenario = CreateDraftChampionshipOnCompetition();
        PrepareStage.Execute(scenario.Stage, new[] { scenario.Stage }.DrawsByStage(), [scenario.Stage], _clock);
        scenario.Stage.Status.Should().Be(StageStatus.Ready);

        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();

        stages

            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(scenario.Stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario.Stage);
        stages
            .Setup(repository => repository.GetByIdsForUpdateAsync(
                It.IsAny<IReadOnlyList<StageId>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([scenario.Stage]);
        competitions
            .Setup(repository =>
                repository.GetByIdForUpdateAsync(scenario.Competition.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario.Competition);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, scenario.Stage.Id, scenario.Competition.Id);

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        var act = async () => await executor.PrepareStageAsync(scenario.Stage.Id);

        var exception = await act.Should().ThrowAsync<DomainException>();
        exception.Which.Code.Should().Be(StageErrorCodes.InvalidTransition);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task StartStageAsync_loads_starts_and_saves_onceAsync()
    {
        var scenario = CreateDraftChampionshipOnCompetition();
        scenario.Competition.AddEntry(TeamId.New(), "H", _clock);
        scenario.Competition.AddEntry(TeamId.New(), "A", _clock);
        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            scenario.Competition,
            scenario.Stage,
            new[] { scenario.Stage }.DrawsByStage(),
            [scenario.Stage],
            _clock);
        var materialized = MaterializeMatches.Execute(
            scenario.Competition,
            scenario.Stage,
            scenario.Stage.DrawsOf(),
            [],
            _clock,
            [scenario.Stage]);
        scenario.Stage.Status.Should().Be(StageStatus.Ready);

        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();

        stages

            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(scenario.Stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario.Stage);
        SetupCompetitionStagesLookup(stages, scenario.Competition, scenario.Stage);
        SetupCompetitionLookup(competitions, scenario.Competition);
        matches
            .Setup(repository => repository.ListByStageForUpdateAsync(scenario.Stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(materialized.CreatedMatches);
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, scenario.Stage.Id, scenario.Competition.Id);

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        await executor.StartStageAsync(scenario.Stage.Id);

        scenario.Stage.Status.Should().Be(StageStatus.Running);
        stages.Verify(repository => repository.GetByIdForUpdateAsync(scenario.Stage.Id, It.IsAny<CancellationToken>()),
            Times.Once);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task StartStageAsync_when_missing_throws_and_does_not_saveAsync()
    {
        var stageId = StageId.New();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        SetupCompetitionId(stages, stageId, null);

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        var act = async () => await executor.StartStageAsync(stageId);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.StageNotFound);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task StartStageAsync_when_domain_rejects_does_not_saveAsync()
    {
        var scenario = CreateDraftChampionshipOnCompetition();

        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();

        stages

            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(scenario.Stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario.Stage);
        SetupCompetitionStagesLookup(stages, scenario.Competition, scenario.Stage);
        SetupCompetitionLookup(competitions, scenario.Competition);
        matches
            .Setup(repository => repository.ListByStageForUpdateAsync(scenario.Stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, scenario.Stage.Id, scenario.Competition.Id);

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        var act = async () => await executor.StartStageAsync(scenario.Stage.Id);

        var exception = await act.Should().ThrowAsync<DomainException>();
        exception.Which.Code.Should().Be(StageErrorCodes.InvalidTransition);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CompleteStageAsync_loads_matches_completes_and_saves_onceAsync()
    {
        var (competition, stage) = CreateDraftChampionshipOnCompetition();
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        StartStage.Execute(stage, _clock, []);
        stage.Status.Should().Be(StageStatus.Running);

        var home = competition.AddEntry(TeamId.New(), "H", _clock);
        var away = competition.AddEntry(TeamId.New(), "A", _clock);
        var match = DomainMatch.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        match.Start(_clock);
        match.Finish(new DomainMatchResult(ResultType.Played, new DomainScore(1, 0)), _clock);

        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();

        stages

            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);
        SetupCompetitionLookup(competitions, competition);
        matches
            .Setup(repository => repository.ListByStageForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([match]);
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, stage.Id, competition.Id);

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        await executor.CompleteStageAsync(stage.Id);

        stage.Status.Should().Be(StageStatus.Completed);
        matches.Verify(
            repository => repository.ListByStageForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()),
            Times.Once);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CompleteStageAsync_when_open_match_throws_and_does_not_saveAsync()
    {
        var (competition, stage) = CreateDraftChampionshipOnCompetition();
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        StartStage.Execute(stage, _clock, []);
        var home = competition.AddEntry(TeamId.New(), "H", _clock);
        var away = competition.AddEntry(TeamId.New(), "A", _clock);
        var match = DomainMatch.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);

        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();

        stages

            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);
        SetupCompetitionLookup(competitions, competition);
        matches
            .Setup(repository => repository.ListByStageForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([match]);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, stage.Id, competition.Id);

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        var act = async () => await executor.CompleteStageAsync(stage.Id);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.StageCompletionBlocked);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CompleteStageAsync_when_missing_throws_and_does_not_saveAsync()
    {
        var stageId = StageId.New();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        SetupCompetitionId(stages, stageId, null);

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        var act = async () => await executor.CompleteStageAsync(stageId);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.StageNotFound);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PrepareStageAsync_loads_multi_stage_for_cross_stage_progressionAsync()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var quarter = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        quarter.AddRound(
            "R1",
            new TieFormat(
                TieFormat.SingleLeg,
                false,
                penaltyShootoutRule: new PenaltyShootoutRule()),
            _clock);
        quarter.AddSlot("QF1-A");
        quarter.AddSlot("QF1-B");
        quarter.ReplaceBracketPairs([new BracketPair("P1", "QF1-A", "QF1-B")]);
        _ = quarter.AddFixture(quarter.Rounds[0].Id, _clock, "QF1-A", "QF1-B", "P1");
        var entryA = EntryId.New();
        var entryB = EntryId.New();
        var draw = quarter.CreateDraw(DrawResolutionKind.Slot, _clock);
        quarter.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([entryA, entryB]));
        quarter.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots(
            [
                new SlotDrawPlacement(entryA, "QF1-A"),
                new SlotDrawPlacement(entryB, "QF1-B")
            ]),
            _clock);
        quarter.PublishDraw(draw.Id, _clock);

        var semi = Stage.Create(competition.Id, new StageName("SF"), SampleRegulations.Standard(), _clock);
        semi.AddRound("R1", new TieFormat(TieFormat.SingleLeg, false), _clock);
        semi.AddSlot("SF1-A");

        competition.AddStage(quarter.Id, _clock);
        competition.AddStage(semi.Id, _clock);

        CompetitionInboundFeeds.ReplaceProgressionRules(
            quarter,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(semi.Id))
            ]),
            _clock,
            [quarter]);

        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();

        stages

            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages.Setup(repository => repository.GetByIdForUpdateAsync(quarter.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(quarter);
        stages
            .Setup(repository => repository.GetByIdsForUpdateAsync(
                It.Is<IReadOnlyList<StageId>>(ids =>
                    ids.Count == 2 && ids.Contains(quarter.Id) && ids.Contains(semi.Id)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([quarter, semi]);
        competitions
            .Setup(repository => repository.GetByIdForUpdateAsync(competition.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(competition);
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, quarter.Id, competition.Id);

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        await executor.PrepareStageAsync(quarter.Id);

        quarter.Status.Should().Be(StageStatus.Ready);
        stages.Verify(repository => repository.GetByIdForUpdateAsync(quarter.Id, It.IsAny<CancellationToken>()),
            Times.Once);
        stages.Verify(
            repository => repository.GetByIdsForUpdateAsync(
                It.Is<IReadOnlyList<StageId>>(ids =>
                    ids.Count == 2 && ids.Contains(quarter.Id) && ids.Contains(semi.Id)),
                It.IsAny<CancellationToken>()),
            Times.Once);

        // Anti-N+1: sibling stages must not be loaded one-by-one.
        stages.Verify(
            repository => repository.GetByIdForUpdateAsync(semi.Id, It.IsAny<CancellationToken>()),
            Times.Never);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ApplyProgressionOutcomeAsync_loads_multi_ar_executes_and_saves_onceAsync()
    {
        var scenario = CreateCupProgressionScenario();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(scenario.Source.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario.Source);
        stages
            .Setup(repository => repository.GetByIdsForUpdateAsync(
                It.Is<IReadOnlyList<StageId>>(ids =>
                    ids.Contains(scenario.Source.Id) && ids.Contains(scenario.Destination.Id)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([scenario.Source, scenario.Destination]);
        competitions
            .Setup(repository =>
                repository.GetByIdForUpdateAsync(scenario.Competition.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario.Competition);
        matchRepo
            .Setup(repository => repository.GetByIdsForUpdateAsync(
                It.Is<IReadOnlyList<MatchId>>(ids => ids.Count == 1 && ids[0].Equals(scenario.Match.Id)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([scenario.Match]);
        matchRepo
            .Setup(repository => repository.ListByStageIdsForUpdateAsync(
                It.Is<IReadOnlyList<StageId>>(ids => ids.Count == 1 && ids[0].Equals(scenario.Destination.Id)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, IReadOnlyList<DomainMatch>> { [scenario.Destination.Id] = [] });
        matchRepo
            .Setup(repository =>
                repository.ListByStageForUpdateAsync(scenario.Source.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([scenario.Match]);
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, scenario.Source.Id, scenario.Competition.Id);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        await executor.ApplyProgressionOutcomeAsync(scenario.Source.Id, scenario.FixtureId);

        scenario.Destination.CompositionEntries.Select(e => e.EntryId).Should().Equal(scenario.Home);
        scenario.Destination.FindSlot("SF1-A")!.EntryId.Should().BeNull();
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        matchRepo.Verify(
            repository => repository.GetByIdsForUpdateAsync(
                It.Is<IReadOnlyList<MatchId>>(ids => ids.Count == 1 && ids[0].Equals(scenario.Match.Id)),
                It.IsAny<CancellationToken>()),
            Times.Once);

        // Anti-N+1: destination stage + match come from batch loads only.
        stages.Verify(
            repository => repository.GetByIdForUpdateAsync(scenario.Destination.Id, It.IsAny<CancellationToken>()),
            Times.Never);
        matchRepo.Verify(
            repository => repository.GetByIdForUpdateAsync(scenario.Match.Id, It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ApplyProgressionOutcomeAsync_when_match_missing_does_not_saveAsync()
    {
        var scenario = CreateCupProgressionScenario();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(scenario.Source.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario.Source);
        stages
            .Setup(repository => repository.GetByIdsForUpdateAsync(
                It.IsAny<IReadOnlyList<StageId>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([scenario.Source, scenario.Destination]);
        competitions
            .Setup(repository =>
                repository.GetByIdForUpdateAsync(scenario.Competition.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario.Competition);
        matchRepo
            .Setup(repository => repository.GetByIdsForUpdateAsync(
                It.IsAny<IReadOnlyList<MatchId>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, scenario.Source.Id, scenario.Competition.Id);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        var act = async () => await executor.ApplyProgressionOutcomeAsync(scenario.Source.Id, scenario.FixtureId);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.MatchNotFound);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PublishDrawAsync_loads_publishes_and_saves_onceAsync()
    {
        var (competition, stage, drawId) = CreateReadyToPublishSlotDraw();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);
        SetupCompetitionLookup(competitions, competition);
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, stage.Id, competition.Id);

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        await executor.PublishDrawAsync(stage.Id, drawId);

        stage.GetDraw(drawId).Status.Should().Be(DrawStatus.Published);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        unitOfWork.Verify(
            uow => uow.ExecuteExclusiveAsync(
                competition.Id,
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task PublishAndApplyDrawAsync_publishes_then_applies_and_saves_twiceAsync()
    {
        var (competition, stage, drawId) = CreateReadyToPublishSlotDraw();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);
        SetupCompetitionLookup(competitions, competition);
        SetupEmptyStageMatches(matches, stage.Id);
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, stage.Id, competition.Id);
        unitOfWork.Setup(uow => uow.ClearTrackedChanges());

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        await executor.PublishAndApplyDrawAsync(stage.Id, drawId);

        stage.GetDraw(drawId).Status.Should().Be(DrawStatus.Published);
        stage.Slots.Should().ContainSingle(slot =>
            slot.SlotKey == "A" && slot.EntryId != null);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
        unitOfWork.Verify(
            uow => uow.ExecuteExclusiveAsync(
                competition.Id,
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()),
            Times.Exactly(2));
        unitOfWork.Verify(uow => uow.ClearTrackedChanges(), Times.Once);
    }

    [Fact]
    public async Task PublishAndApplyDrawAsync_when_apply_fails_keeps_publish_savedAsync()
    {
        var (competition, stage, drawId) = CreateReadyToPublishSlotDraw();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);
        SetupCompetitionLookup(competitions, competition);
        SetupEmptyStageMatches(matchRepo, stage.Id);

        // First SaveChanges = Publish; second = Apply persistence — fail Apply save so Publish stays durable.
        var saveCount = 0;
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                saveCount++;
                return saveCount >= 2
                    ? throw new ApplicationFailureException(
                        "Simulated apply persistence failure.",
                        ApplicationErrorCodes.DrawApplyFailure)
                    : Task.CompletedTask;
            });
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, stage.Id, competition.Id);
        unitOfWork.Setup(uow => uow.ClearTrackedChanges());

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        var act = async () => await executor.PublishAndApplyDrawAsync(stage.Id, drawId);

        await act.Should().ThrowAsync<ApplicationFailureException>();
        stage.GetDraw(drawId).Status.Should().Be(DrawStatus.Published);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
        unitOfWork.Verify(uow => uow.ClearTrackedChanges(), Times.Once);
    }

    [Fact]
    public async Task PublishDrawAsync_when_stage_missing_does_not_saveAsync()
    {
        var stageId = StageId.New();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        SetupCompetitionId(stages, stageId, null);

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        var act = async () => await executor.PublishDrawAsync(stageId, DrawId.New());

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.StageNotFound);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        unitOfWork.Verify(
            uow => uow.ExecuteExclusiveAsync(
                It.IsAny<CompetitionId>(),
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task PublishDrawAsync_when_domain_rejects_does_not_saveAsync()
    {
        var scenario = CreateDraftChampionshipOnCompetition();
        var draw = scenario.Stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        scenario.Stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([EntryId.New()]));

        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();

        stages

            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(scenario.Stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario.Stage);
        SetupCompetitionLookup(competitions, scenario.Competition);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, scenario.Stage.Id, scenario.Competition.Id);

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        var act = async () => await executor.PublishDrawAsync(scenario.Stage.Id, draw.Id);

        var exception = await act.Should().ThrowAsync<DomainException>();
        exception.Which.Code.Should().Be(StageErrorCodes.DrawInvalidTransition);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CancelDrawAsync_loads_cancels_and_saves_onceAsync()
    {
        var (competition, stage, drawId) = CreateReadyToPublishSlotDraw();
        stage.PublishDraw(drawId, _clock);
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);
        SetupCompetitionLookup(competitions, competition);
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, stage.Id, competition.Id);

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        await executor.CancelDrawAsync(stage.Id, drawId);

        stage.GetDraw(drawId).Status.Should().Be(DrawStatus.Cancelled);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        unitOfWork.Verify(
            uow => uow.ExecuteExclusiveAsync(
                competition.Id,
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CancelDrawAsync_when_stage_missing_does_not_saveAsync()
    {
        var stageId = StageId.New();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        SetupCompetitionId(stages, stageId, null);

        var executor = CreateExecutor(stages, matches, competitions, unitOfWork);
        var act = async () => await executor.CancelDrawAsync(stageId, DrawId.New());

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.StageNotFound);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        unitOfWork.Verify(
            uow => uow.ExecuteExclusiveAsync(
                It.IsAny<CompetitionId>(),
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task StartMatchAsync_loads_starts_and_saves_onceAsync()
    {
        var competition = CreateOpenCompetition();
        var stage = CreateRunningStageForMatchOps(competition.Id);
        var match = DomainMatch.Create(competition.Id, stage.Id, EntryId.New(), EntryId.New(), _clock);
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        ArmMatchExclusiveWrite(matchRepo, unitOfWork, match.Id, competition.Id);
        matchRepo
            .Setup(repository => repository.GetByIdForUpdateAsync(match.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(match);
        SetupCompetitionLookup(competitions, competition);
        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        await executor.StartMatchAsync(match.Id);

        match.Status.Should().Be(MatchStatus.Live);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task StartMatchAsync_when_missing_does_not_saveAsync()
    {
        var matchId = MatchId.New();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        SetupMatchCompetitionId(matchRepo, matchId, null);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        var act = async () => await executor.StartMatchAsync(matchId);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.MatchNotFound);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task StartMatchAsync_when_domain_rejects_does_not_saveAsync()
    {
        var competition = CreateOpenCompetition();
        var stage = CreateRunningStageForMatchOps(competition.Id);
        var match = DomainMatch.Create(competition.Id, stage.Id, EntryId.New(), EntryId.New(), _clock);
        match.Start(_clock);

        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();

        stages

            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        ArmMatchExclusiveWrite(matchRepo, unitOfWork, match.Id, competition.Id);
        matchRepo
            .Setup(repository => repository.GetByIdForUpdateAsync(match.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(match);
        SetupCompetitionLookup(competitions, competition);
        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        var act = async () => await executor.StartMatchAsync(match.Id);

        var exception = await act.Should().ThrowAsync<DomainException>();
        exception.Which.Code.Should().Be(MatchErrorCodes.InvalidTransition);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task FinishMatchAsync_loads_finishes_and_saves_onceAsync()
    {
        var competition = CreateOpenCompetition();
        var stage = CreateRunningStageForMatchOps(competition.Id);
        var match = DomainMatch.Create(competition.Id, stage.Id, EntryId.New(), EntryId.New(), _clock);
        match.Start(_clock);
        var result = new DomainMatchResult(ResultType.Played, new DomainScore(2, 1));

        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();

        stages

            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        ArmMatchExclusiveWrite(matchRepo, unitOfWork, match.Id, competition.Id);
        matchRepo
            .Setup(repository => repository.GetByIdForUpdateAsync(match.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(match);
        SetupCompetitionLookup(competitions, competition);
        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        await executor.FinishMatchAsync(match.Id, result);

        match.Status.Should().Be(MatchStatus.Finished);
        match.Result.Should().Be(result);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task FinishMatchAsync_when_missing_does_not_saveAsync()
    {
        var matchId = MatchId.New();
        var result = new DomainMatchResult(ResultType.Played, new DomainScore(1, 0));
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        SetupMatchCompetitionId(matchRepo, matchId, null);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        var act = async () => await executor.FinishMatchAsync(matchId, result);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.MatchNotFound);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task FinishMatchAsync_when_domain_rejects_does_not_saveAsync()
    {
        var competition = CreateOpenCompetition();
        var stage = CreateRunningStageForMatchOps(competition.Id);
        var match = DomainMatch.Create(competition.Id, stage.Id, EntryId.New(), EntryId.New(), _clock);
        match.Cancel(_clock);
        var result = new DomainMatchResult(ResultType.Played, new DomainScore(1, 0));

        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();

        stages

            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        ArmMatchExclusiveWrite(matchRepo, unitOfWork, match.Id, competition.Id);
        matchRepo
            .Setup(repository => repository.GetByIdForUpdateAsync(match.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(match);
        SetupCompetitionLookup(competitions, competition);
        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        var act = async () => await executor.FinishMatchAsync(match.Id, result);

        var exception = await act.Should().ThrowAsync<DomainException>();
        exception.Which.Code.Should().Be(MatchErrorCodes.InvalidTransition);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(CompetitionStatus.Completed)]
    [InlineData(CompetitionStatus.Archived)]
    public async Task StartMatchAsync_when_competition_closed_rejects_without_saveAsync(CompetitionStatus closedStatus)
    {
        var competition = CreateClosedCompetition(closedStatus);
        var match = DomainMatch.Create(competition.Id, StageId.New(), EntryId.New(), EntryId.New(), _clock);
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        ArmMatchExclusiveWrite(matchRepo, unitOfWork, match.Id, competition.Id);
        matchRepo
            .Setup(repository => repository.GetByIdForUpdateAsync(match.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(match);
        SetupCompetitionLookup(competitions, competition);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        var act = async () => await executor.StartMatchAsync(match.Id);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.MatchOperationNotAllowed);
        match.Status.Should().Be(MatchStatus.Scheduled);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(CompetitionStatus.Completed)]
    [InlineData(CompetitionStatus.Archived)]
    public async Task FinishMatchAsync_when_competition_closed_rejects_without_saveAsync(CompetitionStatus closedStatus)
    {
        var competition = CreateClosedCompetition(closedStatus);
        var match = DomainMatch.Create(competition.Id, StageId.New(), EntryId.New(), EntryId.New(), _clock);
        match.Start(_clock);
        var result = new DomainMatchResult(ResultType.Played, new DomainScore(1, 0));

        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();

        stages

            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        ArmMatchExclusiveWrite(matchRepo, unitOfWork, match.Id, competition.Id);
        matchRepo
            .Setup(repository => repository.GetByIdForUpdateAsync(match.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(match);
        SetupCompetitionLookup(competitions, competition);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        var act = async () => await executor.FinishMatchAsync(match.Id, result);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.MatchOperationNotAllowed);
        match.Status.Should().Be(MatchStatus.Live);
        match.Result.Should().BeNull();
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(CompetitionStatus.Draft)]
    [InlineData(CompetitionStatus.Ready)]
    [InlineData(CompetitionStatus.Running)]
    public async Task StartMatchAsync_when_competition_open_allows_startAsync(CompetitionStatus openStatus)
    {
        var competition = CreateCompetitionAt(openStatus);
        var stage = CreateRunningStageForMatchOps(competition.Id);
        var match = DomainMatch.Create(competition.Id, stage.Id, EntryId.New(), EntryId.New(), _clock);
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        ArmMatchExclusiveWrite(matchRepo, unitOfWork, match.Id, competition.Id);
        matchRepo
            .Setup(repository => repository.GetByIdForUpdateAsync(match.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(match);
        SetupCompetitionLookup(competitions, competition);
        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        await executor.StartMatchAsync(match.Id);

        match.Status.Should().Be(MatchStatus.Live);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ApplyDrawAsync_slot_applies_and_saves_onceAsync()
    {
        var scenario = CreatePublishedSlotDraw();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(scenario.Stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario.Stage);
        SetupCompetitionLookup(competitions, scenario.Competition);
        SetupEmptyStageMatches(matchRepo, scenario.Stage.Id);
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, scenario.Stage.Id, scenario.Competition.Id);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        await executor.ApplyDrawAsync(scenario.Stage.Id, scenario.DrawId);

        scenario.Stage.FindSlot("A")!.EntryId.Should().Be(scenario.EntryId);
        matchRepo.Verify(repository => repository.Add(It.IsAny<DomainMatch>()), Times.Never);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ApplyDrawAsync_when_stage_missing_does_not_saveAsync()
    {
        var stageId = StageId.New();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stageId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Stage?)null);
        SetupCompetitionId(stages, stageId, null);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        var act = async () => await executor.ApplyDrawAsync(stageId, DrawId.New());

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.StageNotFound);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        matchRepo.Verify(repository => repository.Add(It.IsAny<DomainMatch>()), Times.Never);
    }

    [Fact]
    public async Task ApplyDrawAsync_when_draw_not_published_does_not_saveAsync()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var stage = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        var round = stage.AddRound("R1", _clock);
        var fixture = stage.AddFixture(round.Id, _clock);
        stage.AddSlot("A");
        var draw = stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([EntryId.New()]));

        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();

        stages

            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);
        SetupCompetitionLookup(competitions, competition);
        SetupEmptyStageMatches(matchRepo, stage.Id);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, stage.Id, competition.Id);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        var act = async () => await executor.ApplyDrawAsync(stage.Id, draw.Id);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.DrawApplyFailure);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        matchRepo.Verify(repository => repository.Add(It.IsAny<DomainMatch>()), Times.Never);
        fixture.MatchIds.Should().BeEmpty();
    }

    [Fact]
    public async Task GenerateNextRoundAsync_loads_generates_and_saves_onceAsync()
    {
        var (competition, stage, roundOne) = CreateRunningSwiss(4, 3);
        foreach (var match in roundOne)
        {
            match.Start(_clock);
            match.Finish(new DomainMatchResult(ResultType.Played, new DomainScore(1, 0)), _clock);
        }

        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();

        stages

            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);
        SetupCompetitionStagesLookup(stages, competition, stage);
        SetupCompetitionLookup(competitions, competition);
        matchRepo
            .Setup(repository => repository.ListByStageForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([.. roundOne]);
        matchRepo
            .Setup(repository => repository.Add(It.IsAny<DomainMatch>()))
            .Callback<DomainMatch>(_ => { });
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, stage.Id, competition.Id);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        var result = await executor.GenerateNextRoundAsync(stage.Id);

        result.RoundIndex.Should().Be(2);
        result.CreatedMatches.Should().HaveCount(2);
        matchRepo.Verify(repository => repository.Add(It.IsAny<DomainMatch>()), Times.Exactly(2));
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        unitOfWork.Verify(
            uow => uow.ExecuteExclusiveAsync(
                competition.Id,
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GenerateNextRoundAsync_when_stage_missing_does_not_saveAsync()
    {
        var stageId = StageId.New();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        SetupCompetitionId(stages, stageId, null);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        var act = async () => await executor.GenerateNextRoundAsync(stageId);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.StageNotFound);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        unitOfWork.Verify(
            uow => uow.ExecuteExclusiveAsync(
                It.IsAny<CompetitionId>(),
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GenerateNextRoundAsync_when_domain_rejects_does_not_saveAsync()
    {
        var competition = CreateCompetition.Execute("Swiss reject", _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(2));
        competition.AddStage(stage.Id, _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);

        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();

        stages

            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);
        SetupCompetitionStagesLookup(stages, competition, stage);
        SetupCompetitionLookup(competitions, competition);
        SetupEmptyStageMatches(matchRepo, stage.Id);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, stage.Id, competition.Id);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        var act = async () => await executor.GenerateNextRoundAsync(stage.Id);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.SwissRoundOneRequiresCaseMaterialization);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ApplyScheduleAsync_loads_applies_and_saves_onceAsync()
    {
        var competition = Competition.Create(new CompetitionName("Schedule"), SampleRegulations.Standard(), _clock);
        var home = competition.AddEntry(TeamId.New(), "H", _clock);
        var away = competition.AddEntry(TeamId.New(), "A", _clock);
        var stage = Stage.Create(competition.Id, new StageName("Schedule MD"), SampleRegulations.Standard(), _clock);
        stage.AddMatchday(1, _clock);
        var fixture = stage.AddFixture(stage.Matchdays[0].Id, _clock);
        var match = DomainMatch.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        competition.AddStage(stage.Id, _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);
        competition.Prepare(_clock);
        competition.Start(_clock);

        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();

        stages

            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);
        StageSchedule? addedSchedule = null;
        stages
            .Setup(repository => repository.FindScheduleForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((StageSchedule?)null);
        stages
            .Setup(repository => repository.AddSchedule(It.IsAny<StageSchedule>()))
            .Callback<StageSchedule>(schedule => addedSchedule = schedule);
        SetupCompetitionLookup(competitions, competition);
        matchRepo
            .Setup(repository => repository.ListByStageForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([match]);
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        SetupExclusive(unitOfWork);
        SetupCompetitionId(stages, stage.Id, competition.Id);

        var start = _clock.UtcNow;
        var resourceId = Guid.NewGuid();
        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        await executor.ApplyScheduleAsync(
            stage.Id,
            [new ScheduleAssignmentDto(match.Id.Value, start, resourceId)],
            [match.Id.Value]);

        addedSchedule.Should().NotBeNull();
        addedSchedule!.Placements.Should().ContainSingle()
            .Which.MatchId.Should().Be(match.Id);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        unitOfWork.Verify(
            uow => uow.ExecuteExclusiveAsync(
                competition.Id,
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ApplyScheduleAsync_when_stage_missing_does_not_saveAsync()
    {
        var stageId = StageId.New();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        SetupCompetitionId(stages, stageId, null);

        var executor = CreateExecutor(stages, matchRepo, competitions, unitOfWork);
        var act = async () => await executor.ApplyScheduleAsync(
            stageId,
            [new ScheduleAssignmentDto(Guid.NewGuid(), _clock.UtcNow, Guid.NewGuid())],
            [Guid.NewGuid()]);

        var exception = await act.Should().ThrowAsync<ApplicationFailureException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.StageNotFound);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        unitOfWork.Verify(
            uow => uow.ExecuteExclusiveAsync(
                It.IsAny<CompetitionId>(),
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private static void SetupExclusive(Mock<IUnitOfWork> unitOfWork) =>
        unitOfWork
            .Setup(uow => uow.ExecuteExclusiveAsync(
                It.IsAny<CompetitionId>(),
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()))
            .Returns((CompetitionId _, Func<CancellationToken, Task> write, CancellationToken token) => write(token));

    private static void SetupCompetitionId(
        Mock<IStageRepository> stages,
        StageId stageId,
        CompetitionId? competitionId) =>
        stages
            .Setup(repository => repository.GetCompetitionIdReadOnlyAsync(stageId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(competitionId);

    private static void SetupMatchCompetitionId(
        Mock<IMatchRepository> matchRepo,
        MatchId matchId,
        CompetitionId? competitionId) =>
        matchRepo
            .Setup(repository => repository.GetCompetitionIdReadOnlyAsync(matchId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(competitionId);

    private static void ArmMatchExclusiveWrite(
        Mock<IMatchRepository> matchRepo,
        Mock<IUnitOfWork> unitOfWork,
        MatchId matchId,
        CompetitionId competitionId)
    {
        SetupMatchCompetitionId(matchRepo, matchId, competitionId);
        SetupExclusive(unitOfWork);
    }

    private static void SetupCompetitionLookup(Mock<ICompetitionRepository> competitions, Competition competition) =>
        competitions
            .Setup(repository => repository.GetByIdForUpdateAsync(competition.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(competition);

    private static void SetupCompetitionStagesLookup(
        Mock<IStageRepository> stages,
        Competition competition,
        Stage stage) =>
        stages
            .Setup(repository => repository.GetByIdsForUpdateAsync(
                It.Is<IReadOnlyList<StageId>>(ids => ids.SequenceEqual(competition.StageIds)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([stage]);

    private static void SetupEmptyStageMatches(Mock<IMatchRepository> matchRepo, StageId stageId) =>
        matchRepo
            .Setup(repository => repository.ListByStageForUpdateAsync(stageId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

    private UseCaseExecutor CreateExecutor(
        Mock<IStageRepository> stages,
        Mock<IMatchRepository> matches,
        Mock<ICompetitionRepository> competitions,
        Mock<IUnitOfWork> unitOfWork) =>
        new(
            stages.Object,
            matches.Object,
            competitions.Object,
            unitOfWork.Object,
            _clock,
            AlwaysExistingMedia.Instance,
            VersionSevenIdentityGenerator.Instance,
            new SystemRandomSource(),
            NullLogger<UseCaseExecutor>.Instance);

    private Competition CreateOpenCompetition() => CreateCompetitionAt(CompetitionStatus.Draft);

    private Competition CreateClosedCompetition(CompetitionStatus closedStatus) =>
        CreateCompetitionAt(closedStatus);

    private Competition CreateCompetitionAt(CompetitionStatus status)
    {
        var competition = Competition.Create(new CompetitionName("Match Ops"), SampleRegulations.Standard(), _clock);
        competition.AddEntry(TeamId.New(), "Team A", _clock);
        competition.AddEntry(TeamId.New(), "Second", _clock);
        competition.AddStage(StageId.New(), _clock);

        if (status == CompetitionStatus.Draft)
        {
            return competition;
        }

        competition.Prepare(_clock);
        if (status == CompetitionStatus.Ready)
        {
            return competition;
        }

        competition.Start(_clock);
        if (status == CompetitionStatus.Running)
        {
            return competition;
        }

        competition.Complete(CompletionMode.Administrative, _clock);
        switch (status)
        {
            case CompetitionStatus.Completed:
                return competition;
            case CompetitionStatus.Archived:
                competition.Archive(_clock);
                return competition;
            case CompetitionStatus.Draft:
            case CompetitionStatus.Ready:
            case CompetitionStatus.Running:
            case CompetitionStatus.Suspended:
            default:
                throw new InvalidOperationException($"Unsupported competition status '{status}' for test setup.");
        }
    }

    private ChampionshipScenario CreateDraftChampionshipOnCompetition()
    {
        var competition = Competition.Create(new CompetitionName("U15 League"), SampleRegulations.Standard(), _clock);
        var stage = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        stage.AddMatchday(1, _clock);
        competition.AddStage(stage.Id, _clock);
        return new ChampionshipScenario(competition, stage);
    }

    private (Competition Competition, Stage Stage, IReadOnlyList<DomainMatch> RoundOne) CreateRunningSwiss(
        int participantCount,
        int roundCount)
    {
        var competition = CreateCompetition.Execute("Swiss executor", _clock);
        for (var index = 0; index < participantCount; index++)
        {
            AddEntry.Execute(competition, $"T{index}", _clock);
        }

        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(roundCount, participantCount), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        stage.Prepare(_clock);
        competition.Prepare(_clock);
        SwissCaseRoundOne.PlaceComposition(stage, [stage], _clock);
        var roundOne = SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]);
        competition.Start(_clock);
        stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(roundOne));
        return (competition, stage, roundOne);
    }

    private Stage CreateRunningStageForMatchOps(CompetitionId competitionId)
    {
        var stage = Stage.Create(competitionId, new StageName("Matchday"), SampleRegulations.Standard(), _clock);
        stage.AddMatchday(1, _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);
        return stage;
    }

    private (Competition Competition, Stage Stage, DrawId DrawId) CreateReadyToPublishSlotDraw()
    {
        var scenario = CreateDraftChampionshipOnCompetition();
        scenario.Stage.AddSlot("A");
        var entry = EntryId.New();
        scenario.Stage.ReplaceManualEntries([entry], _clock);
        var draw = scenario.Stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        scenario.Stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([entry]));
        scenario.Stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entry, "A")]),
            _clock);
        return (scenario.Competition, scenario.Stage, draw.Id);
    }

    private PublishedSlotScenario CreatePublishedSlotDraw()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var stage = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        stage.AddSlot("A");
        var entry = EntryId.New();
        stage.ReplaceManualEntries([entry], _clock);
        var draw = stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([entry]));
        stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entry, "A")]),
            _clock);
        stage.PublishDraw(draw.Id, _clock);
        return new PublishedSlotScenario(competition, stage, draw.Id, entry);
    }

    private CupProgressionScenario CreateCupProgressionScenario()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var source = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        source.AddRound("R1", new TieFormat(TieFormat.SingleLeg, false), _clock);
        source.AddSlot("QF1-A");
        source.AddSlot("QF1-B");

        var destination = Stage.Create(competition.Id, new StageName("SF"), SampleRegulations.Standard(), _clock);
        destination.AddRound("R1", new TieFormat(TieFormat.SingleLeg, false), _clock);
        destination.AddSlot("SF1-A");
        destination.AddSlot("SF1-B");

        competition.AddStage(source.Id, _clock);
        competition.AddStage(destination.Id, _clock);

        source.ReplaceBracketPairs([new BracketPair("P1", "QF1-A", "QF1-B")]);
        var home = EntryId.New();
        var away = EntryId.New();
        var fixture = source.AddFixture(source.Rounds[0].Id, _clock, "QF1-A", "QF1-B", "P1");
        var match = DomainMatch.Create(competition.Id, source.Id, home, away, _clock);
        source.AttachMatch(fixture.Id, match.Id, 1, _clock);
        match.Start(_clock);
        match.Finish(new DomainMatchResult(ResultType.Played, new DomainScore(2, 0)), _clock);

        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(destination.Id))
            ]),
            _clock,
            [source, destination]);

        return new CupProgressionScenario(competition, source, destination, fixture.Id, match, home);
    }

    private sealed record ChampionshipScenario(Competition Competition, Stage Stage);

    private sealed record CupProgressionScenario(
        Competition Competition,
        Stage Source,
        Stage Destination,
        FixtureId FixtureId,
        DomainMatch Match,
        EntryId Home);

    [SuppressMessage("ReSharper", "NotAccessedPositionalProperty.Local", Justification = "Test")]
    private sealed record PublishedSlotScenario(
        Competition Competition,
        Stage Stage,
        DrawId DrawId,
        EntryId EntryId);
}
