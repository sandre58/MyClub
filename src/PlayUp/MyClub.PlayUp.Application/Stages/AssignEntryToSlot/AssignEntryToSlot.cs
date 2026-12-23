// -----------------------------------------------------------------------
// <copyright file="AssignEntryToSlot.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: assign an entry to a Cup slot via <see cref="DirectAssignment"/>.
/// </summary>
public static class AssignEntryToSlot
{
    /// <summary>
    /// Pins <paramref name="entryId" /> on <paramref name="slotKey" /> when the resolved occupant
    /// is still <paramref name="expectedEntryId" />. Returns <see langword="false" /> when the
    /// requested entry is already that occupant (no persistence).
    /// </summary>
    /// <remarks>
    /// A stale expectation is refused before placement guards, including an Applied draw gate.
    /// </remarks>
    public static bool Execute(
        Stage stage,
        StageDraws draws,
        string slotKey,
        EntryId entryId,
        EntryId? expectedEntryId,
        Competition competition,
        IReadOnlyList<Stage> competitionStages,
        IClock clock,
        IReadOnlyList<Match>? stageMatches = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(clock);

        if (string.IsNullOrWhiteSpace(slotKey))
        {
            throw new ApplicationFailureException(
                "Slot key must be non-empty.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        var slot = stage.FindSlot(slotKey)
                   ?? throw new DomainException(
                       $"Slot '{slotKey}' was not found.",
                       StageErrorCodes.SlotNotFound);

        if (slot.EntryId != expectedEntryId)
        {
            throw new ApplicationFailureException(
                "The expected slot occupant is no longer current.",
                ApplicationErrorCodes.SlotAssignmentStale);
        }

        if (slot.EntryId == entryId)
        {
            return false;
        }

        StructureOperationalExitEditGuard.Ensure(stage, stageMatches ?? [], "Slot assignment");
        StructureAppliedDrawSlotPlacementGate.EnsureAssignAllowed(stage, draws, slotKey, entryId);

        if (!stage.IsPlaceableSlot(slot.SlotKey))
        {
            throw new DomainException(
                $"Slot '{slot.SlotKey}' is not a placeable cup slot.",
                StageErrorCodes.CupBeyondEntryRoundSlot);
        }

        var proposedOccupants = MaterializedOpponentCoherenceValidator.CopySlotOccupants(stage);
        proposedOccupants[slot.SlotKey] = entryId;
        MaterializedOpponentCoherenceValidator.EnsureCupPairsCoherent(
            stage,
            proposedOccupants,
            MaterializedParticipantSnapshots.FromMatches(stageMatches ?? []));

        if (stageMatches is not null)
        {
            DeferredMatchParticipantFill.EnsureSlotMatchesAllowManualPlacement(
                stage,
                slotKey,
                entryId,
                stageMatches);
        }

        var inboundFeeds = CompetitionStructure.Create(competition, competitionStages)
            .GetInboundFeedsFor(stage.Id);
        stage.AssignEntryToSlot(
            slotKey,
            entryId,
            inboundFeeds,
            clock,
            MaterializedParticipantSnapshots.FromMatches(stageMatches ?? []));

        if (stageMatches is not null)
        {
            DeferredMatchParticipantFill.FillSlot(stage, slotKey, entryId, stageMatches, clock);
        }

        return true;
    }
}
