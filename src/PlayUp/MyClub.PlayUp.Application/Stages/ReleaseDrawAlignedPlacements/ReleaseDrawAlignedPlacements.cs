// -----------------------------------------------------------------------
// <copyright file="ReleaseDrawAlignedPlacements.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: release stage occupants that still exactly match a draw's
/// recorded resolution (explicit liberate — not Cancel rollback, not Apply replace).
/// </summary>
/// <remarks>
/// Slot: for each <c>(SlotKey, EntryId)</c> in <see cref="DrawResolution.SlotResults"/>,
/// release via <see cref="Stage.ClearResolvedEntry"/> when aligned (skips DirectAssignment).
/// Group: releases resolution entries that are not <see cref="DrawInputs.FixedGroups"/>.
/// A fixed team that is still in its group is skipped.
/// The draw must be Cancelled (<see cref="ApplicationErrorCodes.DrawReleaseRequiresCancelled"/>).
/// Slot and Group release are refused outside Draft or Ready (<see cref="StageErrorCodes.StructureLocked"/>).
/// A Ready stage with attached matches refuses the whole Group release
/// (<see cref="ApplicationErrorCodes.DrawReleaseBlockedByAttachedMatches"/>).
/// Draft keeps the per-entry opponent coherence check.
/// Persistence: caller loads the Stage, invokes this use case, then saves once.
/// </remarks>
public static class ReleaseDrawAlignedPlacements
{
    /// <summary>
    /// Releases aligned occupants for <paramref name="drawId" /> on <paramref name="stage" />.
    /// </summary>
    /// <param name="stage">Stage that owns the draw.</param>
    /// <param name="draws">Draws of the stage.</param>
    /// <param name="drawId">Draw whose resolution defines target pairs.</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="stageMatches">Matches attached on the stage (opponent coherence); empty when none.</param>
    /// <returns>How many placements were released vs skipped.</returns>
    public static ReleaseDrawAlignedPlacementsResult Execute(
        Stage stage,
        StageDraws draws,
        DrawId drawId,
        IClock clock,
        IReadOnlyList<Match>? stageMatches = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);

        var draw = draws.GetDraw(drawId);
        var release = DrawActionEvaluator.Evaluate(
            DrawActionEvaluator.ForCommand(stage, draws, stageMatches),
            draw).Release;
        if (release.State == StageDrawActionState.Blocked)
        {
            DrawActionFailure.Throw(
                release.BlockCode!,
                $"Cannot release aligned placements for draw '{draw.Id}' ({release.BlockCode}).");
        }

        var snapshots = MaterializedParticipantSnapshots.FromMatches(stageMatches ?? []);
        var index = DrawReleaseReleasability.BuildIndex(stage, draws);

        return draw.Kind switch
        {
            DrawResolutionKind.Slot => ReleaseSlotPlacements(stage, draw, clock, snapshots, index),
            DrawResolutionKind.Group => ReleaseGroupPlacements(stage, draw, snapshots, index),
            _ => throw new ApplicationFailureException(
                $"ReleaseDrawAlignedPlacements does not support draw kind '{draw.Kind}'.",
                ApplicationErrorCodes.DrawKindNotSupported)
        };
    }

    private static ReleaseDrawAlignedPlacementsResult ReleaseSlotPlacements(
        Stage stage,
        Draw draw,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot> snapshots,
        DrawReleaseReleasability.LastDrawnAuthorIndex index)
    {
        var released = 0;
        var skipped = 0;

        foreach (var placement in DrawReleaseReleasability.DrawnSlotPlacements(draw))
        {
            if (!DrawReleaseReleasability.IsReleasableSlot(stage, draw, placement, index))
            {
                skipped++;
                continue;
            }

            stage.ClearResolvedEntry(placement.SlotKey, clock, snapshots);
            released++;
        }

        return new ReleaseDrawAlignedPlacementsResult(released, skipped);
    }

    private static ReleaseDrawAlignedPlacementsResult ReleaseGroupPlacements(
        Stage stage,
        Draw draw,
        IReadOnlyList<MatchParticipantSnapshot> snapshots,
        DrawReleaseReleasability.LastDrawnAuthorIndex index)
    {
        var released = 0;
        var skipped = 0;

        foreach (var placement in draw.Resolution.GroupResults)
        {
            if (!DrawReleaseReleasability.IsReleasableGroup(stage, draw, placement, index))
            {
                skipped++;
                continue;
            }

            stage.RemoveDrawEntryFromGroup(placement.GroupId, placement.EntryId, snapshots);
            released++;
        }

        return new ReleaseDrawAlignedPlacementsResult(released, skipped);
    }
}

/// <summary>
/// Outcome of <see cref="ReleaseDrawAlignedPlacements.Execute"/>.
/// </summary>
/// <param name="ReleasedCount">Placements cleared on the stage.</param>
/// <param name="SkippedCount">Resolution rows left untouched (divergent or already vacant).</param>
public sealed record ReleaseDrawAlignedPlacementsResult(int ReleasedCount, int SkippedCount);
