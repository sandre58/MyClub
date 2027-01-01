// -----------------------------------------------------------------------
// <copyright file="PathApplyClassifier.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Shared classification of one inbound qualification or progression path.
/// Completed destinations block even a path that already looks satisfied, because the command rewrites it.
/// </summary>
internal static class PathApplyClassifier
{
    /// <summary>
    /// Classifies one qualification path after ignored paths have already been skipped.
    /// </summary>
    internal static PathApplyClassification ClassifyQualification(QualificationPathRead path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (path.Destination is null)
        {
            return PathApplyClassification.Blocked(BlockedInboundCodes.TargetMissing);
        }

        var destination = path.Destination;
        if (destination.Status == StageStatus.Completed)
        {
            return PathApplyClassification.Blocked(BlockedInboundCodes.DestinationCompleted);
        }

        if (path.AppliedBeforeWithdrawal)
        {
            return PathApplyClassification.AlreadyDone;
        }

        if (path.Satisfaction == DestinationSatisfaction.Kind.Satisfied)
        {
            return PathApplyClassification.AlreadyDone;
        }

        if (path.Path.Destination.TargetsSlot)
        {
            return ClassifySlot(path, destination);
        }

        if (path.Path.Destination.TargetsGroup)
        {
            return ClassifyGroup(
                destination,
                path.Source.Id,
                path.Path,
                path.ExpectedEntryId,
                holdsQualification: true);
        }

        if (path.Path.Destination.TargetsPopulation)
        {
            return ClassifyPopulation(
                destination,
                path.Source.Id,
                path.Path,
                path.ExpectedEntryId,
                qualification: true);
        }

        return ClassifyForm(
            destination,
            path.Source.Id,
            path.Path,
            path.ExpectedEntryId,
            qualification: true);
    }

    /// <summary>
    /// Classifies one progression path after the confrontation outcome is known.
    /// </summary>
    internal static PathApplyClassification ClassifyProgression(ProgressionPathRead path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (path.Destination is null)
        {
            return PathApplyClassification.Blocked(BlockedInboundCodes.TargetMissing);
        }

        var destination = path.Destination;
        if (destination.Status == StageStatus.Completed)
        {
            return PathApplyClassification.Blocked(BlockedInboundCodes.DestinationCompleted);
        }

        if (path.Satisfaction == DestinationSatisfaction.Kind.Satisfied)
        {
            return PathApplyClassification.AlreadyDone;
        }

        if (path.Path.Destination.TargetsSlot)
        {
            return ClassifyProgressionSlot(path, destination);
        }

        if (path.Path.Destination.TargetsGroup)
        {
            return ClassifyProgressionGroup(destination, path);
        }

        if (path.Path.Destination.TargetsPopulation)
        {
            return ClassifyProgressionPopulation(destination, path);
        }

        return ClassifyProgressionForm(destination, path);
    }

    /// <summary>
    /// Blocks the writes of one batch that exceed the free places of their target group.
    /// Each path is classified alone, so two paths can both see the last free place.
    /// </summary>
    /// <param name="writes">Writes of one batch, in apply order.</param>
    /// <returns>Block classification by index in <paramref name="writes"/>.</returns>
    internal static IReadOnlyDictionary<int, PathApplyClassification> GroupOverflow(
        IReadOnlyList<InboundWrite> writes)
    {
        ArgumentNullException.ThrowIfNull(writes);

        var entering = new Dictionary<(StageId, GroupId), HashSet<EntryId>>();
        var blocked = new Dictionary<int, PathApplyClassification>();
        for (var index = 0; index < writes.Count; index++)
        {
            var (destination, target, entryId, state) = writes[index];
            if (state != PathApplyState.ToApply
                || target.GroupId is not { } groupId
                || destination?.FindGroup(groupId) is not { } group
                || group.EntryIds.Contains(entryId))
            {
                continue;
            }

            var key = (destination.Id, groupId);
            if (!entering.TryGetValue(key, out var entries))
            {
                entries = [];
                entering[key] = entries;
            }

            if (entries.Contains(entryId))
            {
                continue;
            }

            if (group.EntryIds.Count + entries.Count >= group.Capacity)
            {
                blocked[index] = PathApplyClassification.Blocked(
                    BlockedInboundCodes.GroupFull,
                    groupId: groupId.Value);
                continue;
            }

            entries.Add(entryId);
        }

        return blocked;
    }

