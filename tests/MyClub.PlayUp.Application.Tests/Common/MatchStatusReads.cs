// -----------------------------------------------------------------------
// <copyright file="MatchStatusReads.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Moq;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Tests.Common;

/// <summary>
/// Arms the status projections that match-sheet commands read instead of the aggregates.
/// </summary>
internal static class MatchStatusReads
{
    public static Mock<ICompetitionRepository> WithStatus(
        this Mock<ICompetitionRepository> competitions,
        Competition competition)
    {
        competitions
            .Setup(repository => repository.GetStatusReadOnlyAsync(competition.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => competition.Status);
        return competitions;
    }

    public static Mock<IStageRepository> WithStatus(this Mock<IStageRepository> stages, Stage stage)
    {
        stages
            .Setup(repository => repository.GetStatusReadOnlyAsync(stage.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => stage.Status);
        return stages;
    }
}
