// -----------------------------------------------------------------------
// <copyright file="StageTieFormatMatchGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Refuses TieFormat mutations on a Ready stage while matches are attached.
/// </summary>
internal static class StageTieFormatMatchGuard
{
    internal static void EnsureReadyWithoutAttachedMatches(Stage stage, IReadOnlyList<Match> stageMatches)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(stageMatches);

        if (stage.Status is StageStatus.Ready && stageMatches.Count > 0)
        {
            throw new ApplicationFailureException(
                "Tie format cannot change while matches are attached to the stage.",
                ApplicationErrorCodes.TieFormatFrozenByMatches);
        }
    }
}