    private static PathApplyClassification ClassifyProgressionSlot(ProgressionPathRead path, Stage destination)
    {
        var slotKey = path.Path.Destination.SlotKey;
        var expectedEntryId = path.ExpectedEntryId;
        if (string.IsNullOrEmpty(slotKey) || destination.FindSlot(slotKey) is null)
        {
            return PathApplyClassification.Blocked(BlockedInboundCodes.TargetMissing, slotKey);
        }

        if (destination.DirectAssignments.Any(assignment =>
                string.Equals(assignment.SlotKey, slotKey, StringComparison.Ordinal)))
        {
            return PathApplyClassification.Blocked(
                OccupiedSlotCode(destination, slotKey, expectedEntryId),
                slotKey,
                OccupantOf(destination, slotKey));
        }

        if (path.Satisfaction == DestinationSatisfaction.Kind.Conflict)
        {
            var occupant = OccupantOf(destination, slotKey);
            var code = HoldsThisProgressionPath(destination, slotKey, path)
                ? BlockedInboundCodes.SlotResultChanged
                : OccupiedSlotCode(destination, slotKey, expectedEntryId);
            return PathApplyClassification.Blocked(code, slotKey, occupant);
        }

        if (destination.Slots.Any(slot =>
                slot.EntryId is { } occupant
                && occupant.Equals(expectedEntryId)
                && !string.Equals(slot.SlotKey, slotKey, StringComparison.Ordinal)))
        {
            var other = destination.Slots.First(slot =>
                slot.EntryId is { } occupant
                && occupant.Equals(expectedEntryId)
                && !string.Equals(slot.SlotKey, slotKey, StringComparison.Ordinal));
            return PathApplyClassification.Blocked(
                BlockedInboundCodes.TeamInAnotherSlot,
                other.SlotKey,
                expectedEntryId);
        }

        return PathApplyClassification.ToApply;
    }

    private static PathApplyClassification ClassifyProgressionGroup(Stage destination, ProgressionPathRead path)
    {
        var expectedEntryId = path.ExpectedEntryId;
        if (DestinationSatisfaction.HoldsProgressionResolution(destination, path.Source.Id, path.Path)
            && destination.GroupResolutionProvenances.Any(row =>
                row.SourcePathId == ResolutionPathIdentifier.ForProgression(path.Source.Id, path.Path)
                && !row.EntryId.Equals(expectedEntryId)))
        {
            var previous = destination.GroupResolutionProvenances.First(row =>
                row.SourcePathId == ResolutionPathIdentifier.ForProgression(path.Source.Id, path.Path));
            return PathApplyClassification.Blocked(
                BlockedInboundCodes.ResultChangedAfterApply,
                groupId: previous.GroupId.Value,
                occupantEntryId: previous.EntryId);
        }

        var groupId = path.Path.Destination.GroupId;
        if (groupId is null || destination.FindGroup(groupId.Value) is not { } group)
        {
            return PathApplyClassification.Blocked(BlockedInboundCodes.TargetMissing, groupId: groupId?.Value);
        }

        var owningGroup = destination.Groups.FirstOrDefault(candidate =>
            candidate.EntryIds.Contains(expectedEntryId));
        if (owningGroup is not null && !owningGroup.Id.Equals(group.Id))
        {
            return PathApplyClassification.Blocked(
                BlockedInboundCodes.TeamInAnotherGroup,
                groupId: owningGroup.Id.Value,
                occupantEntryId: expectedEntryId);
        }

        if (!group.EntryIds.Contains(expectedEntryId) && group.EntryIds.Count >= group.Capacity)
        {
            return PathApplyClassification.Blocked(
                BlockedInboundCodes.GroupFull,
                groupId: group.Id.Value);
        }

        return PathApplyClassification.ToApply;
    }

