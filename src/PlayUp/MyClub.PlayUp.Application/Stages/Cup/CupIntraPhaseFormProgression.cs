// -----------------------------------------------------------------------
// <copyright file="CupIntraPhaseFormProgression.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Applies intra-phase cup-tree slot feeds (<see cref="BracketPairSlotFeed"/>) after a confrontation is decided.
/// </summary>
internal static class CupIntraPhaseFormProgression
{
    internal static IReadOnlyList<ProgressionInstruction> Apply(
        Stage sourceStage,
        PairKey sourcePairKey,
        FixtureOutcome outcome,
        IReadOnlyList<Match> coherenceMatches,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(sourceStage);
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentNullException.ThrowIfNull(coherenceMatches);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (sourceStage.CupShape is null)
        {
            return [];
        }

        var normalizedSource = PairKey.Create(sourcePairKey).Value;
        var pending = CollectFeedTargets(sourceStage, normalizedSource, outcome);
        if (pending.Count == 0)
        {
            return [];
        }

        foreach (var target in pending)
        {
            SlotOccupancyConflictGuard.EnsureCompatible(
                sourceStage,
                new SlotAssignmentInstruction(sourceStage.Id, target.SlotKey, target.EntryId));
        }

        var snapshots = MaterializedParticipantSnapshots.FromMatches(
            coherenceMatches.Where(match => match.StageId.Equals(sourceStage.Id)));
        var instructions = new List<ProgressionInstruction>(pending.Count);
        foreach (var target in pending)
        {
            var provenance = ResolutionProvenanceFactory.ForCupFormApply(
                sourceStage.Id,
                normalizedSource,
                target.Feed,
                target.SlotKey,
                outcome);
            sourceStage.ApplyResolvedEntry(target.SlotKey, target.EntryId, clock, provenance, snapshots);
            DeferredMatchParticipantFill.FillSlot(
                sourceStage,
                target.SlotKey,
                target.EntryId,
                coherenceMatches,
                clock);
            instructions.Add(
                new ProgressionInstruction(
                    sourceStage.Id,
                    target.EntryId,
                    target.SlotKey));
        }

        return instructions;
    }

    /// <summary>
    /// Intra-phase cup feeds that this confrontation would write, without mutating the source.
    /// </summary>
    internal static IReadOnlyList<(string SlotKey, EntryId EntryId)> ListFeedTargets(
        Stage sourceStage,
        string sourcePairKey,
        FixtureOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(sourceStage);
        ArgumentNullException.ThrowIfNull(outcome);
        if (sourceStage.CupShape is null)
        {
            return [];
        }

        return
        [
            .. CollectFeedTargets(sourceStage, PairKey.Create(sourcePairKey).Value, outcome)
                .Select(target => (target.SlotKey, target.EntryId))
        ];
    }

    private static List<FeedTarget> CollectFeedTargets(
        Stage sourceStage,
        PairKey normalizedSourcePairKey,
        FixtureOutcome outcome)
    {
        var targets = new List<FeedTarget>();
        foreach (var pair in sourceStage.BracketPairs)
        {
            TryCollectFeedTarget(
                normalizedSourcePairKey,
                outcome,
                pair.SlotAKey,
                pair.SlotAFeed,
                targets);
            TryCollectFeedTarget(
                normalizedSourcePairKey,
                outcome,
                pair.SlotBKey,
                pair.SlotBFeed,
                targets);
        }

        return targets;
    }

    private static void TryCollectFeedTarget(
        PairKey normalizedSourcePairKey,
        FixtureOutcome outcome,
        SlotKey slotKey,
        BracketPairSlotFeed? feed,
        List<FeedTarget> targets)
    {
        if (feed is null
            || !string.Equals(
                PairKey.Create(feed.SourcePairKey).Value,
                normalizedSourcePairKey.Value,
                StringComparison.Ordinal))
        {
            return;
        }

        var entryId = feed.Outcome == ProgressionOutcome.Winner
            ? outcome.WinnerEntryId
            : outcome.LoserEntryId;
        targets.Add(new FeedTarget(slotKey.Value, feed, entryId));
    }

    private sealed record FeedTarget(string SlotKey, BracketPairSlotFeed Feed, EntryId EntryId);
}
