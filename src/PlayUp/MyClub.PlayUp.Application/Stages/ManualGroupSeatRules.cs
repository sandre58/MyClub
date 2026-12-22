// -----------------------------------------------------------------------
// <copyright file="ManualGroupSeatRules.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Single evaluation of a Groups seat for the manual routes and the schematic.
/// </summary>
/// <remarks>
/// <see cref="EvaluateAssign"/> and <see cref="EvaluateClear"/> return the first refusal code.
/// <see cref="Project"/> only maps that code to a seat mode.
/// Order: lifecycle (<see cref="StageErrorCodes.StructureLocked"/>), then an unapplied group draw,
/// then applied-draw protection, then the domain refusal, then a place reserved for an unresolved feed.
/// An empty seat has no entry yet. The probe is the first composition entry that is not in any group.
/// When every composition entry is already placed, entry-specific checks are skipped and the seat
/// evaluation covers the lifecycle, the active draw, the target group's match, capacity, and the reserved feed.
/// </remarks>
internal static class ManualGroupSeatRules
{
    internal readonly record struct Assessment(
        string SeatMode,
        bool CanClear,
        bool Excess,
        bool OutsideComposition);

    internal static EntryId? ProbeUnplacedCompositionEntry(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        foreach (var entry in stage.CompositionEntries)
        {
            if (stage.Groups.All(group => !group.EntryIds.Contains(entry.EntryId)))
            {
                return entry.EntryId;
            }
        }

        return null;
    }

    internal static string? EvaluateAssign(
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        Group group,
        EntryId? entryId,
        IReadOnlyList<MatchParticipantSnapshot>? snapshots,
        int? unresolvedPendingFeeds = null,
        int? projectedMemberCount = null,
        bool deferCapacityChecks = false)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(group);
        var domain = stage.EvaluateGroupAssign(
            group.Id,
            entryId,
            GroupAssignMode.Manual,
            snapshots,
            deferCapacityChecks ? null : projectedMemberCount,
            ignoreCapacity: deferCapacityChecks);
        if (domain?.Code == StageErrorCodes.StructureLocked)
        {
            return domain.Code;
        }

        if (HasActiveUnappliedGroupDraw(stage, draws))
        {
            return ApplicationErrorCodes.ManualGroupPlacementBlockedByActiveDraw;
        }

        if (entryId is { } known)
        {
            if (StructureAppliedDrawGroupPlacementGate.AssignWouldBreakAppliedDraw(stage, draws, group.Id, known))
            {
                return ApplicationErrorCodes.AppliedDrawGroupPlacementProtected;
            }

            if (domain is not null)
            {
                return domain.Code;
            }

            if (group.EntryIds.Contains(known))
            {
                return null;
            }
        }
        else if (domain is not null)
        {
            return domain.Code;
        }

        if (deferCapacityChecks)
        {
            return null;
        }

