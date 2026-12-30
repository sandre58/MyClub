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
    /// <param name="targetDraws">Draws of the target stage.</param>
    /// <param name="competitionStages">All stages of the competition (already loaded).</param>
    /// <returns>An immutable domain snapshot.</returns>
    public static SlotFeedSnapshot Assemble(
        Stage target,
        StageDraws targetDraws,
        IReadOnlyList<Stage> competitionStages) =>
        BuildSnapshot(target, targetDraws, competitionStages, null);

    /// <summary>
    /// Assembles inbound and local configuration feeds for <paramref name="target" />
    /// from the competition topology held by <paramref name="structure"/>.
    /// </summary>
    /// <param name="target">Destination stage whose slots are resolved.</param>
    /// <param name="targetDraws">Draws of the target stage.</param>
    /// <param name="structure">Verified competition structure.</param>
    /// <returns>An immutable domain snapshot.</returns>
    public static SlotFeedSnapshot Assemble(Stage target, StageDraws targetDraws, CompetitionStructure structure)
    {
        ArgumentNullException.ThrowIfNull(structure);
        return BuildSnapshot(target, targetDraws, structure.Stages, null);
    }

    /// <summary>
    /// Feed snapshot for partial redo: aligned placements of the applied draw are treated as released,
    /// so that draw's published targets must not reserve those slots before Cancel.
    /// </summary>
    public static SlotFeedSnapshot AssembleForPartialRedo(
        Stage target,
        StageDraws targetDraws,
        IReadOnlyList<Stage> competitionStages,
        DrawId excludePublishedDrawId) =>
        BuildSnapshot(target, targetDraws, competitionStages, excludePublishedDrawId);

    private static SlotFeedSnapshot BuildSnapshot(
        Stage target,
        StageDraws targetDraws,
        IReadOnlyList<Stage> competitionStages,
        DrawId? excludePublishedDrawId)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(targetDraws);
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (competitionStages.All(s => !s.Id.Equals(target.Id)))
        {
            throw new ApplicationFailureException(
                $"Stage '{target.Id}' is not part of the competition stages list.",
                ApplicationErrorCodes.StageNotInCompetition);
        }

        var slotKeys = target.Slots.Select(s => s.SlotKey).ToArray();
        var feeds = target.DirectAssignments.Select(assignment => new SlotFeed(SlotKey.Create(assignment.SlotKey), new DirectFeedSource(assignment.EntryId))).ToList();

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
                    feeds.Add(
                        new SlotFeed(
                            SlotKey.Create(path.Destination.SlotKey),
                            new QualificationFeedSource(stage.Id, path.Order)));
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
                feeds.Add(
                    new SlotFeed(
                        SlotKey.Create(path.Destination.SlotKey),
                        new ProgressionFeedSource(stage.Id, path.SourcePairKey, path.Outcome)));
            }
        }

        feeds.AddRange(BuildDrawFeeds(target, targetDraws, excludePublishedDrawId));

        return new SlotFeedSnapshot(target.Id, slotKeys, feeds);
    }

    /// <summary>
    /// Draw → SlotResolution (Published) → DrawFeedSource → WhoFeeds.
    /// Draft / Cancelled / NoSolution draws do not contribute feeds (Prepare before Publish → Missing).
    /// </summary>
    private static IEnumerable<SlotFeed> BuildDrawFeeds(
        Stage target,
        StageDraws draws,
        DrawId? excludePublishedDrawId) =>
        from draw in draws.Draws
        where excludePublishedDrawId is null || !draw.Id.Equals(excludePublishedDrawId)
        where draw is { Status: DrawStatus.Published, Kind: DrawResolutionKind.Slot, Resolution.State: DrawResolutionState.Resolved }
        from placement in draw.Resolution.SlotResults
        where excludePublishedDrawId is not null
              || !FreedDrawnSlot.IsFreed(target, draws, placement.SlotKey)
        select new SlotFeed(SlotKey.Create(placement.SlotKey), new DrawFeedSource(draw.Id));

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
