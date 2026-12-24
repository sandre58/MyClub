// -----------------------------------------------------------------------
// <copyright file="CupSlotPlacement.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Cup-style slot placement: a slot is filled when it holds an entry or a feed will supply one.
/// </summary>
internal static class CupSlotPlacement
{
    /// <summary>
    /// Keys of the filled slots of a Cup phase or of Swiss entry cases; empty for any other format.
    /// </summary>
    internal static IReadOnlySet<string> FilledSlotKeys(
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (StructureSkeleton.InferFormat(stage) is not (StructureFormatKind.Cup or StructureFormatKind.Swiss))
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var feedBySlot = ResolveFeedsTolerant(stage, draws, competitionStages);
        return stage.Slots
            .Where(slot => (slot.EntryId is { } entryId && entryId.Value != Guid.Empty)
                           || FindFormFeed(stage, slot.SlotKey) is not null
                           || feedBySlot.GetValueOrDefault(slot.SlotKey) is { Status: FeedResolutionStatus.Unique, Source: not null })
            .Select(slot => slot.SlotKey)
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// Feed resolution per slot: an invalid feed graph (e.g. dangling qualification target)
    /// degrades to "no feed info" instead of failing.
    /// </summary>
    internal static Dictionary<string, SlotFeedResolution> ResolveFeedsTolerant(
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages)
    {
        try
        {
            var snapshot = SlotFeedSnapshotAssembler.Assemble(stage, draws, competitionStages);
            return SlotFeedResolver.ResolveAll(snapshot)
                .ToDictionary(resolution => resolution.SlotKey, StringComparer.Ordinal);
        }
        catch (ApplicationFailureException)
        {
            return [];
        }
        catch (DomainException)
        {
            return [];
        }
    }

    /// <summary>
    /// Intra-phase feed declared by the bracket pair holding the slot, if any.
    /// </summary>
    internal static BracketPairSlotFeed? FindFormFeed(Stage stage, SlotKey slotKey)
    {
        if (stage.CupShape is null)
        {
            return null;
        }

        var normalized = SlotKey.Create(slotKey).Value;
        foreach (var pair in stage.BracketPairs)
        {
            if (pair.SlotAFeed is not null
                && string.Equals(SlotKey.Create(pair.SlotAKey).Value, normalized, StringComparison.Ordinal))
            {
                return pair.SlotAFeed;
            }

            if (pair.SlotBFeed is not null
                && string.Equals(SlotKey.Create(pair.SlotBKey).Value, normalized, StringComparison.Ordinal))
            {
                return pair.SlotBFeed;
            }
        }

        return null;
    }
}
