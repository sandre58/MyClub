// -----------------------------------------------------------------------
// <copyright file="Stage.Resolution.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Stage
{
    /// <summary>
    /// Adds a positional slot. Draft only.
    /// </summary>
    /// <param name="slotKey">Business slot key unique within the stage.</param>
    /// <returns>The created slot.</returns>
    public Slot AddSlot(SlotKey slotKey)
    {
        EnsureStructureMutable();

        var key = SlotKey.Create(slotKey).Value;
        if (_slots.Any(s => string.Equals(s.SlotKey, key, StringComparison.Ordinal)))
        {
            throw new DomainException(
                $"Slot key '{key}' already exists.",
                StageErrorCodes.DuplicateSlotKey);
        }

        var slot = new Slot(key);
        if (CupShape is not null)
        {
            slot.AssignEntryUniquenessGroup(CupTreeSlotOccupancyRound.ResolveGroup(key));
        }

        _slots.Add(slot);
        InvalidateLookupCaches();
        return slot;
    }

    /// <summary>
    /// Removes a slot when it is not referenced by direct assignment, local progression,
    /// local qualification, fixture slots, or a bracket pair.
    /// </summary>
    /// <param name="slotKey">The slot key to remove.</param>
    /// <param name="competitionStages">Sibling stages whose outbound progression may reference this slot.</param>
    public void RemoveSlot(SlotKey slotKey, IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);
        EnsureStructureMutable();

        var key = SlotKey.Create(slotKey).Value;
        EnsureInboundProgressionContextComplete(key, competitionStages);
        var slot = FindSlot(key)
                   ?? throw StageErrors.SlotNotFound(key);

        if (_directAssignments.Any(a => string.Equals(a.SlotKey, key, StringComparison.Ordinal)))
        {
            throw new DomainException(
                $"Slot '{key}' is referenced by a direct assignment.",
                StageErrorCodes.SlotReferenced);
        }

        if (IsSlotFedByLocalProgression(key)
            || IsSlotReferencedByFixture(key)
            || IsSlotReferencedByBracketPair(key)
            || IsSlotReferencedByInboundProgression(key, competitionStages))
        {
            throw new DomainException(
                $"Slot '{key}' is still referenced.",
                StageErrorCodes.SlotReferenced);
        }

        _slots.Remove(slot);
        _inboundProgressionSourceStageIds.Remove(key);
        InvalidateLookupCaches();
    }

    /// <summary>
    /// Removes a slot during a structure rebuild after clearing inbound progression targets.
    /// </summary>
    /// <param name="slotKey">The slot key to remove.</param>
    /// <param name="competitionStages">All competition stages loaded for the rebuild.</param>
    /// <param name="clock">Clock for domain events.</param>
    internal void RemoveSlotForStructureRebuild(
        SlotKey slotKey,
        IReadOnlyList<Stage> competitionStages,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(clock);
        ClearInboundProgressionSlotTargets(slotKey, competitionStages, clock);
        RemoveSlotAfterInboundTargetsCleared(slotKey, competitionStages);
    }

    internal void RemoveSlotAfterInboundTargetsCleared(
        SlotKey slotKey,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);

        var key = SlotKey.Create(slotKey).Value;
        EnsureInboundProgressionContextComplete(key, competitionStages);
        var slot = FindSlot(key)
                   ?? throw StageErrors.SlotNotFound(key);

        if (_directAssignments.Any(a => string.Equals(a.SlotKey, key, StringComparison.Ordinal)))
        {
            throw new DomainException(
                $"Slot '{key}' is referenced by a direct assignment.",
                StageErrorCodes.SlotReferenced);
        }

        if (IsSlotFedByLocalProgression(key)
            || IsSlotReferencedByFixture(key)
            || IsSlotReferencedByBracketPair(key)
            || IsSlotReferencedByInboundProgression(key, competitionStages))
        {
            throw new DomainException(
                $"Slot '{key}' is still referenced.",
                StageErrorCodes.SlotReferenced);
        }

        _slots.Remove(slot);
        _inboundProgressionSourceStageIds.Remove(key);
        InvalidateLookupCaches();
    }

    private void RestorePreservedDirectAssignments(List<DirectAssignment> preservedAssignments)
    {
        foreach (var assignment in preservedAssignments)
        {
            var slot = FindSlot(assignment.SlotKey)
                       ?? throw StageErrors.SlotNotFound(assignment.SlotKey);
            var existingIndex = _directAssignments.FindIndex(a =>
                string.Equals(a.SlotKey, assignment.SlotKey, StringComparison.Ordinal));
            if (existingIndex >= 0)
            {
                _directAssignments[existingIndex] = assignment;
            }
            else
            {
                _directAssignments.Add(assignment);
            }

            slot.SetEntry(assignment.EntryId, ResolutionProvenance.Directe(assignment.SlotKey, assignment.EntryId));
        }

        if (preservedAssignments.Count > 0)
        {
            InvalidateLookupCaches();
        }
    }

    /// <summary>
    /// Adds a resolved entry to the phase population from progression.
    /// Does not touch slots or <see cref="DirectAssignment"/>. Idempotent when already present.
    /// Allowed under the same mutability as dynamic slot resolution (Draft/Ready/Running/Suspended).
    /// </summary>
    /// <param name="entryId">Resolved competition entry.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="provenance">Resolution provenance witness for this Apply.</param>
    public void AddResolvedPopulationEntry(
        EntryId entryId,
        IClock clock,
        ResolutionProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(provenance);
        EnsureResolutionMutable();

        var existingIndex = _compositionEntries.FindIndex(entry => entry.EntryId.Equals(entryId));
        if (existingIndex >= 0)
        {
            _compositionEntries[existingIndex] =
                _compositionEntries[existingIndex].WithResolutionProvenance(provenance);
            return;
        }

        _compositionEntries.Add(new CompositionEntry(entryId).WithResolutionProvenance(provenance));
        Raise(new StageCompositionEntriesReplaced(Id, clock));
    }

    /// <summary>
    /// Removes one resolved population entry. Affectation authoring is left untouched.
    /// Allowed under the same mutability as dynamic resolution.
    /// </summary>
    /// <param name="entryId">Entry that leaves the population.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="materializedParticipants">Attached matches used to refuse a withdrawal that would leave a produced match.</param>
    public void RemoveResolvedPopulationEntry(
        EntryId entryId,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (_compositionEntries.All(entry => !entry.EntryId.Equals(entryId))
            && _groups.All(group => !group.Contains(entryId)))
        {
            return;
        }

        EnsureResolutionMutable();
        ClearMembershipOnWithdrawal(entryId, materializedParticipants ?? []);
        if (_compositionEntries.RemoveAll(entry => entry.EntryId.Equals(entryId)) > 0)
        {
            Raise(new StageCompositionEntriesReplaced(Id, clock));
        }
    }

    /// <summary>
    /// Removes a dynamically resolved group member and its resolution provenance.
    /// Allowed under the same mutability as dynamic resolution.
    /// </summary>
    /// <param name="groupId">Group that currently holds the entry.</param>
    /// <param name="entryId">Entry that leaves the group.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none).
    /// </param>
    public void RemoveResolvedGroupEntry(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        EnsureResolutionMutable();
        var group = FindGroup(groupId)
                    ?? throw new DomainException($"Group '{groupId}' was not found.", StageErrorCodes.GroupNotFound);
        if (!group.Contains(entryId))
        {
            _groupResolutionProvenances.RemoveAll(row =>
                row.GroupId.Equals(groupId) && row.EntryId.Equals(entryId));
            return;
        }

        MaterializedOpponentCoherence.EnsureEntryNotBoundToAttachedMatch(
            this,
            entryId,
            materializedParticipants ?? []);

        group.Remove(entryId);
        _groupResolutionProvenances.RemoveAll(row =>
            row.GroupId.Equals(groupId) && row.EntryId.Equals(entryId));
    }

    /// <summary>
    /// Adds a resolved population entry without provenance (legacy test/helper path — prefer the overload with
    /// provenance).
    /// </summary>
    public void AddResolvedPopulationEntry(EntryId entryId, IClock clock) =>
        AddResolvedPopulationEntry(entryId, clock, ResolutionProvenance.NonVerifiee());

    /// <summary>
    /// Records ForForm Apply provenance (path → entry). Upserts by fingerprint — idempotent rejeu.
    /// Does not address RosterPlace. Allowed under the same mutability as population resolution.
    /// </summary>
    /// <param name="pathFingerprint">Stable ForForm path key (<see cref="FormPathResolutionKey"/>).</param>
    /// <param name="entryId">Materialised entry.</param>
    public void RecordFormPathResolution(string pathFingerprint, EntryId entryId)
    {
        EnsureResolutionMutable();

        var existingIndex = _formPathResolutions.FindIndex(r => r.PathFingerprint == pathFingerprint);
        if (existingIndex >= 0)
        {
            if (_formPathResolutions[existingIndex].EntryId.Equals(entryId))
            {
                return;
            }

            _formPathResolutions[existingIndex] = new FormPathResolution(pathFingerprint, entryId);
            return;
        }

        _formPathResolutions.Add(new FormPathResolution(pathFingerprint, entryId));
    }

    /// <summary>
    /// Drops one ForForm or population path witness. Absent fingerprints are ignored.
    /// Allowed under <see cref="EnsureResolutionMutable"/>, including while the phase is Running.
    /// </summary>
    /// <param name="pathFingerprint">Stable path key (<see cref="FormPathResolutionKey"/>).</param>
    public void RemoveFormPathResolution(string pathFingerprint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pathFingerprint);
        EnsureResolutionMutable();
        _formPathResolutions.RemoveAll(resolution => resolution.PathFingerprint == pathFingerprint);
    }

    /// <summary>
    /// Replaces the Affectation authoring set and syncs runtime membership by diff.
    /// Never replaces <see cref="CompositionEntries"/> wholesale — Apply-resolved entries remain.
    /// Allowed in Draft only (structure locked from Ready). Duplicates rejected; order preserved.
    /// </summary>
    /// <param name="entryIds">Authoring entry identities (may be empty to clear Affectation).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none). Required when membership shrinks.
    /// </param>
    public void ReplaceAffectationAuthoring(
        IReadOnlyList<EntryId> entryIds,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(entryIds);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        ApplyAffectationAuthoringReplacement(entryIds, clock, materializedParticipants);
    }

    /// <summary>
    /// Replaces Affectation authoring while <see cref="StageStatus.Draft"/> or <see cref="StageStatus.Ready"/>.
    /// Caller enforces the production freeze. No downstream-consumer exit guard.
    /// </summary>
    /// <param name="entryIds">Authoring entry identities (may be empty to clear Affectation).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none). Required when membership shrinks.
    /// </param>
    public void ReplaceAffectationAuthoringOperationally(
        IReadOnlyList<EntryId> entryIds,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(entryIds);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        ApplyAffectationAuthoringReplacement(entryIds, clock, materializedParticipants);
    }

    private void ApplyAffectationAuthoringReplacement(
        IReadOnlyList<EntryId> entryIds,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants)
    {
        var distinct = new List<EntryId>(entryIds.Count);
        var seen = new HashSet<EntryId>();
        foreach (var entryId in entryIds)
        {
            if (!seen.Add(entryId))
            {
                throw new DomainException(
                    $"Entry '{entryId}' is duplicated in the Affectation authoring set.",
                    StageErrorCodes.DuplicateEntry);
            }

            distinct.Add(entryId);
        }

        if (_affectationAuthoring.Count == distinct.Count
            && _affectationAuthoring.Select(entry => entry.EntryId).SequenceEqual(distinct))
        {
            return;
        }

        var previous = _affectationAuthoring.Select(entry => entry.EntryId).ToHashSet();
        var next = distinct.ToHashSet();
        var withdrawn = previous.Where(id => !next.Contains(id)).ToList();
        var snapshots = materializedParticipants ?? [];
        foreach (var entryId in withdrawn)
        {
            EnsureCompositionWithdrawalAllowed(entryId, snapshots);
        }

        _affectationAuthoring.Clear();
        foreach (var entryId in distinct)
        {
            _affectationAuthoring.Add(new CompositionEntry(entryId));
        }

        Raise(new StageAffectationAuthoringReplaced(Id, clock));

        var compositionChanged = false;
        foreach (var removed in withdrawn)
        {
            if (_compositionEntries.RemoveAll(entry => entry.EntryId.Equals(removed)) > 0)
            {
                compositionChanged = true;
            }

            ClearMembershipOnWithdrawal(removed, snapshots);
        }

        foreach (var added in next.Where(id => !previous.Contains(id)))
        {
            if (_compositionEntries.Any(entry => entry.EntryId.Equals(added)))
            {
                continue;
            }

            _compositionEntries.Add(new CompositionEntry(added));
            compositionChanged = true;
        }

        if (compositionChanged)
        {
            Raise(new StageCompositionEntriesReplaced(Id, clock));
        }
    }

    /// <summary>
    /// Clears Affectation authoring, runtime membership, and ForForm provenances (Structure rebuild).
    /// Draft/Ready only.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="materializedParticipants">Attached matches used to refuse a withdrawal that would leave a produced match.</param>
    public void ClearCompositionEntries(
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var grouped = _groups.SelectMany(group => group.EntryIds).Distinct().ToList();
        if (_affectationAuthoring.Count == 0
            && _compositionEntries.Count == 0
            && _formPathResolutions.Count == 0
            && grouped.Count == 0)
        {
            return;
        }

        EnsureStructureMutable();
        var snapshots = materializedParticipants ?? [];
        foreach (var entryId in grouped)
        {
            EnsureCompositionWithdrawalAllowed(entryId, snapshots);
        }

        foreach (var entryId in grouped)
        {
            ClearMembershipOnWithdrawal(entryId, snapshots);
        }

        var hadAffectation = _affectationAuthoring.Count > 0;
        var hadComposition = _compositionEntries.Count > 0;
        _affectationAuthoring.Clear();
        _compositionEntries.Clear();
        _formPathResolutions.Clear();

        if (hadAffectation)
        {
            Raise(new StageAffectationAuthoringReplaced(Id, clock));
        }

        if (hadComposition)
        {
            Raise(new StageCompositionEntriesReplaced(Id, clock));
        }
    }

    /// <summary>
    /// Removes an entry from Affectation authoring and runtime membership when present
    /// (hard-delete of a competition entry). Drops provenances that pointed at that entry.
    /// </summary>
    /// <remarks>
    /// Definitive deletion of a competition entry is not a composition withdrawal: group membership
    /// is cleared even when qualification or progression sealed the placement, and even when the
    /// entry is only still in a group. Attached-match coherence is not re-checked here; the entry
    /// is leaving the competition.
    /// </remarks>
    /// <param name="entryId">Entry identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void RemoveCompositionEntryIfPresent(EntryId entryId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var hadAffectation = _affectationAuthoring.Any(entry => entry.EntryId.Equals(entryId));
        var hadEntry = _compositionEntries.Any(entry => entry.EntryId.Equals(entryId));
        var hadResolution = _formPathResolutions.Any(resolution => resolution.EntryId.Equals(entryId));
        var owningGroup = _groups.FirstOrDefault(group => group.Contains(entryId));
        if (!hadAffectation && !hadEntry && !hadResolution && owningGroup is null)
        {
            return;
        }

        EnsureStructureMutable();
        if (owningGroup is not null)
        {
            RemoveGroupMembershipIgnoringResolutionGuards(owningGroup.Id, entryId, []);
        }

        _formPathResolutions.RemoveAll(resolution => resolution.EntryId.Equals(entryId));
        if (hadAffectation)
        {
            _affectationAuthoring.RemoveAll(entry => entry.EntryId.Equals(entryId));
            Raise(new StageAffectationAuthoringReplaced(Id, clock));
        }

        if (!hadEntry)
        {
            return;
        }

        _compositionEntries.RemoveAll(entry => entry.EntryId.Equals(entryId));
        Raise(new StageCompositionEntriesReplaced(Id, clock));
    }

    /// <summary>
    /// Assigns an entry directly to a slot (configuration + synchronized resolution).
    /// Requires the entry to already belong to the stage population (no auto-admit).
    /// </summary>
    /// <param name="slotKey">Target slot key.</param>
    /// <param name="entryId">Entry identity.</param>
    /// <param name="competitionStages">Sibling stages for inbound progression feed checks.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none). Required for Cup opponent coherence.
    /// </param>
    public void AssignEntryToSlot(
        SlotKey slotKey,
        EntryId entryId,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);
        EnsureOperationalExitRulesMutable();

        var key = SlotKey.Create(slotKey).Value;
        EnsureCanAssignEntryToSlot(key, entryId, competitionStages);

        var slot = FindSlot(key)!;
        var proposed = MaterializedOpponentCoherence.CopySlotOccupants(this);
        proposed[key] = entryId;
        MaterializedOpponentCoherence.EnsureCupPairsCoherent(
            this,
            proposed,
            materializedParticipants ?? []);

        var existingIndex = _directAssignments.FindIndex(a => string.Equals(a.SlotKey, key, StringComparison.Ordinal));
        var assignment = new DirectAssignment(key, entryId);
        if (existingIndex >= 0)
        {
            _directAssignments[existingIndex] = assignment;
        }
        else
        {
            _directAssignments.Add(assignment);
        }

        slot.SetEntry(entryId, ResolutionProvenance.Directe(key, entryId));
        InvalidateLookupCaches();
        TryRecordSwissRoundOneBye();
    }

    private void EnsureCanAssignEntryToSlot(
        string key,
        EntryId entryId,
        IReadOnlyList<Stage> competitionStages)
    {
        EnsureInboundProgressionContextComplete(key, competitionStages);
        _ = FindSlot(key)
            ?? throw StageErrors.SlotNotFound(key);
        EnsurePlaceableSlotTarget(key);

        if (_compositionEntries.All(entry => !entry.EntryId.Equals(entryId)))
        {
            throw new DomainException(
                $"Entry '{entryId}' is not in the stage population.",
                StageErrorCodes.EntryNotInPopulation);
        }

        if (IsSlotFedByLocalProgression(key) || IsSlotReferencedByInboundProgression(key, competitionStages))
        {
            throw new DomainException(
                $"Slot '{key}' already has a declarative progression feed.",
                StageErrorCodes.SlotFeedConflict);
        }

        if (IsSwiss && IsSlotFedByInboundQualification(key, competitionStages))
        {
            throw new DomainException(
                $"Slot '{key}' already has a declarative qualification feed.",
                StageErrorCodes.SlotFeedConflict);
        }

        var occupyingSlot = _slots.FirstOrDefault(s =>
            s.EntryId is { } occupied
            && occupied.Equals(entryId)
            && SharesEntryUniquenessGroup(s, key));
        if (occupyingSlot is not null && !string.Equals(occupyingSlot.SlotKey, key, StringComparison.Ordinal))
        {
            throw new DomainException(
                $"Entry '{entryId}' already occupies slot '{occupyingSlot.SlotKey}'.",
                StageErrorCodes.DuplicateEntry);
        }
    }

    /// <summary>
    /// Clears a direct assignment and the slot's resolved entry.
    /// </summary>
    /// <param name="slotKey">Target slot key.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none). Required for Cup opponent coherence.
    /// </param>
    public void ClearSlotAssignment(
        SlotKey slotKey,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        EnsureOperationalExitRulesMutable();

        var key = SlotKey.Create(slotKey).Value;
        var slot = FindSlot(key)
                   ?? throw StageErrors.SlotNotFound(key);

        var index = _directAssignments.FindIndex(a => string.Equals(a.SlotKey, key, StringComparison.Ordinal));
        if (index < 0)
        {
            // Direct clear only — do not wipe EntryId resolved by future Appliers / Draw.
            return;
        }

        var proposed = MaterializedOpponentCoherence.CopySlotOccupants(this);
        proposed[key] = null;
        MaterializedOpponentCoherence.EnsureCupPairsCoherent(
            this,
            proposed,
            materializedParticipants ?? []);

        _directAssignments.RemoveAt(index);
        slot.ClearEntry();
        InvalidateLookupCaches();
    }

    /// <summary>
    /// Resolves a slot occupant dynamically without creating or modifying a <see cref="DirectAssignment"/>.
    /// </summary>
    /// <remarks>
    /// Resolution mutation (not structure): allowed in Draft, Ready, Running, and Suspended; forbidden when Completed.
    /// Does not demote Ready to Draft. A DirectAssignment on the target slot yields
    /// <see cref="StageErrorCodes.SlotFeedConflict"/>.
    /// When the entry already occupies another slot of this stage, that slot is cleared and emits its own event.
    /// Validates final simulated BracketPair occupants against attached match participants.
    /// </remarks>
    /// <param name="slotKey">Target slot key.</param>
    /// <param name="entryId">Resolved entry identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="provenance">Resolution provenance witness for this Apply.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none). Required for Cup opponent coherence.
    /// </param>
    public void ApplyResolvedEntry(
        SlotKey slotKey,
        EntryId entryId,
        IClock clock,
        ResolutionProvenance provenance,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(provenance);
        EnsureResolutionMutable();

        var key = SlotKey.Create(slotKey).Value;
        var slot = FindSlot(key)
                   ?? throw StageErrors.SlotNotFound(key);

        if (_directAssignments.Exists(a => string.Equals(a.SlotKey, key, StringComparison.Ordinal)))
        {
            throw new DomainException(
                $"Slot '{key}' is owned by a direct assignment and cannot receive a dynamic resolution.",
                StageErrorCodes.SlotFeedConflict);
        }

        if (slot.EntryId is { } current && current.Equals(entryId))
        {
            slot.SetEntry(entryId, provenance);
            InvalidateLookupCaches();
            TryRecordSwissRoundOneBye();
            return;
        }

        var occupyingSlot = _slots.FirstOrDefault(other =>
            other.EntryId is { } occupied
            && occupied.Equals(entryId)
            && SharesEntryUniquenessGroup(other, key));
        if (occupyingSlot is not null && !string.Equals(occupyingSlot.SlotKey, key, StringComparison.Ordinal))
        {
            if (CupShape is not null || IsSwiss)
            {
                throw new DomainException(
                    $"Entry '{entryId}' already occupies slot '{occupyingSlot.SlotKey}'.",
                    StageErrorCodes.DuplicateEntry);
            }
        }

        var proposed = MaterializedOpponentCoherence.CopySlotOccupants(this);
        if (CupShape is null)
        {
            foreach (var other in _slots)
            {
                if (!ReferenceEquals(other, slot)
                    && other.EntryId is { } occupied
                    && occupied.Equals(entryId)
                    && SharesEntryUniquenessGroup(other, key))
                {
                    proposed[other.SlotKey] = null;
                }
            }
        }

        proposed[key] = entryId;
        MaterializedOpponentCoherence.EnsureCupPairsCoherent(
            this,
            proposed,
            materializedParticipants ?? []);

        if (CupShape is null && !IsSwiss)
        {
            foreach (var other in _slots.Where(other => !ReferenceEquals(other, slot)))
            {
                if (other.EntryId is not { } occupied
                    || !occupied.Equals(entryId)
                    || !SharesEntryUniquenessGroup(other, key))
                {
                    continue;
                }

                other.ClearEntry();
                Raise(new StageSlotOccupantChanged(Id, other.SlotKey, occupied, null, clock));
            }
        }

        var previousEntryId = slot.EntryId;
        slot.SetEntry(entryId, provenance);
        Raise(new StageSlotOccupantChanged(Id, key, previousEntryId, entryId, clock));
        InvalidateLookupCaches();
        TryRecordSwissRoundOneBye();
    }

    /// <summary>
    /// Substitutes the occupant of one case and keeps that case.
    /// A direct assignment or a draw placement is updated in place.
    /// Another case that already holds <paramref name="entryId" /> is refused.
    /// </summary>
    /// <param name="slotKey">Case that keeps its position.</param>
    /// <param name="entryId">Team that takes the case.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="provenance">Provenance written when the case is not a direct assignment or a draw placement.</param>
    /// <param name="materializedParticipants">Attached matches used to refuse a case that already has a match.</param>
    public void ReplaceSlotOccupantKeepingPosition(
        SlotKey slotKey,
        EntryId entryId,
        IClock clock,
        ResolutionProvenance provenance,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(provenance);
        EnsureResolutionMutable();

        var key = SlotKey.Create(slotKey).Value;
        var slot = FindSlot(key)
                   ?? throw StageErrors.SlotNotFound(key);
        if (slot.EntryId is { } current && current.Equals(entryId))
        {
            return;
        }

        var occupyingSlot = _slots.FirstOrDefault(other =>
            other.EntryId is { } occupied
            && occupied.Equals(entryId)
            && !string.Equals(other.SlotKey, key, StringComparison.Ordinal));
        if (occupyingSlot is not null)
        {
            throw new DomainException(
                $"Entry '{entryId}' already occupies slot '{occupyingSlot.SlotKey}'.",
                StageErrorCodes.DuplicateEntry);
        }

        var proposed = MaterializedOpponentCoherence.CopySlotOccupants(this);
        proposed[key] = entryId;
        MaterializedOpponentCoherence.EnsureCupPairsCoherent(
            this,
            proposed,
            materializedParticipants ?? []);

        var directIndex = _directAssignments.FindIndex(assignment =>
            string.Equals(assignment.SlotKey, key, StringComparison.Ordinal));
        var written = directIndex >= 0
            ? ResolutionProvenance.Directe(key, entryId)
            : slot.ResolutionProvenance is { Kind: ResolutionProvenanceKind.Tirage } draw
                ? new ResolutionProvenance(
                    ResolutionProvenanceKind.Tirage,
                    draw.SourcePathId,
                    ResolutionUpstreamFingerprint.ForDrawPlacement(entryId))
                : provenance;
        if (directIndex >= 0)
        {
            _directAssignments[directIndex] = new DirectAssignment(key, entryId);
        }

        var previousEntryId = slot.EntryId;
        slot.SetEntry(entryId, written);
        Raise(new StageSlotOccupantChanged(Id, key, previousEntryId, entryId, clock));
        InvalidateLookupCaches();
        TryRecordSwissRoundOneBye();
    }

    /// <summary>
    /// Resolves a slot occupant without provenance (legacy test/helper path — prefer the overload with provenance).
    /// </summary>
    public void ApplyResolvedEntry(
        SlotKey slotKey,
        EntryId entryId,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants) =>
        ApplyResolvedEntry(slotKey, entryId, clock, ResolutionProvenance.NonVerifiee(), materializedParticipants);

    /// <summary>
    /// Resolves a slot occupant without provenance (legacy test/helper path — prefer the overload with provenance).
    /// </summary>
    public void ApplyResolvedEntry(SlotKey slotKey, EntryId entryId, IClock clock) =>
        ApplyResolvedEntry(slotKey, entryId, clock, ResolutionProvenance.NonVerifiee());

    /// <summary>
    /// Resolves group membership dynamically (Groups A1 Placement) under resolution mutability.
    /// </summary>
    /// <remarks>
    /// Mirrors <see cref="AssignEntryToGroup"/> membership invariants (at most one group per entry;
    /// same-group is a no-op; other-group throws <see cref="StageErrorCodes.DuplicateEntry"/>)
    /// but does <strong>not</strong> require structure mutability and does not demote Ready.
    /// Do not call <see cref="AssignEntryToGroup"/> from Qual/Prog Apply — that path is Draw/structure only.
    /// </remarks>
    /// <param name="groupId">Target group identity.</param>
    /// <param name="entryId">Resolved entry identity.</param>
    /// <param name="provenance">Resolution provenance witness for this Apply.</param>
    /// <param name="materializedParticipants">
    /// Accepted for callers that already hold match snapshots. An add does not rewrite an existing determination.
    /// </param>
    public void ApplyResolvedGroupEntry(
        GroupId groupId,
        EntryId entryId,
        ResolutionProvenance provenance,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(provenance);
        _ = materializedParticipants;
        EnsureResolutionMutable();

        var group = FindGroup(groupId)
                    ?? throw new DomainException($"Group '{groupId}' was not found.", StageErrorCodes.GroupNotFound);

        var owningGroup = _groups.FirstOrDefault(g => g.Contains(entryId));
        if (owningGroup is not null)
        {
            if (owningGroup.Id.Equals(groupId))
            {
                UpsertGroupResolutionProvenance(groupId, entryId, provenance);
                return;
            }

            throw new DomainException(
                $"Entry '{entryId}' is already assigned to another group.",
                StageErrorCodes.DuplicateEntry);
        }

        EnsureGroupHasCapacityForNewMember(group, entryId);
        group.Assign(entryId);
        UpsertGroupResolutionProvenance(groupId, entryId, provenance);
    }

    private void UpsertGroupResolutionProvenance(
        GroupId groupId,
        EntryId entryId,
        ResolutionProvenance provenance)
    {
        var index = _groupResolutionProvenances.FindIndex(row =>
            row.GroupId.Equals(groupId) && row.EntryId.Equals(entryId));
        if (index >= 0)
        {
            _groupResolutionProvenances[index] = new GroupResolutionProvenance(groupId, entryId, provenance);
            return;
        }

        _groupResolutionProvenances.Add(new GroupResolutionProvenance(groupId, entryId, provenance));
    }

    /// <summary>
    /// Writes slot resolution provenance without changing the occupant (historical rattrapage).
    /// </summary>
    public void WriteSlotResolutionProvenance(SlotKey slotKey, ResolutionProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(provenance);
        var key = SlotKey.Create(slotKey).Value;
        var slot = FindSlot(key)
                   ?? throw StageErrors.SlotNotFound(key);
        if (slot.EntryId is not { } occupant)
        {
            return;
        }

        slot.SetEntry(occupant, provenance);
        InvalidateLookupCaches();
    }

    /// <summary>
    /// Writes composition resolution provenance without changing membership (historical rattrapage).
    /// </summary>
    public void WriteCompositionResolutionProvenance(EntryId entryId, ResolutionProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(provenance);
        var index = _compositionEntries.FindIndex(entry => entry.EntryId.Equals(entryId));
        if (index < 0)
        {
            return;
        }

        _compositionEntries[index] = _compositionEntries[index].WithResolutionProvenance(provenance);
    }

    /// <summary>
    /// Writes group resolution provenance without changing membership (historical rattrapage).
    /// </summary>
    public void WriteGroupResolutionProvenance(
        GroupId groupId,
        EntryId entryId,
        ResolutionProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(provenance);
        var group = FindGroup(groupId);
        if (group?.Contains(entryId) != true)
        {
            return;
        }

        UpsertGroupResolutionProvenance(groupId, entryId, provenance);
    }

    /// <summary>
    /// Resolves group membership without provenance (legacy test/helper path — prefer the overload with provenance).
    /// </summary>
    public void ApplyResolvedGroupEntry(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null) =>
        ApplyResolvedGroupEntry(groupId, entryId, ResolutionProvenance.NonVerifiee(), materializedParticipants);

    /// <summary>
    /// Clears a dynamically resolved slot occupant without affecting <see cref="DirectAssignment"/>.
    /// </summary>
    /// <remarks>
    /// Same mutability rules as slot resolution apply. No-op when already vacant.
    /// A DirectAssignment on the target slot yields <see cref="StageErrorCodes.SlotFeedConflict"/>.
    /// </remarks>
    /// <param name="slotKey">Target slot key.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none). Required for Cup opponent coherence.
    /// </param>
    public void ClearResolvedEntry(
        SlotKey slotKey,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureResolutionMutable();

        var key = SlotKey.Create(slotKey).Value;
        var slot = FindSlot(key)
                   ?? throw StageErrors.SlotNotFound(key);

        if (_directAssignments.Exists(a => string.Equals(a.SlotKey, key, StringComparison.Ordinal)))
        {
            throw new DomainException(
                $"Slot '{key}' is owned by a direct assignment and cannot receive a dynamic resolution.",
                StageErrorCodes.SlotFeedConflict);
        }

        if (slot.EntryId is null)
        {
            return;
        }

        var proposed = MaterializedOpponentCoherence.CopySlotOccupants(this);
        proposed[key] = null;
        MaterializedOpponentCoherence.EnsureCupPairsCoherent(
            this,
            proposed,
            materializedParticipants ?? []);

        var previousEntryId = slot.EntryId;
        slot.ClearEntry();
        Raise(new StageSlotOccupantChanged(Id, key, previousEntryId, null, clock));
        InvalidateLookupCaches();
    }

    /// <summary>
    /// Finds a slot by key.
    /// </summary>
    /// <param name="slotKey">The slot key.</param>
    /// <returns>The slot, or <see langword="null" />.</returns>
    public Slot? FindSlot(string? slotKey)
    {
        var key = SlotKey.Create(slotKey ?? string.Empty).Value;
        return SlotsByKey.TryGetValue(key, out var slot) ? slot : null;
    }
}