    private static PathApplyClassification ClassifyProgressionPopulation(Stage destination, ProgressionPathRead path)
    {
        if (!DestinationSatisfaction.HoldsProgressionResolution(destination, path.Source.Id, path.Path))
        {
            return PathApplyClassification.ToApply;
        }

        var pathId = ResolutionPathIdentifier.ForProgression(path.Source.Id, path.Path);
        var witness = destination.CompositionEntries.FirstOrDefault(entry =>
            entry.ResolutionProvenance?.SourcePathId == pathId);
        if (witness is null || witness.EntryId.Equals(path.ExpectedEntryId))
        {
            return PathApplyClassification.ToApply;
        }

        return PathApplyClassification.Blocked(
            BlockedInboundCodes.ResultChangedAfterApply,
            occupantEntryId: witness.EntryId);
    }

    private static PathApplyClassification ClassifyProgressionForm(Stage destination, ProgressionPathRead path)
    {
        var fingerprint = FormPathResolutionKey.FromProgression(path.Source.Id, path.Path);
        var witness = destination.FormPathResolutions.FirstOrDefault(row => row.PathFingerprint == fingerprint);
        if (witness is null || witness.EntryId.Equals(path.ExpectedEntryId))
        {
            return PathApplyClassification.ToApply;
        }

        if (destination.IsSwiss)
        {
            return PathApplyClassification.ToApply;
        }

        return PathApplyClassification.Blocked(
            BlockedInboundCodes.ResultChangedAfterApply,
            occupantEntryId: witness.EntryId);
    }

    private static bool HoldsThisProgressionPath(Stage destination, string slotKey, ProgressionPathRead path)
    {
        var slot = destination.FindSlot(slotKey);
        var pathId = ResolutionPathIdentifier.ForProgression(path.Source.Id, path.Path);
        return slot?.ResolutionProvenance is { Kind: ResolutionProvenanceKind.Progression } provenance
               && string.Equals(provenance.SourcePathId, pathId, StringComparison.Ordinal);
    }

    private static PathApplyClassification ClassifySlot(QualificationPathRead path, Stage destination)
    {
        var slotKey = path.Path.Destination.SlotKey;
        var expectedEntryId = path.ExpectedEntryId;
        if (string.IsNullOrEmpty(slotKey) || destination.FindSlot(slotKey) is null)
        {
            return PathApplyClassification.Blocked(BlockedInboundCodes.TargetMissing, slotKey);
        }

        if (destination.DirectAssignments.Any(assignment =>
                string.Equals(assignment.SlotKey, slotKey, StringComparison.Ordinal)))
        {
            return PathApplyClassification.Blocked(
                OccupiedSlotCode(destination, slotKey, expectedEntryId),
                slotKey,
                OccupantOf(destination, slotKey));
        }

        if (path.Satisfaction == DestinationSatisfaction.Kind.Conflict)
        {
            var occupant = OccupantOf(destination, slotKey);
            var code = HoldsThisPath(destination, slotKey, path)
                ? BlockedInboundCodes.SlotResultChanged
                : OccupiedSlotCode(destination, slotKey, expectedEntryId);
            return PathApplyClassification.Blocked(code, slotKey, occupant);
        }

        if (destination.Slots.Any(slot =>
                slot.EntryId is { } occupant
                && occupant.Equals(expectedEntryId)
                && !string.Equals(slot.SlotKey, slotKey, StringComparison.Ordinal)))
        {
            var other = destination.Slots.First(slot =>
                slot.EntryId is { } occupant
                && occupant.Equals(expectedEntryId)
                && !string.Equals(slot.SlotKey, slotKey, StringComparison.Ordinal));
            return PathApplyClassification.Blocked(
                BlockedInboundCodes.TeamInAnotherSlot,
                other.SlotKey,
                expectedEntryId);
        }

        return PathApplyClassification.ToApply;
    }

