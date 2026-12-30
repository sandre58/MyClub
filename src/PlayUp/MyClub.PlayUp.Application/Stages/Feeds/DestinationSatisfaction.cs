// -----------------------------------------------------------------------
// <copyright file="DestinationSatisfaction.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Shared satisfaction of a Qual/Prog path destination against destination Stage state.
/// SoT = <c>Path.Destination</c> one-of (Population | Form | Group | Slot) — not Instruction.TargetsPopulation.
/// </summary>
internal static class DestinationSatisfaction
{
    /// <summary>
    /// Evaluates whether <paramref name="expectedEntry" /> has been materialised for the destination kind.
    /// </summary>
    internal static Kind Evaluate(
        Stage destination,
        EntryId expectedEntry,
        bool targetsPopulation,
        bool targetsForm,
        bool targetsGroup,
        bool targetsSlot,
        string? slotKey,
        GroupId? groupId,
        string? formPathFingerprint) =>
        targetsPopulation
            ? InComposition(destination, expectedEntry) ? Kind.Satisfied : Kind.Pending
            : targetsForm
                ? EvaluateForm(destination, expectedEntry, formPathFingerprint)
                : targetsGroup
                    ? EvaluateGroup(destination, expectedEntry, groupId)
                    : targetsSlot
                        ? EvaluateSlot(destination, expectedEntry, slotKey)
                        : Kind.Pending;

    internal static Kind EvaluateQualification(
        Stage destination,
        StageId sourceStageId,
        QualificationPath path,
        EntryId expectedEntry)
    {
        var formFingerprint = path.Destination.TargetsForm
            ? FormPathResolutionKey.FromQualification(sourceStageId, path)
            : null;
        return Evaluate(
            destination,
            expectedEntry,
            path.Destination.TargetsPopulation,
            path.Destination.TargetsForm,
            path.Destination.TargetsGroup,
            path.Destination.TargetsSlot,
            path.Destination.SlotKey,
            path.Destination.GroupId,
            formFingerprint);
    }

    /// <summary>
    /// Whether <paramref name="destination" /> already holds a team that this qualification path put there.
    /// </summary>
    internal static bool HoldsQualificationResolution(
        Stage destination,
        StageId sourceStageId,
        QualificationPath path)
    {
        if (path.Destination.TargetsForm || path.Destination.TargetsPopulation)
        {
            var fingerprint = FormPathResolutionKey.FromQualification(sourceStageId, path);
            return destination.FormPathResolutions.Any(resolution => resolution.PathFingerprint == fingerprint);
        }

        var pathId = ResolutionPathIdentifier.ForQualification(sourceStageId, path);
        return path.Destination.TargetsGroup
            ? destination.GroupResolutionProvenances.Any(row => row.SourcePathId == pathId)
            : destination.Slots.Any(slot => slot.ResolutionProvenance?.SourcePathId == pathId);
    }

    /// <summary>
    /// Whether <paramref name="destination" /> attributes <paramref name="entryId" /> to another feed path.
    /// </summary>
    internal static bool IsAttributedToAnotherPath(
        Stage destination,
        StageId sourceStageId,
        QualificationPath path,
        EntryId entryId)
    {
        if (path.Destination.TargetsForm || path.Destination.TargetsPopulation)
        {
            var fingerprint = FormPathResolutionKey.FromQualification(sourceStageId, path);
            return destination.FormPathResolutions.Any(resolution =>
                resolution.EntryId.Equals(entryId) && resolution.PathFingerprint != fingerprint);
        }

        var pathId = ResolutionPathIdentifier.ForQualification(sourceStageId, path);
        return path.Destination.TargetsGroup
               && destination.GroupResolutionProvenances.Any(row =>
                   row.EntryId.Equals(entryId) && row.SourcePathId != pathId);
    }

    /// <summary>
    /// Whether <paramref name="destination" /> already holds a team that this progression path put there.
    /// Population progression does not record a form-path witness, so composition provenance is the witness.
    /// </summary>
    internal static bool HoldsProgressionResolution(
        Stage destination,
        StageId sourceStageId,
        ProgressionPath path)
    {
        if (path.Destination.TargetsForm)
        {
            var fingerprint = FormPathResolutionKey.FromProgression(sourceStageId, path);
            return destination.FormPathResolutions.Any(resolution => resolution.PathFingerprint == fingerprint);
        }

        var pathId = ResolutionPathIdentifier.ForProgression(sourceStageId, path);
        if (path.Destination.TargetsPopulation)
        {
            return destination.CompositionEntries.Any(entry =>
                entry.ResolutionProvenance?.SourcePathId == pathId);
        }

        return path.Destination.TargetsGroup
            ? destination.GroupResolutionProvenances.Any(row => row.SourcePathId == pathId)
            : destination.Slots.Any(slot => slot.ResolutionProvenance?.SourcePathId == pathId);
    }

    internal static Kind EvaluateProgression(
        Stage destination,
        StageId sourceStageId,
        ProgressionPath path,
        EntryId expectedEntry)
    {
        var formFingerprint = path.Destination.TargetsForm
            ? FormPathResolutionKey.FromProgression(sourceStageId, path)
            : null;
        return Evaluate(
            destination,
            expectedEntry,
            path.Destination.TargetsPopulation,
            path.Destination.TargetsForm,
            path.Destination.TargetsGroup,
            path.Destination.TargetsSlot,
            path.Destination.SlotKey,
            path.Destination.GroupId,
            formFingerprint);
    }

    private static Kind EvaluateForm(Stage destination, EntryId expectedEntry, string? fingerprint)
    {
        if (string.IsNullOrEmpty(fingerprint))
        {
            return Kind.Pending;
        }

        var resolution = destination.FormPathResolutions
            .FirstOrDefault(r => r.PathFingerprint == fingerprint);
        return resolution is null ? Kind.Pending : !resolution.EntryId.Equals(expectedEntry) ? Kind.Conflict : InComposition(destination, expectedEntry) ? Kind.Satisfied : Kind.Pending;
    }

    private static Kind EvaluateGroup(Stage destination, EntryId expectedEntry, GroupId? groupId)
    {
        if (groupId is null)
        {
            return Kind.Pending;
        }

        var group = destination.FindGroup(groupId.Value);
        return group is null || !InComposition(destination, expectedEntry)
            ? Kind.Pending
            : group.EntryIds.Contains(expectedEntry)
                ? Kind.Satisfied
                : Kind.Pending;
    }

    private static Kind EvaluateSlot(Stage destination, EntryId expectedEntry, string? slotKey)
    {
        if (string.IsNullOrEmpty(slotKey))
        {
            return Kind.Pending;
        }

        var slot = destination.FindSlot(slotKey);
        return slot is null ? Kind.Pending : slot.EntryId is { } occupant && !occupant.Equals(expectedEntry) ? Kind.Conflict : !InComposition(destination, expectedEntry) || slot.EntryId is null ? Kind.Pending : Kind.Satisfied;
    }

    private static bool InComposition(Stage destination, EntryId entryId) =>
        destination.CompositionEntries.Any(entry => entry.EntryId.Equals(entryId));

    internal enum Kind
    {
        Satisfied,
        Pending,
        Conflict
    }
}
