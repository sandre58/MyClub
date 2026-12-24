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
                ApplicationErrorCodes.CupShapeNotApplicable);
        }

        if (!competition.Capabilities.CanChangeStructure)
        {
            throw new ApplicationFailureException(
                $"Cup shape cannot change while competition status is '{competition.Status}'.",
                ApplicationErrorCodes.StructureNotMutable);
        }

        StageStructureEditGuard.EnsureEditable(stage, competition);
        EnsureRequestedShapeInRange(roundCount, thirdPlaceEnabled);
        var newShape = CupShape.Create(
            stage.CupShape.FirstRoundConfrontations,
            roundCount,
            thirdPlaceEnabled);
        CompetitionStructure.Create(competition, competitionStages)
            .ReplaceCupTreeShape(stage, newShape, clock);
    }

    // Bounds that hold for every cup tree; the ones set by the stored first round stay Domain refusals.
    private static void EnsureRequestedShapeInRange(int roundCount, bool thirdPlaceEnabled)
    {
        var maximumRoundCount =
            CupShape.ComputeMaxCompetitiveRoundCount(CupShape.MaxFirstRoundConfrontations);
        if (roundCount < 1 || roundCount > maximumRoundCount)
        {
            throw new ApplicationFailureException(
                $"Cup round count must be between 1 and {maximumRoundCount}.",
                ApplicationErrorCodes.CupShapeOutOfRange);
        }

        if (thirdPlaceEnabled && roundCount < 2)
        {
            throw new ApplicationFailureException(
                "A third-place match requires at least two rounds.",
                ApplicationErrorCodes.CupShapeOutOfRange);
        }
    }
}
