// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutorStructureMaximumTeamsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Pipeline;

public sealed class UseCaseExecutorStructureMaximumTeamsTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task ConfigureStructureAsync_buildIntent_receives_maximum_teams_from_locked_competitionAsync()
    {
        const int maximumTeams = 48;
        var regulation = new Regulation(
            new EntryRules(2, maximumTeams),
            BootstrapRegulation.Standard().MatchRules,
            BootstrapRegulation.Standard().StandingRules);
        var competition = CreateCompetition.Execute("Locked cap", regulation, _clock);
        int? capturedMaximum = null;
        var insideExclusiveEnvelope = false;

        var (competitions, stages, matches, unitOfWork) = CreateStructureRepositories(competition);
        unitOfWork
            .Setup(uow => uow.ExecuteExclusiveAsync(
                competition.Id,
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()))
            .Returns(async (CompetitionId _, Func<CancellationToken, Task> write, CancellationToken token) =>
            {
                insideExclusiveEnvelope = true;
                await write(token).ConfigureAwait(false);
                insideExclusiveEnvelope = false;
            });

        var executor = CreateExecutor(competitions, stages, matches, unitOfWork);
        _ = await executor.ConfigureStructureAsync(
            competition.Id,
            teams =>
            {
                capturedMaximum.Should().BeNull();
                insideExclusiveEnvelope.Should().BeTrue("intent must be built under the competition lock");
                capturedMaximum = teams;
                return StructureIntent.Championship("Primary");
            });

        capturedMaximum.Should().Be(maximumTeams);
    }

    [Fact]
    public async Task AddCompetitionStageAsync_buildIntent_receives_maximum_teams_from_locked_competitionAsync()
    {
        const int maximumTeams = 32;
        var regulation = new Regulation(
            new EntryRules(2, maximumTeams),
            BootstrapRegulation.Standard().MatchRules,
            BootstrapRegulation.Standard().StandingRules);
        var competition = CreateCompetition.Execute("Add stage cap", regulation, _clock);
        int? capturedMaximum = null;
        var insideExclusiveEnvelope = false;

        var (competitions, stages, matches, unitOfWork) = CreateStructureRepositories(competition);
        unitOfWork
            .Setup(uow => uow.ExecuteExclusiveAsync(
                competition.Id,
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()))
            .Returns(async (CompetitionId _, Func<CancellationToken, Task> write, CancellationToken token) =>
            {
                insideExclusiveEnvelope = true;
                await write(token).ConfigureAwait(false);
                insideExclusiveEnvelope = false;
            });

        var executor = CreateExecutor(competitions, stages, matches, unitOfWork);
        _ = await executor.AddCompetitionStageAsync(
            competition.Id,
            teams =>
            {
                insideExclusiveEnvelope.Should().BeTrue();
                capturedMaximum = teams;
                return StructureIntent.Championship("Extra");
            });

        capturedMaximum.Should().Be(maximumTeams);
    }

    [Fact]
    public async Task InsertCompetitionStageAsync_buildIntent_receives_maximum_teams_from_locked_competitionAsync()
    {
        const int maximumTeams = 24;
        var regulation = new Regulation(
            new EntryRules(2, maximumTeams),
            BootstrapRegulation.Standard().MatchRules,
            BootstrapRegulation.Standard().StandingRules);
        var competition = CreateCompetition.Execute("Insert cap", regulation, _clock);
        var anchor = AddCompetitionStage.Execute(competition, StructureIntent.Championship("Anchor"), _clock);
        int? capturedMaximum = null;

        var (competitions, stages, matches, unitOfWork) = CreateStructureRepositories(competition, anchor);
        unitOfWork
            .Setup(uow => uow.ExecuteExclusiveAsync(
                competition.Id,
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()))
            .Returns((CompetitionId _, Func<CancellationToken, Task> write, CancellationToken token) => write(token));

        var executor = CreateExecutor(competitions, stages, matches, unitOfWork);
        _ = await executor.InsertCompetitionStageAsync(
            competition.Id,
            teams =>
            {
                capturedMaximum = teams;
                return StructureIntent.Championship("Inserted");
            },
            anchor.Id,
            StageInsertPosition.After);

        capturedMaximum.Should().Be(maximumTeams);
    }

    [Fact]
    public async Task ConfigureStructureAsync_rejects_cup_first_round_above_locked_maximum_teamsAsync()
    {
        const int maximumTeams = 32;
        var regulation = new Regulation(
            new EntryRules(2, maximumTeams),
            BootstrapRegulation.Standard().MatchRules,
            BootstrapRegulation.Standard().StandingRules);
        var competition = CreateCompetition.Execute("Cup cap", regulation, _clock);
        var (competitions, stages, matches, unitOfWork) = CreateStructureRepositories(competition);

        var executor = CreateExecutor(competitions, stages, matches, unitOfWork);
        var act = () => executor.ConfigureStructureAsync(
            competition.Id,
            teams => StructureIntent.CupTree(32, 1, false, competitionMaximumTeams: teams));

        (await act.Should().ThrowAsync<ApplicationFailureException>()).Which.Code
            .Should().Be(RulesErrorCodes.EntryRulesInvalid);
        unitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private static (
        Mock<ICompetitionRepository> Competitions,
        Mock<IStageRepository> Stages,
        Mock<IMatchRepository> Matches,
        Mock<IUnitOfWork> UnitOfWork) CreateStructureRepositories(
        Competition competition,
        params Stage[] stagesOnCompetition)
    {
        var competitions = new Mock<ICompetitionRepository>(MockBehavior.Strict);
        competitions
            .Setup(repository => repository.GetByIdForUpdateAsync(competition.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(competition);

        var loadedStages = stagesOnCompetition.ToList();
        var stages = new Mock<IStageRepository>(MockBehavior.Strict).WithDraws();
        stages
            .Setup(repository => repository.GetStandingPenaltiesReadOnlyAsync(
                It.IsAny<IReadOnlyCollection<StageId>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
        stages
            .Setup(repository => repository.Add(It.IsAny<Stage>()))
            .Callback<Stage>(loadedStages.Add);
        stages
            .Setup(repository => repository.GetByIdsForUpdateAsync(
                It.IsAny<IReadOnlyList<StageId>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<StageId> ids, CancellationToken _) =>
                [.. loadedStages.Where(stage => ids.Contains(stage.Id))]);
        stages
            .Setup(repository => repository.GetByIdsReadOnlyAsync(
                It.IsAny<IReadOnlyList<StageId>>(),
                It.IsAny<StageReadCapabilities>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<StageId> ids, StageReadCapabilities _, CancellationToken _) =>
                [.. loadedStages.Where(stage => ids.Contains(stage.Id))]);

        var matches = new Mock<IMatchRepository>(MockBehavior.Strict);
        matches
            .Setup(repository => repository.ListSheetMemberRefsByCompetitionReadOnlyAsync(
                competition.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        matches
            .Setup(repository => repository.ListSummaryRowsByStageIdsReadOnlyAsync(
                It.IsAny<IReadOnlyList<StageId>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>());

        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        unitOfWork
            .Setup(uow => uow.ExecuteExclusiveAsync(
                It.IsAny<CompetitionId>(),
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()))
            .Returns((CompetitionId _, Func<CancellationToken, Task> write, CancellationToken token) => write(token));

        return (competitions, stages, matches, unitOfWork);
    }

    private UseCaseExecutor CreateExecutor(
        Mock<ICompetitionRepository> competitions,
        Mock<IStageRepository> stages,
        Mock<IMatchRepository> matches,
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
}
