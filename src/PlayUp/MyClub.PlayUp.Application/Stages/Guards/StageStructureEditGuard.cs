// -----------------------------------------------------------------------
// <copyright file="StageStructureEditGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application guard for heavy structure edits.
/// The stage must allow structure edits (<see cref="StageCapabilities.CanEditStructure"/>).
/// While the competition is <see cref="CompetitionStatus.Running"/> or <see cref="CompetitionStatus.Suspended"/>,
/// a Draft phase denies form rebuild and structural adds.
/// </summary>
internal static class StageStructureEditGuard
{
    internal static void EnsureEditable(Stage stage, Competition competition)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);

        if (!stage.Capabilities.CanEditStructure)
        {
            throw new ApplicationFailureException(
                $"Structure cannot be modified while stage status is '{stage.Status}'.",
                ApplicationErrorCodes.StructureNotMutable);
        }

        CompetitionStageGuard.EnsureStagesWritable(competition);
        EnsureCompetitionAllowsHeavyStructure(competition);
    }

    private static void EnsureCompetitionAllowsHeavyStructure(Competition competition)
    {
        if (!competition.Capabilities.CanChangeStructure)
        {
            throw new ApplicationFailureException(
                $"Structure cannot be modified while competition status is '{competition.Status}'.",
                ApplicationErrorCodes.StructureNotMutable);
        }
    }
}
