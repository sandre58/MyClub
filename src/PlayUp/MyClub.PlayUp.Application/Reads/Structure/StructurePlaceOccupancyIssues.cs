// -----------------------------------------------------------------------
// <copyright file="StructurePlaceOccupancyIssues.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Projects schematic place occupancy gaps onto <see cref="StructureViewAssembler.IssueSlotFeedMissing"/>.
/// </summary>
internal static class StructurePlaceOccupancyIssues
{
    /// <summary>
    /// Empty places are expected until draw results are applied (matches Host <c>isSlotFeedAwaitingDraw</c>).
    /// </summary>
    internal static bool IsSlotFeedAwaitingDraw(
        bool hasDrawRules,
        StructureDrawExecutionBadge? badge) =>
        hasDrawRules
        && badge is not null
        && badge is not StructureDrawExecutionBadge.ToApply
            and not StructureDrawExecutionBadge.Applied;

    /// <summary>
    /// Incomplete group pools are expected until a published draw is applied (Groups + draw rules).
    /// A null badge does not defer: with draw rules engaged it means the Groups grid is already full,
    /// so match production is not held for a draw. Cup badges are never null while draw rules are engaged.
    /// </summary>
    internal static bool DeferGroupsNotReadyForDraw(
        bool hasDrawRules,
        StructureDrawExecutionBadge? drawExecutionBadge) =>
        hasDrawRules
        && drawExecutionBadge is not null
        && drawExecutionBadge is not StructureDrawExecutionBadge.Applied;

    internal static void AppendSchematicPlaceOccupancyIssue(
        IList<string> issues,
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        bool hasDrawRules,
        StructureDrawExecutionBadge? drawExecutionBadge,
        int? placesN,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(issues);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (IsSlotFeedAwaitingDraw(hasDrawRules, drawExecutionBadge))
        {
            return;
        }

        if (issues.Contains(StructureViewAssembler.IssueSlotFeedMissing, StringComparer.Ordinal))
        {
            return;
        }

        if (placesN is null or <= 0)
        {
            return;
        }

        var format = StructureSkeleton.InferFormat(stage);
        if (format is not (
            StructureFormatKind.Groups
            or StructureFormatKind.Cup
            or StructureFormatKind.Championship
            or StructureFormatKind.Swiss))
        {
            return;
        }

        var schematic = StageSchematicAssembler.Assemble(
            stage,
            draws,
            competition,
            competitionStages,
            penaltiesByStage,
            includeGroupSeatModes: false);
        var occupied = CountOccupiedPlaces(schematic, format.Value);
        if (occupied >= placesN.Value)
        {
            return;
        }

        issues.Add(StructureViewAssembler.IssueSlotFeedMissing);
    }

    internal static int CountOccupiedPlaces(StageSchematicDto schematic, StructureFormatKind format) =>
        format switch
        {
            StructureFormatKind.Cup => CountCupEntryRoundOccupied(schematic.Cases),
            StructureFormatKind.Groups => schematic.Cases.Count(c =>
                c.FormPosition.Kind == StageSchematicAssembler.FormKindGroupPlace
                && CasePlaceIsOccupied(c)),
            StructureFormatKind.Swiss => CountCupEntryRoundOccupied(schematic.Cases),
            StructureFormatKind.Championship => schematic.Cases.Count(c =>
                c.FormPosition.Kind == StageSchematicAssembler.FormKindRosterPlace
                && CasePlaceIsOccupied(c)),
            _ => 0
        };

    private static int CountCupEntryRoundOccupied(IReadOnlyList<SchematicCaseDto> cases)
    {
        var cupCases = cases
            .Where(c => c.FormPosition.Kind == StageSchematicAssembler.FormKindCupSlot)
            .ToList();
        return cupCases.Count == 0 ? 0 : cupCases.Count(c => c.Placeable != false && CasePlaceIsOccupied(c));
    }

    internal static bool IsSchematicCaseOccupied(SchematicCaseDto place) =>
        (place.Entry?.EntryId is { } entryId && entryId != Guid.Empty)
        || (place.Assignment?.EntryId is { } assignmentEntryId && assignmentEntryId != Guid.Empty)
        || place.FeedOrigin is not null;

    private static bool CasePlaceIsOccupied(SchematicCaseDto place) => IsSchematicCaseOccupied(place);
}
