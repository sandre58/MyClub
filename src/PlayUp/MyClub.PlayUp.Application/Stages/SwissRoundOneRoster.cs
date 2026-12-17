// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneRoster.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Swiss round 1 with a team count N: the cases are the roster.
/// Once another phase feeds the Swiss, composition (every status) must match the case occupants
/// when round 1 is otherwise complete: every entry-round pair is about to have a match, or the phase is ready to start.
/// A root Swiss keeps today's manual placement, which may start with a composition larger than the filled cases.
/// Later rounds of a fed Swiss read the still-active occupants of those cases.
/// A root Swiss keeps the composition roster, so a larger composition can still produce round 2.
/// </summary>
internal static class SwissRoundOneRoster
{
    public static void EnsureCompositionMatchesSlotOccupants(
        Stage stage,
        IReadOnlyList<Stage>? competitionStages = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        if (!stage.IsSwiss || stage.SwissSettings?.TeamCount is null)
        {
            return;
        }

        if (CompositionMatchesSlotOccupants(stage, competitionStages))
        {
            return;
        }

        throw new ApplicationFailureException(
            "Swiss composition (all statuses) must equal the occupants of the round-1 cases.",
            ApplicationErrorCodes.SwissCompositionSlotMismatch);
    }

    public static bool CompositionMatchesSlotOccupants(
        Stage stage,
        IReadOnlyList<Stage>? competitionStages = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        if (!stage.IsSwiss || stage.SwissSettings?.TeamCount is null)
        {
            return true;
        }

        if (competitionStages is not null
            && StructureStageInboundTopology.IsRootComposition(stage, competitionStages))
        {
            return true;
        }

        var composition = stage.CompositionEntries.Select(entry => entry.EntryId).ToHashSet();
        var occupants = stage.Slots
            .Select(slot => slot.EntryId)
            .Where(entryId => entryId is not null)
            .Select(entryId => entryId!.Value)
            .ToHashSet();
        return composition.SetEquals(occupants);
    }

    public static IReadOnlyList<EntryId> ResolveActiveCaseRoster(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage>? competitionStages = null)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        if (stage.SwissSettings?.TeamCount is null || IsRoot(stage, competitionStages))
        {
            return ChampionshipSwissPhasePlaces.ResolveCompositionRoster(competition, stage);
        }

        return ActiveCaseOccupants(competition, stage);
    }

    public static void EnsureLaterRoundDefense(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage>? competitionStages = null)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        if (stage.SwissSettings?.TeamCount is null || IsRoot(stage, competitionStages))
        {
            return;
        }

        var fromCases = ActiveCaseOccupants(competition, stage).ToHashSet();
        var fromComposition = ChampionshipSwissPhasePlaces.ResolveCompositionRoster(competition, stage).ToHashSet();
        if (fromCases.SetEquals(fromComposition))
        {
            return;
        }

        throw new ApplicationFailureException(
            "Swiss round 2 roster must be the still-active occupants of the round-1 cases.",
            ApplicationErrorCodes.SwissCompositionSlotMismatch);
    }

    private static bool IsRoot(Stage stage, IReadOnlyList<Stage>? competitionStages) =>
        competitionStages is not null
        && StructureStageInboundTopology.IsRootComposition(stage, competitionStages);

    private static EntryId[] ActiveCaseOccupants(Competition competition, Stage stage) =>
    [
        .. stage.Slots
            .Select(slot => slot.EntryId)
            .Where(entryId => entryId is not null && IsActive(competition, entryId.Value))
            .Select(entryId => entryId!.Value)
    ];

    private static bool IsActive(Competition competition, EntryId entryId)
    {
        var entry = competition.Entries.FirstOrDefault(candidate => candidate.Id.Equals(entryId));
        return entry?.Status == EntryStatus.Active;
    }
}