    private static PathApplyClassification ClassifyGroup(
        Stage destination,
        StageId sourceStageId,
        QualificationPath path,
        EntryId expectedEntryId,
        bool holdsQualification)
    {
        _ = holdsQualification;
        if (DestinationSatisfaction.HoldsQualificationResolution(destination, sourceStageId, path)
            && destination.GroupResolutionProvenances.Any(row =>
                row.SourcePathId == ResolutionPathIdentifier.ForQualification(sourceStageId, path)
                && !row.EntryId.Equals(expectedEntryId)))
        {
            var previous = destination.GroupResolutionProvenances.First(row =>
                row.SourcePathId == ResolutionPathIdentifier.ForQualification(sourceStageId, path));
            return PathApplyClassification.Blocked(
                BlockedInboundCodes.ResultChangedAfterApply,
                groupId: previous.GroupId.Value,
                occupantEntryId: previous.EntryId);
        }

        var groupId = path.Destination.GroupId;
        if (groupId is null || destination.FindGroup(groupId.Value) is not { } group)
        {
            return PathApplyClassification.Blocked(BlockedInboundCodes.TargetMissing, groupId: groupId?.Value);
        }

        var owningGroup = destination.Groups.FirstOrDefault(candidate =>
            candidate.EntryIds.Contains(expectedEntryId));
        if (owningGroup is not null && !owningGroup.Id.Equals(group.Id))
        {
            return PathApplyClassification.Blocked(
                BlockedInboundCodes.TeamInAnotherGroup,
                groupId: owningGroup.Id.Value,
                occupantEntryId: expectedEntryId);
        }

        if (!group.EntryIds.Contains(expectedEntryId) && group.EntryIds.Count >= group.Capacity)
        {
            return PathApplyClassification.Blocked(
                BlockedInboundCodes.GroupFull,
                groupId: group.Id.Value);
        }

        return PathApplyClassification.ToApply;
    }

    private static PathApplyClassification ClassifyPopulation(
        Stage destination,
        StageId sourceStageId,
        QualificationPath path,
        EntryId expectedEntryId,
        bool qualification)
    {
        if (!qualification)
        {
            return PathApplyClassification.ToApply;
        }

        if (!DestinationSatisfaction.HoldsQualificationResolution(destination, sourceStageId, path))
        {
            return PathApplyClassification.ToApply;
        }

        var fingerprint = FormPathResolutionKey.FromQualification(sourceStageId, path);
        var witness = destination.FormPathResolutions.FirstOrDefault(row => row.PathFingerprint == fingerprint);
        if (witness is null || witness.EntryId.Equals(expectedEntryId))
        {
            return PathApplyClassification.ToApply;
        }

        if (destination.IsSwiss)
        {
            return PathApplyClassification.ToApply;
        }

        return PathApplyClassification.Blocked(
            BlockedInboundCodes.ResultChangedAfterApply,
            occupantEntryId: witness.EntryId);
    }

    private static PathApplyClassification ClassifyForm(
        Stage destination,
        StageId sourceStageId,
        QualificationPath path,
        EntryId expectedEntryId,
        bool qualification)
    {
        _ = qualification;
        var fingerprint = FormPathResolutionKey.FromQualification(sourceStageId, path);
        var witness = destination.FormPathResolutions.FirstOrDefault(row => row.PathFingerprint == fingerprint);
        if (witness is null || witness.EntryId.Equals(expectedEntryId))
        {
            return PathApplyClassification.ToApply;
        }

        if (destination.IsSwiss)
        {
            return PathApplyClassification.ToApply;
        }

        return PathApplyClassification.Blocked(
            BlockedInboundCodes.ResultChangedAfterApply,
            occupantEntryId: witness.EntryId);
    }

    private static string OccupiedSlotCode(Stage destination, string slotKey, EntryId expectedEntryId)
    {
        var slot = destination.FindSlot(slotKey);
        if (slot?.EntryId is { } occupant && occupant.Equals(expectedEntryId))
        {
            return BlockedInboundCodes.SlotResultChanged;
        }

        if (destination.DirectAssignments.Any(assignment =>
                string.Equals(assignment.SlotKey, slotKey, StringComparison.Ordinal)))
        {
            return BlockedInboundCodes.ManualAssignment;
        }

        return slot?.ResolutionProvenance?.Kind switch
        {
            ResolutionProvenanceKind.Direct => BlockedInboundCodes.ManualAssignment,
            ResolutionProvenanceKind.Draw => BlockedInboundCodes.DrawOccupant,
            ResolutionProvenanceKind.Qualification or ResolutionProvenanceKind.Progression =>
                BlockedInboundCodes.OtherPathOccupant,
            _ => BlockedInboundCodes.UnknownOccupant
        };
    }

