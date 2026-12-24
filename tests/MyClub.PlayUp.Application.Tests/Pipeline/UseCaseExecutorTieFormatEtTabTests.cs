// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutorTieFormatEtTabTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Pipeline;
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

namespace MyClub.PlayUp.Application.Tests.Pipeline;

public sealed class UseCaseExecutorTieFormatEtTabTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task FinishMatchAsync_rejects_extra_time_when_tie_format_forbids_it_without_saveAsync()
    {
        var (competition, stage, match) = CreateSingleLegCup();
        match.Start(_clock);
        var result = new MatchResult(ResultType.Played, new Score(1, 1), extraTimePlayed: true);
        var executor = CreateExecutor(competition, stage, match);

        var act = async () => await executor.FinishMatchAsync(match.Id, result);

        var exception = await act.Should().ThrowAsync<DomainException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.ExtraTimeNotAllowedByTieFormat);
        match.Status.Should().Be(MatchStatus.Live);
    }

    [Fact]
    public async Task CorrectMatchResultAsync_rejects_shootout_when_tie_format_forbids_it_without_saveAsync()
    {
        var (competition, stage, match) = CreateSingleLegCup();
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        var illegal = new MatchResult(
            ResultType.Played,
            new Score(1, 1),
            penaltyShootoutScore: new PenaltyShootoutScore(5, 4));
        var executor = CreateExecutor(competition, stage, match);

        var act = async () => await executor.CorrectMatchResultAsync(match.Id, illegal);

        var exception = await act.Should().ThrowAsync<DomainException>();
        exception.Which.Code.Should().Be(ApplicationErrorCodes.PenaltyShootoutNotAllowedByTieFormat);
        match.Result!.PenaltyShootoutScore.Should().BeNull();
    }

    [Fact]
    public async Task FinishMatchAsync_allows_shootout_when_tie_format_allows_itAsync()
    {
        var (competition, stage, match) = CreateSingleLegCup(
            new TieFormat(TieFormat.SingleLeg, false, penaltyShootoutRule: new PenaltyShootoutRule()));
        match.Start(_clock);
        var result = new MatchResult(
            ResultType.Played,
            new Score(1, 1),
            penaltyShootoutScore: new PenaltyShootoutScore(5, 4));
        var executor = CreateExecutor(competition, stage, match);

        await executor.FinishMatchAsync(match.Id, result);

        match.Status.Should().Be(MatchStatus.Finished);
        match.Result!.PenaltyShootoutScore.Should().Be(new PenaltyShootoutScore(5, 4));
    }

    private UseCaseExecutor CreateExecutor(Competition competition, Stage stage, DomainMatch match)
    {
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        var matchRepo = new Mock<IMatchRepository>(MockBehavior.Strict);
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        matchRepo
            .Setup(repository => repository.GetCompetitionIdReadOnlyAsync(match.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(competition.Id);
        unitOfWork
            .Setup(uow => uow.ExecuteExclusiveAsync(
                competition.Id,
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()))
            .Returns<CompetitionId, Func<CancellationToken, Task>,
                CancellationToken>((_, write, token) => write(token));
        matchRepo
            .Setup(repository => repository.GetByIdForUpdateAsync(match.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(match);
        competitions
            .Setup(repository => repository.GetByIdForUpdateAsync(competition.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(competition);
        stages
            .Setup(repository => repository.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        return new UseCaseExecutor(
            stages.Object,
            matchRepo.Object,
            competitions.Object,
            unitOfWork.Object,
            _clock,
            AlwaysExistingMedia.Instance,
            VersionSevenIdentityGenerator.Instance,
            new SystemRandomSource(),
            NullLogger<UseCaseExecutor>.Instance);
    }

    private (Competition Competition, Stage Stage, DomainMatch Match) CreateSingleLegCup(TieFormat? tieFormat = null)
    {
        var competition = Competition.Create(new CompetitionName("Cup ET/TAB"), SampleRegulations.Standard(), _clock);
        var stage = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        var format = tieFormat ?? new TieFormat(TieFormat.SingleLeg, aggregateScoring: false);
        stage.AddRound("Final", format, _clock);
        stage.AddSlot("A");
        stage.AddSlot("B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "A", "B")]);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock).Id;
        var away = competition.AddEntry(TeamId.New(), "Away", _clock).Id;
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock, "A", "B", "P1");
        stage.AddResolvedPopulationEntry(home, _clock, ResolutionProvenance.Unverified());
        stage.AddResolvedPopulationEntry(away, _clock, ResolutionProvenance.Unverified());
        stage.AssignEntryToSlot("A", home, CompetitionInboundFeeds.For(stage, stage), _clock);
        stage.AssignEntryToSlot("B", away, CompetitionInboundFeeds.For(stage, stage), _clock);
        var match = DomainMatch.Create(competition.Id, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        stage.Prepare(_clock);
        StartStageTestSupport.ExecuteForLoadedMatches(stage, _clock, [match]);
        competition.Prepare(_clock);
        competition.Start(_clock);
        return (competition, stage, match);
    }
}
