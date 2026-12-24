// -----------------------------------------------------------------------
// <copyright file="StartStageTestSupport.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.TestKit;

/// <summary>
/// Test helper for starting a stage from loaded match aggregates.
/// </summary>
public static class StartStageTestSupport
{
    /// <summary>
    /// Starts <paramref name="stage" /> using loaded match aggregates for participant snapshots.
    /// </summary>
    public static void ExecuteForLoadedMatches(Stage stage, IClock clock, IEnumerable<Match> stageMatches)
    {
        ArgumentNullException.ThrowIfNull(stageMatches);
        StartStage.Execute(stage, clock, MaterializedParticipantSnapshots.FromMatches(stageMatches));
    }
}
