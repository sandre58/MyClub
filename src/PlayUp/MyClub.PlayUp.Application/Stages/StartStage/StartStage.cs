// -----------------------------------------------------------------------
// <copyright file="StartStage.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: start an already-loaded Stage (Ready → Running).
/// </summary>
/// <remarks>
/// Domain owns lifecycle transitions (<see cref="Stage.Start"/>). Persistence: caller loads
/// the Stage, invokes this use case, then calls <c>IUnitOfWork.SaveChangesAsync</c> once.
/// Host command path also runs <see cref="StageStartReadinessGuard"/> before this primitive.
/// </remarks>
public static class StartStage
{
    /// <summary>
    /// Starts <paramref name="stage" />.
    /// </summary>
    /// <param name="stage">Stage aggregate.</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="materializedParticipants">Participant snapshots for matches on this stage.</param>
    public static void Execute(
        Stage stage,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(materializedParticipants);

        stage.Start(clock, materializedParticipants);
    }

    /// <summary>
    /// Starts <paramref name="stage" /> using loaded match aggregates for participant snapshots.
    /// </summary>
    /// <param name="stage">Stage aggregate.</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="stageMatches">Matches attached to <paramref name="stage" /> (may be empty).</param>
    public static void ExecuteForLoadedMatches(Stage stage, IClock clock, IEnumerable<Match> stageMatches)
    {
        ArgumentNullException.ThrowIfNull(stageMatches);
        Execute(stage, clock, MaterializedParticipantSnapshots.FromMatches(stageMatches));
    }
}
