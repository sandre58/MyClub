// -----------------------------------------------------------------------
// <copyright file="SwissRoundOperationLifecycle.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Shared Swiss stage × competition lifecycle rules for round generation and dematerialization.
/// </summary>
internal static class SwissRoundOperationLifecycle
{
    internal static bool AllowsDematerializeLastRound(Competition competition, Stage stage) =>
        TryGetGenerateOrDematerializeBlocker(competition, stage, nextRoundIndex: null) is null
        && stage.Status is StageStatus.Ready or StageStatus.Running;

    internal static string? TryGetGenerateBlocker(Competition competition, Stage stage, int nextRoundIndex) =>
        TryGetGenerateOrDematerializeBlocker(competition, stage, nextRoundIndex);

    private static string? TryGetGenerateOrDematerializeBlocker(
        Competition competition,
        Stage stage,
        int? nextRoundIndex)
    {
        if (competition.Status is CompetitionStatus.Suspended
            or CompetitionStatus.Completed
            or CompetitionStatus.Archived)
        {
            return SwissGenerateNextRoundBlockers.CompetitionLifecycleBlocked;
        }

        return stage.Status switch
        {
            StageStatus.Draft => SwissGenerateNextRoundBlockers.StageNotRunning,
            StageStatus.Suspended => SwissGenerateNextRoundBlockers.StageSuspended,
            StageStatus.Completed => SwissGenerateNextRoundBlockers.StageNotRunning,
            StageStatus.Ready when nextRoundIndex is int round && round > 1 =>
                SwissGenerateNextRoundBlockers.StartPhaseForNextRound,
            StageStatus.Ready => null,
            StageStatus.Running => null,
            _ => SwissGenerateNextRoundBlockers.StageNotRunning
        };
    }
}
