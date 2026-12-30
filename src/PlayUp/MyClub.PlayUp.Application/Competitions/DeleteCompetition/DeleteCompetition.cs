// -----------------------------------------------------------------------
// <copyright file="DeleteCompetition.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Application use case: delete a competition that has not started.
/// </summary>
public static class DeleteCompetition
{
    /// <summary>
    /// Marks the competition as deleted when Domain allows it.
    /// </summary>
    /// <param name="competition">Target competition.</param>
    /// <param name="stageStatuses">Status of every stage of the competition.</param>
    /// <param name="clock">Clock for domain events.</param>
    public static void Execute(Competition competition, IEnumerable<StageStatus> stageStatuses, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stageStatuses);
        ArgumentNullException.ThrowIfNull(clock);

        competition.Delete(stageStatuses, clock);
    }
}
