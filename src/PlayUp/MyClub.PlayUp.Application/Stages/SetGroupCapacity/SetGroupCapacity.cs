// -----------------------------------------------------------------------
// <copyright file="SetGroupCapacity.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: change one group's declared capacity.
/// </summary>
public static class SetGroupCapacity
{
    /// <summary>
    /// Sets <paramref name="groupId"/> capacity. Allowed in Draft and Ready before matches exist in the group.
    /// </summary>
    public static void Execute(
        Stage stage,
        Competition competition,
        GroupId groupId,
        int capacity,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match>? stageMatches = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(competitionStages);

        var pending = GroupPendingFeeds.CountUnresolved(stage, competitionStages, groupId);
        var snapshots = MaterializedParticipantSnapshots.FromMatches(stageMatches ?? []);
        var appliedDrawExists = stage.Draws.Any(draw => DrawAppliedState.IsApplied(draw, stage));
        stage.SetGroupCapacity(groupId, capacity, pending, snapshots, appliedDrawExists);
    }
}
