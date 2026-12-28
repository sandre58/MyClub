// -----------------------------------------------------------------------
// <copyright file="RevertToDraft.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: revert a Ready stage to Draft when no matches are attached. The stage takes the current
/// competition defaults for its bound parts.
/// </summary>
public static class RevertToDraft
{
    /// <summary>
    /// Reverts the stage when preflight passes.
    /// </summary>
    /// <param name="competition">Competition that owns the stage.</param>
    /// <param name="stage">Stage to revert.</param>
    /// <param name="stageMatches">Matches loaded for the stage.</param>
    /// <param name="clock">Clock for domain events.</param>
    public static void Execute(Competition competition, Stage stage, IReadOnlyList<Match> stageMatches, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(stageMatches);
        ArgumentNullException.ThrowIfNull(clock);

        if (StageAttachedProduction.HasAttachedMatches(stage, stageMatches))
        {
            throw new ApplicationFailureException(
                "RevertToDraft is blocked because matches are attached to the stage.",
                ApplicationErrorCodes.RevertToDraftBlocked);
        }

        stage.RevertToDraft(competition.Regulation, clock);
    }
}