        var pending = unresolvedPendingFeeds
            ?? GroupPendingFeeds.CountUnresolved(stage, competitionStages, group.Id);
        return IsReserved(group, pending, projectedMemberCount)
            ? ApplicationErrorCodes.GroupSeatReservedByInboundFeed
            : null;
    }

    /// <summary>
    /// First refusal of a seat replacement, or <see langword="null"/> when it would succeed.
    /// Capacity and the inbound-feed reserve do not apply. A replay whose occupant is already
    /// gone and whose replacement is already in the group succeeds only after the lifecycle
    /// and active-draw checks. The same team still runs every guard.
    /// </summary>
    internal static string? EvaluateReplace(
        Stage stage,
        StageDraws draws,
        GroupId groupId,
        EntryId currentEntryId,
        EntryId replacementEntryId,
        IReadOnlyList<MatchParticipantSnapshot>? snapshots = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        var domain = stage.EvaluateGroupReplace(groupId, currentEntryId, replacementEntryId, snapshots);
        if (domain?.Code == StageErrorCodes.StructureLocked)
        {
            return domain.Code;
        }

        if (HasActiveUnappliedGroupDraw(stage, draws))
        {
            return ApplicationErrorCodes.ManualGroupPlacementBlockedByActiveDraw;
        }

        var group = stage.FindGroup(groupId);
        if (group?.EntryIds.Contains(currentEntryId) == false
            && group.EntryIds.Contains(replacementEntryId))
        {
            return null;
        }

        if (StructureAppliedDrawGroupPlacementGate.ClearWouldBreakAppliedDraw(stage, draws, groupId, currentEntryId) || StructureAppliedDrawGroupPlacementGate.AssignWouldBreakAppliedDraw(
                stage,
                draws,
                groupId,
                replacementEntryId))
        {
            return ApplicationErrorCodes.AppliedDrawGroupPlacementProtected;
        }

        return domain?.Code;
    }

    internal static string? EvaluateClear(Stage stage, StageDraws draws, GroupId groupId, EntryId entryId)
    {
        ArgumentNullException.ThrowIfNull(stage);
        var domain = stage.EvaluateGroupClear(groupId, entryId);
        if (domain?.Code == StageErrorCodes.StructureLocked)
        {
            return domain.Code;
        }

        if (HasActiveUnappliedGroupDraw(stage, draws))
        {
            return ApplicationErrorCodes.ManualGroupPlacementBlockedByActiveDraw;
        }

        return StructureAppliedDrawGroupPlacementGate.ClearWouldBreakAppliedDraw(stage, draws, groupId, entryId)
            ? ApplicationErrorCodes.AppliedDrawGroupPlacementProtected
            : domain?.Code;
    }

    internal static Assessment Project(
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        Group group,
        int index,
        EntryId? occupant,
        IReadOnlyCollection<EntryId> composition,
        IReadOnlyList<MatchParticipantSnapshot> snapshots,
        int unresolvedPendingFeeds)
    {
        ArgumentNullException.ThrowIfNull(composition);
        var excess = index > group.Capacity;
        var outsideComposition = occupant is { } placed && !composition.Contains(placed);
        var refusal = occupant is { } entryId
            ? EvaluateClear(stage, draws, group.Id, entryId)
            : EvaluateAssign(
                stage,
                draws,
                competitionStages,
                group,
                ProbeUnplacedCompositionEntry(stage),
                snapshots,
                unresolvedPendingFeeds);
        var canClear = occupant is not null && refusal is null;
        return new Assessment(GroupSeatModes.FromRefusal(refusal), canClear, excess, outsideComposition);
    }

    internal static void ThrowAssign(Stage stage, GroupId groupId, EntryId entryId, string code)
    {
        if (IsApplicationRefusal(code))
        {
            throw new ApplicationFailureException(ApplicationMessage(code), code);
        }

        if (stage.EvaluateGroupAssign(groupId, entryId, GroupAssignMode.Manual) is { } refusal
            && refusal.Code == code)
        {
            refusal.Throw();
        }

        throw new DomainException(stage.DescribeManualAssignRefusal(code, groupId, entryId), code);
    }

    internal static void ThrowClear(Stage stage, GroupId groupId, EntryId entryId, string code)
    {
        if (IsApplicationRefusal(code))
        {
            throw new ApplicationFailureException(ApplicationMessage(code), code);
        }

        if (stage.EvaluateGroupClear(groupId, entryId) is { } refusal && refusal.Code == code)
        {
            refusal.Throw();
        }

        throw new DomainException(stage.DescribeManualClearRefusal(code, groupId, entryId), code);
    }

    internal static void ThrowReplace(
        Stage stage,
        GroupId groupId,
        EntryId currentEntryId,
        EntryId replacementEntryId,
        string code)
    {
        if (IsApplicationRefusal(code))
        {
            throw new ApplicationFailureException(ApplicationMessage(code), code);
        }

        if (stage.EvaluateGroupReplace(groupId, currentEntryId, replacementEntryId) is { } refusal
            && refusal.Code == code)
        {
            refusal.Throw();
        }

        var clear = stage.FindManualClearRefusal(groupId, currentEntryId);
        var message = clear == code
            ? stage.DescribeManualClearRefusal(code, groupId, currentEntryId)
            : stage.DescribeManualAssignRefusal(code, groupId, replacementEntryId);
        throw new DomainException(message, code);
    }

    internal static void ThrowBatch(Stage stage, GroupId groupId, EntryId entryId, string code)
    {
        var message = IsApplicationRefusal(code)
            ? ApplicationMessage(code)
            : stage.DescribeManualAssignRefusal(code, groupId, entryId);
        throw new GroupPlacementRejectedException(message, code, entryId);
    }

    private static bool IsApplicationRefusal(string code) =>
        code is ApplicationErrorCodes.ManualGroupPlacementBlockedByActiveDraw
            or ApplicationErrorCodes.GroupSeatReservedByInboundFeed
            or ApplicationErrorCodes.AppliedDrawGroupPlacementProtected;

    private static bool HasActiveUnappliedGroupDraw(Stage stage, StageDraws draws) =>
        draws.Draws.Any(draw =>
            draw.Kind == DrawResolutionKind.Group
            && draw.Status != DrawStatus.Cancelled
            && !DrawAppliedState.IsApplied(draw, stage));

    private static bool IsReserved(Group group, int pending, int? projectedMemberCount = null)
    {
        if (group.Capacity < 1 || pending <= 0)
        {
            return false;
        }

        var count = projectedMemberCount ?? group.EntryIds.Count;
        var free = group.Capacity - count;
        return free > 0 && free <= pending;
    }

    private static string ApplicationMessage(string code) =>
        code switch
        {
            ApplicationErrorCodes.ManualGroupPlacementBlockedByActiveDraw =>
                "Cancel the draw, including a draw in draft, or apply it only when it can still be applied, before placing or removing a team.",
            ApplicationErrorCodes.GroupSeatReservedByInboundFeed =>
                "This group place is reserved for a pending qualification or progression feed.",
            _ => "Group placement is protected by the applied draw on this stage."
        };
}
