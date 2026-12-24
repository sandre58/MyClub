// -----------------------------------------------------------------------
// <copyright file="Stage.ResolutionBatch.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Stage
{
    /// <summary>
    /// Writes a set of resolved replacements at once. Uniqueness, capacity and materialized opponents
    /// are judged on the resulting state only, so teams can exchange places.
    /// </summary>
    /// <param name="batch">Every write to apply on this stage.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="materializedParticipants">Participant snapshots of the matches, already aligned on the resulting state.</param>
    public void ApplyResolvedReplacements(
        ResolvedReplacementBatch batch,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(materializedParticipants);
        EnsureResolutionMutable();

        foreach (var (entryId, provenance) in batch.Population)
        {
            AddResolvedPopulationEntry(entryId, clock, provenance);
        }

        ReplaceFormPathEntries(batch.Substitutions);
        WriteSlotReplacements(batch.Slots, clock, materializedParticipants);
        WriteGroupReplacements(batch.Groups, materializedParticipants);

        foreach (var entryId in batch.Departures)
        {
            if (!IsStillPlaced(entryId))
            {
                RemoveResolvedPopulationEntry(entryId, clock, materializedParticipants);
            }
        }

        RecordSwissRoundOneByeIfEligible();
    }

    private bool IsStillPlaced(EntryId entryId) =>
        _slots.Any(slot => slot.EntryId is { } occupant && occupant.Equals(entryId))
        || _groups.Any(group => group.Contains(entryId))
        || _directAssignments.Any(assignment => assignment.EntryId.Equals(entryId));

    private void ReplaceFormPathEntries(IReadOnlyDictionary<EntryId, EntryId> substitutions)
    {
        // One pass over the stored rows: an exchange must not be applied twice to the same row.
        for (var index = 0; index < _formPathResolutions.Count; index++)
        {
            var row = _formPathResolutions[index];
            if (substitutions.TryGetValue(row.EntryId, out var next))
            {
                _formPathResolutions[index] = new FormPathResolution(row.PathFingerprint, next);
            }
        }
    }

    private void WriteSlotReplacements(
        IReadOnlyList<ResolvedSlotReplacement> replacements,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        if (replacements.Count == 0)
        {
            return;
        }

        var proposed = MaterializedOpponentCoherenceValidator.CopySlotOccupants(this);
        var writes = new List<(Slot Slot, ResolvedSlotReplacement Replacement)>(replacements.Count);
        foreach (var replacement in replacements)
        {
            var key = SlotKey.Create(replacement.SlotKey).Value;
            var slot = FindSlot(key)
                       ?? throw StageErrors.SlotNotFound(key);
            if (!replacement.KeepsPosition
                && _directAssignments.Exists(a => string.Equals(a.SlotKey, key, StringComparison.Ordinal)))
            {
                throw new DomainException(
                    $"Slot '{key}' is owned by a direct assignment and cannot receive a dynamic resolution.",
                    StageErrorCodes.SlotFeedConflict);
            }

            proposed[slot.SlotKey] = replacement.EntryId;
            writes.Add((slot, replacement));
        }

        foreach (var (slot, replacement) in writes)
        {
            var duplicate = _slots.FirstOrDefault(other =>
                !string.Equals(other.SlotKey, slot.SlotKey, StringComparison.Ordinal)
                && proposed.TryGetValue(other.SlotKey, out var occupant)
                && Nullable.Equals(occupant, replacement.EntryId)
                && SharesEntryUniquenessGroup(other, slot.SlotKey));
            if (duplicate is not null)
            {
                throw new DomainException(
                    $"Entry '{replacement.EntryId}' already occupies slot '{duplicate.SlotKey}'.",
                    StageErrorCodes.DuplicateEntry);
            }
        }

        MaterializedOpponentCoherenceValidator.EnsureCupPairsCoherent(this, proposed, materializedParticipants);

        foreach (var (slot, replacement) in writes)
        {
            var provenance = replacement.KeepsPosition ? KeepPosition(slot, replacement) : replacement.Provenance;
            WriteSlotOccupant(slot, replacement.EntryId, provenance, clock);
        }

        InvalidateLookupCaches();
    }

    // The case keeps the way it was filled: a direct assignment or a draw placement is updated in place.
    private ResolutionProvenance KeepPosition(Slot slot, ResolvedSlotReplacement replacement)
    {
        var directIndex = _directAssignments.FindIndex(assignment =>
            string.Equals(assignment.SlotKey, slot.SlotKey, StringComparison.Ordinal));
        if (directIndex < 0)
        {
            return slot.ResolutionProvenance is { Kind: ResolutionProvenanceKind.Draw } draw
                ? new ResolutionProvenance(
                    ResolutionProvenanceKind.Draw,
                    draw.SourcePathId,
                    ResolutionUpstreamFingerprint.ForDrawPlacement(replacement.EntryId))
                : replacement.Provenance;
        }

        _directAssignments[directIndex] = new DirectAssignment(slot.SlotKey, replacement.EntryId);
        return ResolutionProvenance.Direct(slot.SlotKey, replacement.EntryId);
    }

    private void WriteGroupReplacements(
        IReadOnlyList<ResolvedGroupReplacement> replacements,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        var arriving = replacements.Select(row => row.EntryId).ToHashSet();
        foreach (var replacement in replacements)
        {
            if (!arriving.Contains(replacement.PreviousEntryId))
            {
                RemoveResolvedGroupEntry(replacement.GroupId, replacement.PreviousEntryId, materializedParticipants);
                continue;
            }

            // The team stays in a group of this batch: its matches already follow its new group.
            _groupResolutionProvenances.RemoveAll(row =>
                row.GroupId.Equals(replacement.GroupId) && row.EntryId.Equals(replacement.PreviousEntryId));
            if (!replacements.Any(row =>
                    row.GroupId.Equals(replacement.GroupId) && row.EntryId.Equals(replacement.PreviousEntryId)))
            {
                FindGroup(replacement.GroupId)?.Remove(replacement.PreviousEntryId);
            }
        }

        foreach (var replacement in replacements)
        {
            ApplyResolvedGroupEntry(replacement.GroupId, replacement.EntryId, replacement.Provenance);
        }
    }
}