    private static bool HoldsThisPath(Stage destination, string slotKey, QualificationPathRead path)
    {
        var slot = destination.FindSlot(slotKey);
        var pathId = ResolutionPathIdentifier.ForQualification(path.Source.Id, path.Path);
        return slot?.ResolutionProvenance is { Kind: ResolutionProvenanceKind.Qualification } provenance
               && string.Equals(provenance.SourcePathId, pathId, StringComparison.Ordinal);
    }

    private static EntryId? OccupantOf(Stage destination, string slotKey) =>
        destination.FindSlot(slotKey)?.EntryId;
}

/// <summary>
/// Outcome of classifying one inbound path.
/// </summary>
/// <param name="State">Apply state of the path.</param>
/// <param name="ReasonCode">Block reason when <paramref name="State"/> is blocked.</param>
/// <param name="SlotKey">Slot involved in the block, when known.</param>
/// <param name="GroupId">Group involved in the block, when known.</param>
/// <param name="OccupantEntryId">Team currently occupying the target, when known.</param>
internal sealed record PathApplyClassification(
    PathApplyState State,
    string? ReasonCode = null,
    string? SlotKey = null,
    Guid? GroupId = null,
    EntryId? OccupantEntryId = null)
{
    /// <summary>Gets a classification for a path that still needs to be written.</summary>
    internal static PathApplyClassification ToApply { get; } = new(PathApplyState.ToApply);

    /// <summary>Gets a classification for a path that is already applied.</summary>
    internal static PathApplyClassification AlreadyDone { get; } = new(PathApplyState.AlreadyDone);

    /// <summary>Creates a blocked classification.</summary>
    internal static PathApplyClassification Blocked(
        string reasonCode,
        string? slotKey = null,
        EntryId? occupantEntryId = null,
        Guid? groupId = null) =>
        new(PathApplyState.Blocked, reasonCode, slotKey, groupId, occupantEntryId);
}

/// <summary>
/// Apply state of one inbound path.
/// </summary>
internal enum PathApplyState
{
    /// <summary>The command would write this path.</summary>
    ToApply,

    /// <summary>The path is already satisfied or frozen after a withdrawal.</summary>
    AlreadyDone,

    /// <summary>The command would refuse this path, so the whole batch stays hidden.</summary>
    Blocked
}

/// <summary>
/// Stable block-reason codes for inbound qualification and progression.
/// </summary>
internal static class BlockedInboundCodes
{
    public const string ManualAssignment = "ManualAssignment";
    public const string DrawOccupant = "DrawOccupant";
    public const string StaleOtherPathOccupant = "StaleOtherPathOccupant";
    public const string OtherPathOccupant = "OtherPathOccupant";
    public const string UnknownOccupant = "UnknownOccupant";
    public const string TeamInAnotherSlot = "TeamInAnotherSlot";
    public const string SlotResultChanged = "SlotResultChanged";
    public const string ResultChangedAfterApply = "ResultChangedAfterApply";
    public const string SwissPreviousTeamOccupiesSlot = "SwissPreviousTeamOccupiesSlot";
    public const string GroupFull = "GroupFull";
    public const string TeamInAnotherGroup = "TeamInAnotherGroup";
    public const string SourceMatchesIncomplete = "SourceMatchesIncomplete";
    public const string SourceCupConflict = "SourceCupConflict";
    public const string DestinationCompleted = "DestinationCompleted";
    public const string SourceCupCompleted = "SourceCupCompleted";
    public const string TargetMissing = "TargetMissing";
}

/// <summary>
/// One planned write of an inbound path, in apply order.
/// </summary>
internal sealed record InboundWrite(
    Stage? Destination,
    PathDestination Target,
    EntryId EntryId,
    PathApplyState State);
