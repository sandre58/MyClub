// -----------------------------------------------------------------------
// <copyright file="AssignEntriesToGroup.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: place several entries in one group, all or nothing.
/// </summary>
public static class AssignEntriesToGroup
{
    /// <summary>
    /// Maximum number of entries accepted in one lot.
    /// </summary>
    public const int MaxBatchSize = 64;

    /// <summary>
    /// Places <paramref name="entryIds" /> after the current members, in list order.
    /// An entry already in the group is skipped and does not consume a place.
    /// Lifecycle is checked first. The lot is then refused, with no membership change, when
    /// the target group's capacity is below 2, or when any new entry would pass the free
    /// places left after unresolved inbound feeds. An unknown group carries no entry identity.
    /// </summary>
    /// <param name="stage">Phase that owns the group.</param>
    /// <param name="draws">Draws of the stage.</param>
    /// <param name="competition">Competition that owns the entries.</param>
    /// <param name="groupId">Target group.</param>
    /// <param name="entryIds">Entries in the order they should be appended.</param>
    /// <param name="competitionStages">
    /// Phases whose qualification and progression paths reserve places. When omitted, only
    /// <paramref name="stage" /> is considered.
    /// </param>
    /// <param name="stageMatches">Matches attached on the phase. Empty when none.</param>
    public static void Execute(
        Stage stage,
        StageDraws draws,
        Competition competition,
        GroupId groupId,
        IReadOnlyList<EntryId> entryIds,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match>? stageMatches = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(entryIds);
        if (entryIds.Count == 0 || entryIds.Count > MaxBatchSize || HasDuplicate(entryIds))
        {
            throw new ApplicationFailureException(
                "A group lot requires a non-empty list of distinct entries, at most 64.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        if (stage.EvaluateGroupAssign(groupId, entryIds[0], GroupAssignMode.Manual) is { Code: StageErrorCodes.StructureLocked } lifecycle)
        {
            lifecycle.Throw();
        }

        var snapshots = MaterializedParticipantSnapshots.FromMatches(stageMatches ?? []);
        if (stage.FindGroup(groupId) is not { } group)
        {
            throw new DomainException(
                $"Group '{groupId}' was not found.",
                StageErrorCodes.GroupNotFound);
        }

        if (group.Capacity < 2)
        {
            throw new ApplicationFailureException(
                "A group lot requires a group capacity of at least 2.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        var projected = group.EntryIds.Count;
        foreach (var entryId in entryIds)
        {
            try
            {
                _ = competition.GetEntry(entryId);
            }
            catch (DomainException exception) when (exception.Code == CompetitionErrorCodes.EntryNotFound)
            {
                throw new GroupPlacementRejectedException(exception.Message, exception.Code, entryId);
            }

            var refusal = ManualGroupSeatRules.EvaluateAssign(
                stage,
                draws,
                competitionStages,
                group,
                entryId,
                snapshots,
                projectedMemberCount: projected);
            if (refusal is not null)
            {
                ManualGroupSeatRules.ThrowBatch(stage, groupId, entryId, refusal);
            }

            if (!group.EntryIds.Contains(entryId))
            {
                projected++;
            }
        }

        stage.AssignManualEntriesToGroup(groupId, entryIds, snapshots);
    }

    private static bool HasDuplicate(IReadOnlyList<EntryId> entryIds)
    {
        var seen = new HashSet<EntryId>();
        return entryIds.Any(entryId => !seen.Add(entryId));
    }
}
