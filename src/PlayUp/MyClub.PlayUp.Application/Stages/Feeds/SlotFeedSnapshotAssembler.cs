// -----------------------------------------------------------------------
// <copyright file="SlotFeedSnapshotAssembler.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Builds a <see cref="SlotFeedSnapshot"/> from already-loaded stages (no repository required).
/// </summary>
public static class SlotFeedSnapshotAssembler
{
    /// <summary>
    /// Assembles inbound and local configuration feeds for <paramref name="target" />.
    /// </summary>
    /// <param name="target">Destination stage whose slots are resolved.</param>
    /// <param name="competitionStages">All stages of the competition (already loaded).</param>
    /// <returns>An immutable domain snapshot.</returns>
    public static SlotFeedSnapshot Assemble(
        Stage target,
        IReadOnlyList<Stage> competitionStages) =>
        BuildSnapshot(target, CompetitionStructure.FromLoadedStages(competitionStages), null);

    /// <summary>
    /// Assembles inbound and local configuration feeds for <paramref name="target" />
    /// from the competition topology held by <paramref name="structure"/>.
    /// </summary>
    /// <param name="target">Destination stage whose slots are resolved.</param>
    /// <param name="structure">Verified competition structure.</param>
    /// <returns>An immutable domain snapshot.</returns>
    public static SlotFeedSnapshot Assemble(Stage target, CompetitionStructure structure) =>
        BuildSnapshot(target, structure, null);

    /// <summary>
    /// Feed snapshot for partial redo: aligned placements of the applied draw are treated as released,
    /// so that draw's published targets must not reserve those slots before Cancel.
    /// </summary>
    public static SlotFeedSnapshot AssembleForPartialRedo(
        Stage target,
        IReadOnlyList<Stage> competitionStages,
        DrawId excludePublishedDrawId) =>
        BuildSnapshot(target, CompetitionStructure.FromLoadedStages(competitionStages), excludePublishedDrawId);

    private static SlotFeedSnapshot BuildSnapshot(
        Stage target,
        CompetitionStructure structure,
        DrawId? excludePublishedDrawId)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(structure);

        var competitionStages = structure.Stages;
        if (competitionStages.All(s => !s.Id.Equals(target.Id)))
        {
            throw new ApplicationFailureException(
                $"Stage '{target.Id}' is not part of the competition stages list.",
                ApplicationErrorCodes.StageNotInCompetition);
        }

        var slotKeys = target.Slots.Select(s => s.SlotKey).ToArray();

        var directs = target.DirectAssignments
            .Select(a => new DirectFeedSource(a.SlotKey, a.EntryId))
            .ToArray();

        var qualifications = new List<QualificationFeedSource>();
        var progressions = new List<ProgressionFeedSource>();

        foreach (var stage in competitionStages)
        {
            if (stage.Regulation.QualificationRules is { } qualificationRules)
            {
                foreach (var path in qualificationRules.Paths)
                {
                    if (!path.Destination.StageId.Equals(target.Id)
                        || path.Destination.TargetsPopulation
                        || path.Destination.TargetsForm
                        || path.Destination.TargetsGroup)
                    {
                        continue;
                    }

                    EnsureSlotExists(target, path.Destination.SlotKey!, stage.Id, "Qualification");
                    qualifications.Add(
                        new QualificationFeedSource(
                            stage.Id,
                            path.Order,
                            path.Destination.SlotKey!));
                }
            }

            if (stage.Regulation.ProgressionRules is not { } progressionRules)
            {
                continue;
            }

            foreach (var path in progressionRules.Paths)
            {
                if (!path.Destination.StageId.Equals(target.Id))
                {
                    continue;
                }

                // Population / Form / Groups destinations do not feed Cup slots.
                if (path.Destination.TargetsPopulation
                    || path.Destination.TargetsForm
                    || path.Destination.TargetsGroup)
                {
                    continue;
                }

                EnsureSlotExists(target, path.Destination.SlotKey!, stage.Id, "Progression");
                progressions.Add(
                    new ProgressionFeedSource(
                        stage.Id,
                        path.SourcePairKey,
                        path.Outcome,
                        path.Destination.SlotKey!));
            }
        }

        return new SlotFeedSnapshot(
            target.Id,
            slotKeys,
            directs,
            qualifications,
            progressions,
            BuildDrawTargets(target, excludePublishedDrawId));
    }

    /// <summary>
    /// Draw → SlotResolution (Published) → DrawFeedSource → WhoFeeds.
    /// Draft / Cancelled / NoSolution draws do not contribute feeds (Prepare before Publish → Missing).
    /// </summary>
    private static DrawFeedSource[] BuildDrawTargets(Stage target, DrawId? excludePublishedDrawId)
    {
        var targets = new List<DrawFeedSource>();
        foreach (var draw in target.Draws)
        {
            if (excludePublishedDrawId is not null && draw.Id.Equals(excludePublishedDrawId))
            {
                continue;
            }

            if (draw.Status != DrawStatus.Published
                || draw.Kind != DrawResolutionKind.Slot
                || draw.Resolution.State != DrawResolutionState.Resolved)
            {
                continue;
            }

            targets.AddRange(
                draw.Resolution.SlotResults.Select(placement => new DrawFeedSource(placement.SlotKey, draw.Id)));
        }

        return [.. targets];
    }

    private static void EnsureSlotExists(
        Stage target,
        SlotKey destinationSlotKey,
        StageId sourceStageId,
        string mechanism)
    {
        if (target.FindSlot(destinationSlotKey.Value) is not null)
        {
            return;
        }

        throw new ApplicationFailureException(
            $"{mechanism} path from stage '{sourceStageId}' targets unknown slot '{destinationSlotKey}'.",
            ApplicationErrorCodes.DanglingFeedTarget);
    }
}
