// -----------------------------------------------------------------------
// <copyright file="Stage.Groups.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Stage
{
    /// <summary>
    /// Default capacity used when a caller adds the first group without an explicit capacity.
    /// </summary>
    public const int DefaultUniformGroupCapacity = 4;

    /// <summary>
    /// Counts every stored member, including one that is no longer in the composition.
    /// Policy-4 withdrawal removes that membership; a leftover member still occupies a place.
    /// Readiness counts only members that are still in the composition.
    /// </summary>
    private static void EnsureGroupHasCapacityForNewMember(Group group, EntryId entryId)
    {
        var capacity = group.Capacity;
        var current = group.EntryIds.Count;
        if (group.Contains(entryId))
        {
            return;
        }

        if (current >= capacity)
        {
            throw new DomainException(
                $"Group '{group.Id}' already has {capacity} entries.",
                StageErrorCodes.GroupFull);
        }
    }

    private static string? FindGroupCapacityRefusal(
        Group group,
        EntryId? entryId,
        int? projectedMemberCount = null)
    {
        if (entryId is { } known && group.Contains(known))
        {
            return null;
        }

        var count = projectedMemberCount ?? group.EntryIds.Count;
        return count >= group.Capacity ? StageErrorCodes.GroupFull : null;
    }

    /// <summary>
    /// Gets a group by identity.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <returns>The group.</returns>
    public Group GetGroup(GroupId groupId) =>
        _groups.FirstOrDefault(g => g.Id.Equals(groupId))
        ?? throw new DomainException($"Group '{groupId}' was not found.", StageErrorCodes.GroupNotFound);

    /// <summary>
    /// Finds a group by identity, if any.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <returns>The group, or <see langword="null" />.</returns>
    public Group? FindGroup(GroupId groupId) =>
        _groups.FirstOrDefault(g => g.Id.Equals(groupId));

    /// <summary>
    /// Determines whether a group is present.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <returns><see langword="true" /> if present; otherwise, <see langword="false" />.</returns>
    public bool HasGroup(GroupId groupId) => FindGroup(groupId) is not null;

    /// <summary>
    /// Sets every group's capacity to the same value. Draft only.
    /// Independent of <see cref="ReplaceDrawRules"/> — clearing Draw does not change group capacity.
    /// </summary>
    /// <param name="placesPerGroup">Uniform capacity (≥ 2).</param>
    public void SetPlacesPerGroup(int placesPerGroup)
    {
        EnsureStructureMutable();

        if (placesPerGroup < Group.MinimumCapacity)
        {
            throw new DomainException(
                "Places per group must be at least 2.",
                StageErrorCodes.GroupConfigurationInvalid);
        }

        if (_groups.Count == 0)
        {
            throw new DomainException(
                "Places per group requires at least one group.",
                StageErrorCodes.PlacesPerGroupNotApplicable);
        }

        foreach (var group in _groups)
        {
            group.SetCapacity(placesPerGroup);
        }
    }

    /// <summary>
    /// Adds a group to the stage with an explicit capacity.
    /// </summary>
    /// <param name="name">The group name.</param>
    /// <param name="capacity">Declared seat capacity (≥ 2).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created group.</returns>
    public Group AddGroup(string name, int capacity, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        EnsureCanAddGroup();

        var group = new Group(GroupId.New(), name, capacity);
        _groups.Add(group);
        Raise(new StageGroupAdded(Id, group.Id, clock));
        return group;
    }

    /// <summary>
    /// Adds a group using the shared capacity of existing groups.
    /// </summary>
    /// <param name="name">The group name.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created group.</returns>
    /// <remarks>
    /// When the stage has no groups yet, or capacities already differ, callers must pass an explicit capacity.
    /// </remarks>
    public Group AddGroup(string name, IClock clock) =>
        _groups.Count == 0
            ? AddGroup(name, DefaultUniformGroupCapacity, clock)
            : UniformGroupCapacity is not { } capacity
                ? throw new DomainException(
                    "Adding a group requires an explicit capacity when group capacities already differ.",
                    StageErrorCodes.GroupCapacityRequired)
                : AddGroup(name, capacity, clock);

    /// <summary>
    /// Changes one group's declared capacity. Allowed in Draft and Ready before matches exist in the group.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="capacity">The new capacity (≥ 2).</param>
    /// <param name="pendingInboundFeeds">Unresolved qualification/progression feeds reserved on this group.</param>
    /// <param name="materializedParticipants">Match snapshots used to detect matches attached to the group.</param>
    /// <param name="appliedDrawExists">Whether an applied draw currently occupies the stage.</param>
    public void SetGroupCapacity(
        GroupId groupId,
        int capacity,
        int pendingInboundFeeds,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null,
        bool appliedDrawExists = false)
    {
        if (!Capabilities.CanEditOperationalAuthoring)
        {
            throw new DomainException(
                $"Group capacity cannot be modified when status is '{Status}'.",
                StageErrorCodes.StructureLocked);
        }

        if (capacity < Group.MinimumCapacity)
        {
            throw new DomainException(
                "Group capacity must be at least 2.",
                StageErrorCodes.GroupConfigurationInvalid);
        }

        if (appliedDrawExists)
        {
            throw new DomainException(
                "Group capacity cannot be modified after a draw has been applied.",
                StageErrorCodes.GroupCapacityLockedByAppliedDraw);
        }

        var group = GetGroup(groupId);
        if (TargetGroupHasAttachedMatch(groupId, materializedParticipants ?? []))
        {
            throw new DomainException(
                $"Cannot change capacity of group '{groupId}': that group already has an attached match.",
                StageErrorCodes.GroupCapacityLockedByGroupMatches);
        }

        var occupied = group.EntryIds.Count;
        if (capacity < occupied)
        {
            throw new DomainException(
                $"Group '{groupId}' already has {occupied} assigned entries.",
                StageErrorCodes.GroupCapacityBelowAssignedEntries);
        }

        var reserved = occupied + Math.Max(0, pendingInboundFeeds);
        if (capacity < reserved)
        {
            throw new DomainException(
                $"Group '{groupId}' already has {occupied} assigned entries and {pendingInboundFeeds} reserved inbound feeds.",
                StageErrorCodes.GroupCapacityBelowReservedSeats);
        }

        group.SetCapacity(capacity);
    }

    /// <summary>
    /// Removes a group from the stage.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void RemoveGroup(GroupId groupId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();

        var group = GetGroup(groupId);
        _groups.Remove(group);
        Raise(new StageGroupRemoved(Id, groupId, clock));
    }

    /// <summary>
    /// Renames a group. No-op when the normalized name is unchanged.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="name">The new name.</param>
    public void RenameGroup(GroupId groupId, string name)
    {
        EnsureStructureMutable();
        GetGroup(groupId).Rename(name);
    }

    /// <summary>
    /// Assigns an entry to a group. Application validates that the entry belongs to the competition.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryId">The entry identity.</param>
    /// <param name="materializedParticipants">
    /// Accepted for callers that already hold match snapshots. An add does not rewrite an existing determination.
    /// </param>
    public void AssignEntryToGroup(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        if (EvaluateGroupAssign(groupId, entryId, GroupAssignMode.Draw, materializedParticipants) is { } refusal)
        {
            refusal.Throw();
        }

        var owningGroup = _groups.FirstOrDefault(g => g.Contains(entryId));
        if (owningGroup?.Id.Equals(groupId) == true)
        {
            return;
        }

        GetGroup(groupId).Assign(entryId);
    }

    /// <summary>
    /// Manual assignment: the entry must already belong to the phase composition.
    /// Draw apply keeps calling <see cref="AssignEntryToGroup"/>, which does not repeat this check.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryId">The entry identity.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none).
    /// </param>
    public void AssignManualEntryToGroup(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        if (EvaluateGroupAssign(groupId, entryId, GroupAssignMode.Manual, materializedParticipants) is { } refusal)
        {
            refusal.Throw();
        }

        var owningGroup = _groups.FirstOrDefault(group => group.Contains(entryId));
        if (owningGroup?.Id.Equals(groupId) == true)
        {
            return;
        }

        GetGroup(groupId).Assign(entryId);
    }

    /// <summary>
    /// Replaces the occupant of a group seat with another entry. The seat index is kept.
    /// The occupant loses resolution provenance. The replacement receives none.
    /// Same member, or an absent occupant whose replacement is already in the group, is a no-op.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="currentEntryId">The occupant.</param>
    /// <param name="replacementEntryId">The entry that takes the seat.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none).
    /// </param>
    public void ReplaceManualEntryInGroup(
        GroupId groupId,
        EntryId currentEntryId,
        EntryId replacementEntryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        if (EvaluateGroupReplace(groupId, currentEntryId, replacementEntryId, materializedParticipants) is { } refusal)
        {
            refusal.Throw();
        }

        var group = FindGroup(groupId);
        if (group?.Contains(currentEntryId) == true
            && currentEntryId.Equals(replacementEntryId))
        {
            return;
        }

        if (group?.Contains(currentEntryId) == false
            && group.Contains(replacementEntryId))
        {
            return;
        }

        var target = GetGroup(groupId);
        target.Replace(currentEntryId, replacementEntryId);
        RemoveGroupResolutionProvenanceIfPresent(groupId, currentEntryId);
    }

    /// <summary>
    /// Places every entry in <paramref name="entryIds" /> at the end of the group, in list order.
    /// An entry already in the group is skipped and does not consume a place.
    /// Validates the whole list before any membership change.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryIds">Entries in the order they should be appended.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none).
    /// </param>
    public void AssignManualEntriesToGroup(
        GroupId groupId,
        IReadOnlyList<EntryId> entryIds,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(entryIds);
        if (!Capabilities.CanEditOperationalAuthoring)
        {
            throw new DomainException(
                $"Operational structure authoring cannot be modified when status is '{Status}'.",
                StageErrorCodes.StructureLocked);
        }

        var group = FindGroup(groupId)
                    ?? throw new DomainException(
                        $"Group '{groupId}' was not found.",
                        StageErrorCodes.GroupNotFound);
        if (group.Capacity < Group.MinimumCapacity)
        {
            throw new DomainException(
                "A group lot requires a group capacity of at least 2.",
                StageErrorCodes.GroupConfigurationInvalid);
        }

        var simulated = group.EntryIds.Count;
        var accepted = new List<EntryId>();
        foreach (var entryId in entryIds)
        {
            if (group.Contains(entryId) || accepted.Contains(entryId))
            {
                if (EvaluateGroupAssign(
                        groupId,
                        entryId,
                        GroupAssignMode.Manual,
                        materializedParticipants,
                        ignoreCapacity: true) is { } presentRefusal)
                {
                    presentRefusal.Throw();
                }

                continue;
            }

            if (EvaluateGroupAssign(
                    groupId,
                    entryId,
                    GroupAssignMode.Manual,
                    materializedParticipants,
                    simulated) is { } refusal)
            {
                refusal.Throw();
            }

            accepted.Add(entryId);
            simulated++;
        }

        foreach (var entryId in accepted)
        {
            GetGroup(groupId).Assign(entryId);
        }
    }

    /// <summary>
    /// Replaces the whole group membership with <paramref name="ordered" />.
    /// Resolution provenance is cleared for removed entries. Caller has already evaluated every guard.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="ordered">Members in their final order.</param>
    public void ApplyManualGroupMembership(GroupId groupId, IReadOnlyList<EntryId> ordered)
    {
        ArgumentNullException.ThrowIfNull(ordered);
        var group = GetGroup(groupId);
        var next = ordered.ToHashSet();
        foreach (var entryId in group.EntryIds)
        {
            if (!next.Contains(entryId))
            {
                RemoveGroupResolutionProvenanceIfPresent(groupId, entryId);
            }
        }

        group.ReplaceMembership(ordered);
    }

    /// <summary>
    /// Gets the first refusal code of a manual group assignment, or <see langword="null" /> when it would succeed.
    /// A same-group membership is a success. Does not mutate and does not throw.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryId">The entry identity.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none).
    /// </param>
    /// <param name="projectedMemberCount">
    /// Member count used for the capacity check instead of the current group size.
    /// Ignored when the entry is already in the group.
    /// </param>
    /// <param name="ignoreCapacity">
    /// Skips <see cref="StageErrorCodes.GroupFull"/>. Used by a seat replacement, which does not consume a place.
    /// </param>
    /// <returns>The domain refusal code, or <see langword="null" />.</returns>
    public string? FindManualAssignRefusal(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null,
        int? projectedMemberCount = null,
        bool ignoreCapacity = false) =>
        EvaluateGroupAssign(
            groupId,
            entryId,
            GroupAssignMode.Manual,
            materializedParticipants,
            projectedMemberCount,
            ignoreCapacity)?.Code;

    /// <summary>
    /// Gets the first refusal of a group assignment, or <see langword="null"/> when it would succeed.
    /// Lifecycle is evaluated first. A same-group membership is a success after the lifecycle check.
    /// When <paramref name="entryId"/> is <see langword="null"/>, entry-specific checks are skipped.
    /// Does not mutate.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryId">The entry identity, or <see langword="null"/> for an empty-seat query.</param>
    /// <param name="mode">Manual placement or draw apply.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none).
    /// </param>
    /// <param name="projectedMemberCount">
    /// Member count used for the capacity check instead of the current group size.
    /// Ignored when the entry is already in the group.
    /// </param>
    /// <param name="ignoreCapacity">
    /// Skips <see cref="StageErrorCodes.GroupFull"/>. Used by a seat replacement, which does not consume a place.
    /// </param>
    /// <returns>The refusal, or <see langword="null"/>.</returns>
    public StageRefusal? EvaluateGroupAssign(
        GroupId groupId,
        EntryId? entryId,
        GroupAssignMode mode,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null,
        int? projectedMemberCount = null,
        bool ignoreCapacity = false)
    {
        if (!Capabilities.CanEditOperationalAuthoring)
        {
            return StructureLockedRefusal();
        }

        if (entryId is { } known)
        {
            if (mode == GroupAssignMode.Manual
                && _compositionEntries.All(entry => !entry.EntryId.Equals(known)))
            {
                return new StageRefusal(
                    StageErrorCodes.GroupAssignmentEntryNotInComposition,
                    ManualAssignRefusalMessage(
                        StageErrorCodes.GroupAssignmentEntryNotInComposition,
                        groupId,
                        known));
            }

            var owningGroup = _groups.FirstOrDefault(group => group.Contains(known));
            if (owningGroup?.Id.Equals(groupId) == true)
            {
                return null;
            }

            if (mode == GroupAssignMode.Manual
                && TargetGroupHasAttachedMatch(groupId, materializedParticipants ?? []))
            {
                return new StageRefusal(
                    StageErrorCodes.GroupAssignLockedByGroupMatches,
                    ManualAssignRefusalMessage(
                        StageErrorCodes.GroupAssignLockedByGroupMatches,
                        groupId,
                        known));
            }

            if (HasQualificationOrProgressionGroupPlacement(known))
            {
                return new StageRefusal(
                    StageErrorCodes.GroupPlacementResolutionLocked,
                    ManualAssignRefusalMessage(
                        StageErrorCodes.GroupPlacementResolutionLocked,
                        groupId,
                        known));
            }

            if (owningGroup is not null)
            {
                return new StageRefusal(
                    StageErrorCodes.DuplicateEntry,
                    ManualAssignRefusalMessage(StageErrorCodes.DuplicateEntry, groupId, known));
            }
        }
        else if (mode == GroupAssignMode.Manual
                 && TargetGroupHasAttachedMatch(groupId, materializedParticipants ?? []))
        {
            return new StageRefusal(
                StageErrorCodes.GroupAssignLockedByGroupMatches,
                ManualAssignRefusalMessage(
                    StageErrorCodes.GroupAssignLockedByGroupMatches,
                    groupId,
                    EntryId.New()));
        }

        var group = FindGroup(groupId);
        if (group is null)
        {
            return new StageRefusal(
                StageErrorCodes.GroupNotFound,
                $"Group '{groupId}' was not found.");
        }

        if (ignoreCapacity)
        {
            return null;
        }

        if (FindGroupCapacityRefusal(group, entryId, projectedMemberCount) is not { } full)
        {
            return null;
        }

        var message = entryId is { } refused
            ? ManualAssignRefusalMessage(full, groupId, refused)
            : $"Group '{groupId}' already has its declared capacity of entries.";
        return new StageRefusal(full, message);
    }

    /// <summary>
    /// Gets the lifecycle refusal for manual group placement, or <see langword="null" /> in Draft and Ready.
    /// Does not mutate. Same check as <see cref="StageCapabilities.CanEditOperationalAuthoring"/>.
    /// </summary>
    /// <returns><see cref="StageErrorCodes.StructureLocked"/>, or <see langword="null" />.</returns>
    public string? FindManualPlacementLifecycleRefusal() =>
        Capabilities.CanEditOperationalAuthoring ? null : StageErrorCodes.StructureLocked;

    /// <summary>
    /// Gets the refusal of an empty seat when the entry that would be placed is not known.
    /// Covers the target-group match, the lifecycle, a missing group, and capacity.
    /// Entry-specific checks are skipped. Does not mutate.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none).
    /// </param>
    /// <returns>The domain refusal code, or <see langword="null" />.</returns>
    public string? FindManualAssignSeatRefusal(
        GroupId groupId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null) =>
        EvaluateGroupAssign(groupId, entryId: null, GroupAssignMode.Manual, materializedParticipants)?.Code;

    /// <summary>
    /// Removes an entry from a group.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryId">The entry identity.</param>
    /// <param name="materializedParticipants">
    /// Accepted for callers that already hold match snapshots. Manual clear refuses when the stage
    /// has any attached match, so the snapshots are not used to attribute that match.
    /// </param>
    public void RemoveEntryFromGroup(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        _ = materializedParticipants;
        if (EvaluateGroupClear(groupId, entryId) is { } refusal)
        {
            refusal.Throw();
        }

        var group = GetGroup(groupId);
        group.Remove(entryId);
        RemoveGroupResolutionProvenanceIfPresent(groupId, entryId);
    }

    /// <summary>
    /// Gets the first refusal code of a manual group clear, or <see langword="null" /> when it would succeed.
    /// Does not mutate and does not throw.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryId">The entry identity.</param>
    /// <returns>The domain refusal code, or <see langword="null" />.</returns>
    public string? FindManualClearRefusal(GroupId groupId, EntryId entryId) =>
        EvaluateGroupClear(groupId, entryId)?.Code;

    /// <summary>
    /// Gets the first refusal of a manual group clear, or <see langword="null"/> when it would succeed.
    /// Lifecycle is evaluated first. Does not mutate.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryId">The entry identity.</param>
    /// <returns>The refusal, or <see langword="null"/>.</returns>
    public StageRefusal? EvaluateGroupClear(GroupId groupId, EntryId entryId)
    {
        if (!Capabilities.CanEditOperationalAuthoring)
        {
            return StructureLockedRefusal();
        }

        var group = FindGroup(groupId);
        if (group is null)
        {
            return new StageRefusal(
                StageErrorCodes.GroupNotFound,
                ManualClearRefusalMessage(StageErrorCodes.GroupNotFound, groupId, entryId));
        }

        if (!group.Contains(entryId))
        {
            return new StageRefusal(
                StageErrorCodes.EntryNotFound,
                ManualClearRefusalMessage(StageErrorCodes.EntryNotFound, groupId, entryId));
        }

        if (_groupResolutionProvenances.Any(row =>
                row.GroupId.Equals(groupId)
                && row.EntryId.Equals(entryId)
                && row.ProvenanceKind is ResolutionProvenanceKind.Qualification
                    or ResolutionProvenanceKind.Progression))
        {
            return new StageRefusal(
                StageErrorCodes.GroupPlacementResolutionLocked,
                ManualClearRefusalMessage(StageErrorCodes.GroupPlacementResolutionLocked, groupId, entryId));
        }

        return StageHasAttachedMatch()
            ? new StageRefusal(
                StageErrorCodes.GroupClearLockedByStageMatches,
                ManualClearRefusalMessage(StageErrorCodes.GroupClearLockedByStageMatches, groupId, entryId))
            : null;
    }

    /// <summary>
    /// Gets the first refusal of a manual group seat replacement, or <see langword="null"/> when it would succeed.
    /// Lifecycle is evaluated first. Does not mutate.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="currentEntryId">The occupant.</param>
    /// <param name="replacementEntryId">The entry that takes the seat.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none).
    /// </param>
    /// <returns>The refusal, or <see langword="null"/>.</returns>
    public StageRefusal? EvaluateGroupReplace(
        GroupId groupId,
        EntryId currentEntryId,
        EntryId replacementEntryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        if (!Capabilities.CanEditOperationalAuthoring)
        {
            return StructureLockedRefusal();
        }

        var group = FindGroup(groupId);
        if (group?.Contains(currentEntryId) == false
            && group.Contains(replacementEntryId))
        {
            return null;
        }

        if (EvaluateGroupClear(groupId, currentEntryId) is { } clear)
        {
            return clear;
        }

        if (EvaluateGroupAssign(
                groupId,
                replacementEntryId,
                GroupAssignMode.Manual,
                materializedParticipants,
                ignoreCapacity: true) is { } incoming)
        {
            return incoming;
        }

        if (group?.Contains(replacementEntryId) == true
            && !replacementEntryId.Equals(currentEntryId))
        {
            return new StageRefusal(
                StageErrorCodes.DuplicateEntry,
                $"Entry '{replacementEntryId}' is already assigned to this group.");
        }

        return null;
    }

    /// <summary>
    /// Gets the message for a manual assign refusal code. Does not mutate.
    /// </summary>
    /// <param name="code">The refusal code.</param>
    /// <param name="groupId">The target group.</param>
    /// <param name="entryId">The entry.</param>
    /// <returns>The domain message for <paramref name="code" />.</returns>
    public string DescribeManualAssignRefusal(string code, GroupId groupId, EntryId entryId) =>
        ManualAssignRefusalMessage(code, groupId, entryId);

    /// <summary>
    /// Gets the message for a manual clear refusal code. Does not mutate.
    /// </summary>
    /// <param name="code">The refusal code.</param>
    /// <param name="groupId">The target group.</param>
    /// <param name="entryId">The entry.</param>
    /// <returns>The domain message for <paramref name="code" />.</returns>
    public string DescribeManualClearRefusal(string code, GroupId groupId, EntryId entryId) =>
        ManualClearRefusalMessage(code, groupId, entryId);

    /// <summary>
    /// Removes an entry from a group on behalf of a draw (apply move or release). Draft or Ready.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryId">The entry identity.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none). Required for group determination
    /// coherence.
    /// </param>
    public void RemoveDrawEntryFromGroup(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        EnsureOperationalExitRulesMutable();

        var group = GetGroup(groupId);
        if (!group.Contains(entryId))
        {
            throw new DomainException(
                $"Entry '{entryId}' was not found in group '{groupId}'.",
                StageErrorCodes.EntryNotFound);
        }

        MaterializedOpponentCoherence.EnsureEntryNotBoundToAttachedMatch(
            this,
            entryId,
            materializedParticipants ?? []);

        group.Remove(entryId);
    }

    /// <summary>
    /// Arranges groups in the given order. No-op when the order is unchanged.
    /// </summary>
    /// <param name="orderedGroupIds">A permutation of current group identities.</param>
    public void ArrangeGroups(IReadOnlyList<GroupId> orderedGroupIds)
    {
        ArgumentNullException.ThrowIfNull(orderedGroupIds);
        EnsureStructureMutable();
        EnsurePermutation(orderedGroupIds, _groups.ConvertAll(g => g.Id));

        if (_groups.Select(g => g.Id).SequenceEqual(orderedGroupIds))
        {
            return;
        }

        var map = _groups.ToDictionary(g => g.Id);
        _groups.Clear();
        foreach (var id in orderedGroupIds)
        {
            _groups.Add(map[id]);
        }
    }

    /// <summary>
    /// A match belongs to a group when both participants are current members of that group.
    /// Group fixtures do not store a group identity.
    /// </summary>
    private bool TargetGroupHasAttachedMatch(
        GroupId groupId,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        var group = FindGroup(groupId);
        if (group is null)
        {
            return false;
        }

        var members = group.EntryIds.ToHashSet();
        foreach (var snapshot in materializedParticipants)
        {
            if (!HasMatch(snapshot.MatchId))
            {
                continue;
            }

            if (snapshot is { HomeEntryId: { } home, AwayEntryId: { } away }
                && members.Contains(home)
                && members.Contains(away))
            {
                return true;
            }
        }

        return false;
    }

    private StageRefusal StructureLockedRefusal() =>
        new(
            StageErrorCodes.StructureLocked,
            $"Operational structure authoring cannot be modified when status is '{Status}'.");

    private string ManualAssignRefusalMessage(string code, GroupId groupId, EntryId entryId) =>
        code switch
        {
            StageErrorCodes.GroupAssignmentEntryNotInComposition =>
                $"Entry '{entryId}' is not in the stage population.",
            StageErrorCodes.GroupAssignLockedByGroupMatches =>
                $"Cannot assign an entry to group '{groupId}': that group already has an attached match.",
            StageErrorCodes.StructureLocked =>
                $"Operational structure authoring cannot be modified when status is '{Status}'.",
            StageErrorCodes.GroupPlacementResolutionLocked =>
                $"Entry '{entryId}' group membership is sealed by qualification/progression resolution.",
            StageErrorCodes.DuplicateEntry =>
                $"Entry '{entryId}' is already assigned to another group.",
            StageErrorCodes.GroupNotFound => $"Group '{groupId}' was not found.",
            StageErrorCodes.GroupFull =>
                $"Group '{groupId}' already has its declared capacity of entries.",
            _ => $"Manual assignment to group '{groupId}' was refused."
        };

    private string ManualClearRefusalMessage(string code, GroupId groupId, EntryId entryId) =>
        code switch
        {
            StageErrorCodes.StructureLocked =>
                $"Operational structure authoring cannot be modified when status is '{Status}'.",
            StageErrorCodes.GroupNotFound => $"Group '{groupId}' was not found.",
            StageErrorCodes.EntryNotFound =>
                $"Entry '{entryId}' was not found in group '{groupId}'.",
            StageErrorCodes.GroupPlacementResolutionLocked =>
                $"Entry '{entryId}' group membership is sealed by qualification/progression resolution.",
            StageErrorCodes.GroupClearLockedByStageMatches =>
                $"Cannot remove an entry from a group: stage '{Id}' already has an attached match.",
            _ => $"Manual removal from group '{groupId}' was refused."
        };

    private void EnsureCanAddGroup()
    {
        EnsureNotSwiss("Groups");
        if (_rounds.Count > 0)
        {
            throw new DomainException(
                "Groups cannot be combined with rounds.",
                StageErrorCodes.InvalidComposition);
        }
    }
}
