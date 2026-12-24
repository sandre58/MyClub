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
    /// Sets <paramref name="groupId" /> capacity. Allowed in Draft and Ready before matches exist in the group.
    /// </summary>
    public static void Execute(
        Stage stage,
        StageDraws draws,
        Competition competition,
        GroupId groupId,
        int capacity,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match>? stageMatches = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (!stage.CompetitionId.Equals(competition.Id))
        {
            throw new ApplicationFailureException(
                $"Stage '{stage.Id}' does not belong to competition '{competition.Id}'.",
                ApplicationErrorCodes.StageNotInCompetition);
        }

        if (!competition.Capabilities.CanOperate)
        {
            throw new ApplicationFailureException(
                $"Lifecycle mutations are not allowed when competition is '{competition.Status}'.",
                ApplicationErrorCodes.CompetitionClosed);
        }

        var pending = GroupPendingFeeds.CountUnresolved(stage, competitionStages, groupId);
        var snapshots = MaterializedParticipantSnapshots.FromMatches(stageMatches ?? []);
        var appliedDrawExists = draws.Draws.Any(draw => DrawAppliedState.IsApplied(draw, stage));
        try
        {
            stage.SetGroupCapacity(groupId, capacity, pending, snapshots, appliedDrawExists);
        }
        catch (DomainException ex) when (capacity < Group.MinimumCapacity
                                         && ex.Code == StageErrorCodes.GroupConfigurationInvalid)
        {
            throw new ApplicationFailureException(ex.Message, ApplicationErrorCodes.GroupCapacityOutOfRange, ex);
        }
    }
}
