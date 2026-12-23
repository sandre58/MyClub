// -----------------------------------------------------------------------
// <copyright file="StageCompositionCapacity.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Structural places of a stage (target Places N).
/// </summary>
internal static class StageCompositionCapacity
{
    /// <summary>
    /// Places N — target cardinality at T (form capacity; Championship/Swiss root = occupying entries,
    /// fed phase = expected occupancy, or null when that occupancy is unknown).
    /// Never derived from Draw or composition set k. Null means indeterminable, not zero.
    /// DTO name compositionCapacity retained temporarily = target Places, not current k.
    /// Cup: entry places (1st-round cardinality), not total <c>slotCount</c> when multi-round.
    /// </summary>
    internal static int? Resolve(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages) =>
        StructureSkeleton.InferFormat(stage) switch
        {
            StructureFormatKind.Cup => ResolveCupEntryPlaces(stage),
            StructureFormatKind.Championship or StructureFormatKind.Swiss
                => ChampionshipSwissPhasePlaces.ResolvePlacesN(competition, stage, competitionStages),
            StructureFormatKind.Groups => ResolveGroupsPlaces(stage),
            _ => stage.Slots.Count > 0 ? stage.PlaceableSlotCount : null
        };

    /// <summary>
    /// Cup Places N = teams to constitute (entry places). Mono-round: <c>slotCount</c>.
    /// Multi-round classic KO: 1st-round size (e.g. 14 units → 8 places), never total slots.
    /// </summary>
    private static int? ResolveCupEntryPlaces(Stage stage) => CupEntryPlaces.Resolve(stage);

    /// <summary>
    /// Groups Places N = sum of each group's <see cref="Group.Capacity"/> (form fact).
    /// Draw <c>NumberOfPots</c> is never used here — pots are draw-only.
    /// </summary>
    private static int? ResolveGroupsPlaces(Stage stage) => stage.Groups.Count == 0 ? null : stage.TotalGroupCapacity;
}
