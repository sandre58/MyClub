// -----------------------------------------------------------------------
// <copyright file="SwissSlotDestinationAuthoring.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Swiss case destinations: added or modified paths must name an existing case
/// that has no direct assignment. A resolved path cannot switch between form and a case.
/// Cup and Groups keep their current authoring rules.
/// </summary>
internal static class SwissSlotDestinationAuthoring
{
    public static void EnsureQualification(
        Stage source,
        QualificationRules? after,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(competitionStages);
        if (after is null)
        {
            return;
        }

        var before = source.Regulation.QualificationRules?.Paths ?? [];
        foreach (var path in after.Paths)
        {
            var previous = before.FirstOrDefault(candidate => SameQualificationBody(candidate, path));
            if (previous is not null
                && SameQualificationDestination(previous.Destination, path.Destination))
            {
                continue;
            }

            if (previous is not null
                && FormSlotFlip(
                    previous.Destination.TargetsForm || previous.Destination.TargetsPopulation,
                    previous.Destination.TargetsSlot,
                    path.Destination.TargetsForm || path.Destination.TargetsPopulation,
                    path.Destination.TargetsSlot)
                && DestinationStage(competitionStages, previous.Destination.StageId) is { IsSwiss: true } swiss
                && QualificationResolved(source, previous, swiss))
            {
                throw Locked(path.Destination.StageId);
            }

            if (!path.Destination.TargetsSlot)
            {
                continue;
            }

            var destination = DestinationStage(competitionStages, path.Destination.StageId);
            if (destination is not { IsSwiss: true })
            {
                continue;
            }

            EnsureSwissSlot(destination, path.Destination.SlotKey!);
        }
    }

    public static void EnsureProgression(
        Stage source,
        ProgressionRules? after,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(competitionStages);
        if (after is null)
        {
            return;
        }

        var before = source.Regulation.ProgressionRules?.Paths ?? [];
        foreach (var path in after.Paths)
        {
            var previous = before.FirstOrDefault(candidate => SameProgressionBody(candidate, path));
            if (previous is not null
                && SameProgressionDestination(previous.Destination, path.Destination))
            {
                continue;
            }

            if (previous is not null
                && FormSlotFlip(
                    previous.Destination.TargetsForm || previous.Destination.TargetsPopulation,
                    previous.Destination.TargetsSlot,
                    path.Destination.TargetsForm || path.Destination.TargetsPopulation,
                    path.Destination.TargetsSlot)
                && DestinationStage(competitionStages, previous.Destination.StageId) is { IsSwiss: true } swiss
                && ProgressionResolved(source, previous, swiss))
            {
                throw Locked(path.Destination.StageId);
            }

            if (!path.Destination.TargetsSlot)
            {
                continue;
            }

            var destination = DestinationStage(competitionStages, path.Destination.StageId);
            if (destination is not { IsSwiss: true })
            {
                continue;
            }

            EnsureSwissSlot(destination, path.Destination.SlotKey!);
        }
    }

    private static void EnsureSwissSlot(Stage destination, SlotKey slotKey)
    {
        var key = SlotKey.Create(slotKey).Value;
        if (destination.FindSlot(key) is null)
        {
            throw new DomainException(
                $"Slot '{key}' was not found.",
                StageErrorCodes.SlotNotFound);
        }

        if (destination.DirectAssignments.Any(assignment =>
                string.Equals(assignment.SlotKey, key, StringComparison.Ordinal)))
        {
            throw new DomainException(
                $"Slot '{key}' already has a direct assignment.",
                StageErrorCodes.SlotFeedConflict);
        }
    }

    private static DomainException Locked(StageId stageId) =>
        new(
            $"A resolved path toward Swiss stage '{stageId}' cannot switch between form and a case.",
            ApplicationErrorCodes.SwissResolvedDestinationLocked);

    private static bool QualificationResolved(Stage source, QualificationPath path, Stage destination)
    {
        if (path.Destination.TargetsForm || path.Destination.TargetsPopulation)
        {
            var fingerprint = FormPathResolutionKey.FromQualification(source.Id, path);
            if (destination.FormPathResolutions.Any(row => row.PathFingerprint == fingerprint))
            {
                return true;
            }
        }

        var pathId = ResolutionPathIdentifier.ForQualification(source.Id, path);
        return OccupantCarries(destination, pathId);
    }

    private static bool ProgressionResolved(Stage source, ProgressionPath path, Stage destination)
    {
        if (path.Destination.TargetsForm)
        {
            var fingerprint = FormPathResolutionKey.FromProgression(source.Id, path);
            if (destination.FormPathResolutions.Any(row => row.PathFingerprint == fingerprint))
            {
                return true;
            }
        }

        var pathId = ResolutionPathIdentifier.ForProgression(source.Id, path);
        return OccupantCarries(destination, pathId);
    }

    private static bool OccupantCarries(Stage destination, string pathId) =>
        destination.CompositionEntries.Any(entry => entry.ResolutionProvenance?.SourcePathId == pathId)
        || destination.Slots.Any(slot => slot.ResolutionProvenance?.SourcePathId == pathId);

    private static Stage? DestinationStage(IReadOnlyList<Stage> stages, StageId stageId) =>
        stages.FirstOrDefault(stage => stage.Id.Equals(stageId));

    private static bool FormSlotFlip(bool beforeForm, bool beforeSlot, bool afterForm, bool afterSlot) =>
        (beforeForm && afterSlot) || (beforeSlot && afterForm);

    private static bool SameQualificationBody(QualificationPath left, QualificationPath right) =>
        left.Source.Scope == right.Source.Scope
        && Nullable.Equals(left.Source.GroupId, right.Source.GroupId)
        && left.Source.AcrossGroupsPosition == right.Source.AcrossGroupsPosition
        && left.Selection.Mode == right.Selection.Mode
        && left.Selection.Value == right.Selection.Value
        && left.Selection.EndValue == right.Selection.EndValue
        && left.Condition?.MinimumPoints == right.Condition?.MinimumPoints
        && left.Destination.StageId.Equals(right.Destination.StageId);

    private static bool SameProgressionBody(ProgressionPath left, ProgressionPath right) =>
        string.Equals(left.SourcePairKey, right.SourcePairKey, StringComparison.Ordinal)
        && left.Outcome == right.Outcome
        && left.Destination.StageId.Equals(right.Destination.StageId);

    private static bool SameQualificationDestination(QualificationDestination left, QualificationDestination right) =>
        left.TargetsForm == right.TargetsForm
        && left.TargetsPopulation == right.TargetsPopulation
        && left.TargetsSlot == right.TargetsSlot
        && left.TargetsGroup == right.TargetsGroup
        && string.Equals(left.SlotKey, right.SlotKey, StringComparison.Ordinal)
        && Nullable.Equals(left.GroupId, right.GroupId);

    private static bool SameProgressionDestination(ProgressionDestination left, ProgressionDestination right) =>
        left.TargetsForm == right.TargetsForm
        && left.TargetsPopulation == right.TargetsPopulation
        && left.TargetsSlot == right.TargetsSlot
        && left.TargetsGroup == right.TargetsGroup
        && string.Equals(left.SlotKey, right.SlotKey, StringComparison.Ordinal)
        && Nullable.Equals(left.GroupId, right.GroupId);
}
