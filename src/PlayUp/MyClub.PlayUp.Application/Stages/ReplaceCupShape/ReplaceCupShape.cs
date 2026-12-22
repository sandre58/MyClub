// -----------------------------------------------------------------------
// <copyright file="ReplaceCupShape.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Updates competitive round count and third-place on a cup tree stage in Draft without matches.
/// </summary>
public static class ReplaceCupShape
{
    /// <summary>
    /// Applies a new tree shape keeping first-round confrontations unchanged.
    /// </summary>
    public static void Execute(
        Competition competition,
        Stage stage,
        int roundCount,
        bool thirdPlaceEnabled,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (!stage.HasCupShape || stage.CupShape is null)
        {
            throw new ApplicationFailureException(
                "Cup shape edit applies only to multi-round cup tree stages.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        if (competition.Status is CompetitionStatus.Running
            or CompetitionStatus.Suspended
            or CompetitionStatus.Completed
            or CompetitionStatus.Archived)
        {
            throw new ApplicationFailureException(
                $"Cup shape cannot change while competition status is '{competition.Status}'.",
                ApplicationErrorCodes.StructureNotMutable);
        }

        StageStructureEditGuard.EnsureEditable(stage, competition);
        var newShape = CupShape.Create(
            stage.CupShape.FirstRoundConfrontations,
            roundCount,
            thirdPlaceEnabled);
        CompetitionStructure.Create(competition, competitionStages)
            .ReplaceCupTreeShape(stage, newShape, clock);
    }
}
