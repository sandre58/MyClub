// -----------------------------------------------------------------------
// <copyright file="ChampionshipSwissPhasePlaces.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Championship / Swiss phase Places N and composition roster (product D0 — phase population).
/// </summary>
internal static class ChampionshipSwissPhasePlaces
{
    /// <summary>
    /// Places N for a Championship or Swiss phase.
    /// Swiss reads <see cref="SwissSettings.TeamCount"/> (null when the phase has no N).
    /// Championship root: occupying entry count (competition entries, including withdrawn).
    /// Championship non-root: positive expected occupancy; null when that occupancy is unknown.
    /// </summary>
    internal static int? ResolvePlacesN(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages)
    {
        if (stage.IsSwiss)
        {
            return stage.SwissSettings?.TeamCount;
        }

        return ResolveLegacyPlacesN(competition, stage, competitionStages);
    }

    /// <summary>
    /// Places N from occupying entries, used by Swiss reprise for phases that have no stored team count yet.
    /// </summary>
    internal static int? ResolveLegacyPlacesN(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages)
    {
        var occupying = CountOccupyingEntries(competition);
        if (occupying == 0)
        {
            return null;
        }

        var isRoot = StructureStageInboundTopology.IsRootComposition(stage, competitionStages);
        var expected = isRoot
            ? 0
            : StructurePopulationVolume.ExpectedOccupancy(stage, competitionStages);
        return ResolvePlacesN(occupying, isRoot, expected);
    }

    /// <summary>
    /// Places N using an explicit expected occupancy. Root and occupying rules still apply.
    /// </summary>
    internal static int? ResolvePlacesN(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        int expectedOccupancy) =>
        ResolvePlacesN(
            CountOccupyingEntries(competition),
            StructureStageInboundTopology.IsRootComposition(stage, competitionStages),
            expectedOccupancy);

    /// <summary>
    /// Places N from occupying count, root topology, and expected occupancy.
    /// </summary>
    internal static int? ResolvePlacesN(
        int occupyingEntryCount,
        bool isRootComposition,
        int expectedOccupancy)
    {
        if (occupyingEntryCount == 0)
        {
            return null;
        }

        if (isRootComposition)
        {
            return occupyingEntryCount;
        }

        return expectedOccupancy > 0 ? expectedOccupancy : null;
    }

    /// <summary>
    /// Active entries in phase composition (Materialize / Start / Swiss rounds).
    /// </summary>
    internal static IReadOnlyList<EntryId> ResolveCompositionRoster(Competition competition, Stage stage)
    {
        List<EntryId> roster =
        [
            with(stage.CompositionEntries.Count),
            .. from compositionEntry in stage.CompositionEntries
            let entry = competition.Entries.FirstOrDefault(candidate => candidate.Id.Equals(compositionEntry.EntryId))
            where entry?.Status == EntryStatus.Active
            select compositionEntry.EntryId
        ];
        return roster;
    }

    internal static bool IsRosterComplete(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages)
    {
        var places = ResolvePlacesN(competition, stage, competitionStages);
        if (places is null or <= 0)
        {
            return false;
        }

        if (StructureSkeleton.InferFormat(stage) == StructureFormatKind.Swiss)
        {
            return CountSwissCompositionPlacesOccupied(competition, stage) >= places.Value;
        }

        var roster = ResolveCompositionRoster(competition, stage);
        return roster.Count >= places.Value;
    }

    /// <summary>
    /// Swiss composition seats filled by active or withdrawn entries (Q5 — no resolution release).
    /// </summary>
    internal static int CountSwissCompositionPlacesOccupied(Competition competition, Stage stage)
    {
        var count = 0;
        foreach (var compositionEntry in stage.CompositionEntries)
        {
            var entry = competition.Entries.FirstOrDefault(candidate => candidate.Id.Equals(compositionEntry.EntryId));
            if (entry?.Status is EntryStatus.Active or EntryStatus.Withdrawn)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Test and Development helper — fills composition until Places N (stable entry order).
    /// </summary>
    public static void FillCompositionToPlacesCapacity(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(clock);

        var format = StructureSkeleton.InferFormat(stage);
        if (format is not (StructureFormatKind.Championship or StructureFormatKind.Swiss))
        {
            return;
        }

        var capacity = ResolvePlacesN(competition, stage, competitionStages);
        if (capacity is null or <= 0)
        {
            return;
        }

        var orderedActives = competition.Entries
            .Where(entry => entry.Status == EntryStatus.Active)
            .OrderBy(entry => entry.Id.Value)
            .Select(entry => entry.Id)
            .ToArray();

        foreach (var entryId in orderedActives)
        {
            if (stage.CompositionEntries.Count >= capacity.Value)
            {
                break;
            }

            if (stage.CompositionEntries.Any(compositionEntry => compositionEntry.EntryId.Equals(entryId)))
            {
                continue;
            }

            stage.AddResolvedPopulationEntry(entryId, clock);
        }
    }

    private static int CountOccupyingEntries(Competition competition) =>
        competition.Entries.Count;
}
