// -----------------------------------------------------------------------
// <copyright file="ClearEntryFromGroup.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: remove a competition entry from a group (manual clear).
/// </summary>
public static class ClearEntryFromGroup
{
    /// <summary>
    /// Clears <paramref name="entryId" /> from <paramref name="groupId" /> when allowed.
    /// </summary>
    public static void Execute(
        Stage stage,
        StageDraws draws,
        Competition competition,
        GroupId groupId,
        EntryId entryId)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);

        _ = competition.GetEntry(entryId);
        if (ManualGroupSeatRules.EvaluateClear(stage, draws, groupId, entryId) is { } refusal)
        {
            ManualGroupSeatRules.ThrowClear(stage, groupId, entryId, refusal);
        }

        stage.RemoveEntryFromGroup(groupId, entryId);
    }
}
