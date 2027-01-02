// -----------------------------------------------------------------------
// <copyright file="CompetitionStageGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Competitions;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application guard for stage writes on a closed competition.
/// </summary>
internal static class CompetitionStageGuard
{
    internal static void EnsureStagesWritable(Competition competition)
    {
        ArgumentNullException.ThrowIfNull(competition);

        if (!competition.Capabilities.CanOperate)
        {
            throw Closed(competition);
        }
    }

    /// <summary>
    /// Same refusal, skipped when the stage refuses the write itself so that its own error code is kept.
    /// </summary>
    internal static void EnsureStagesWritable(Competition competition, bool stageAccepts)
    {
        if (stageAccepts)
        {
            EnsureStagesWritable(competition);
        }
    }

    internal static void EnsureStageRenameAllowed(Competition competition)
    {
        ArgumentNullException.ThrowIfNull(competition);

        if (!competition.Capabilities.CanRenameStage)
        {
            throw Closed(competition);
        }
    }

    private static ApplicationFailureException Closed(Competition competition) =>
        new(
            $"Stage changes are not allowed when competition is '{competition.Status}'.",
            ApplicationErrorCodes.CompetitionClosed);
}
