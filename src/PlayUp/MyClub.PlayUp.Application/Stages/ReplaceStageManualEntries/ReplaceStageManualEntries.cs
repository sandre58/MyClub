// -----------------------------------------------------------------------
// <copyright file="ReplaceStageManualEntries.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: replace stage manual entries (manual population producers).
/// Syncs runtime <see cref="Stage.CompositionEntries"/> by diff — does not wipe Apply resolutions.
/// </summary>
public static class ReplaceStageManualEntries
{
    /// <summary>
    /// Replaces manual entries. Each identity must belong to the competition.
    /// Partial sets are allowed (Draft-persistable).
    /// </summary>
    public static void Execute(
        Stage stage,
        StageDraws draws,
        Competition competition,
        IReadOnlyList<EntryId> entryIds,
        IClock clock,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match>? stageMatches = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(entryIds);
        ArgumentNullException.ThrowIfNull(clock);

        foreach (var entryId in entryIds)
        {
            _ = competition.GetEntry(entryId);
        }

        StructureOperationalExitEditGuard.Ensure(stage, stageMatches ?? [], "Manual entries");
        StructureReadyConsumerFeedGate.EnsureManualEntriesReplaceAllowed(stage, entryIds, competitionStages);

        StructureAppliedDrawPoolChangeGate.EnsurePoolChangeAllowed(stage, draws, entryIds);

        var snapshots = MaterializedParticipantSnapshots.FromMatches(stageMatches ?? []);
        stage.ReplaceManualEntries(entryIds, clock, snapshots);
    }
}
