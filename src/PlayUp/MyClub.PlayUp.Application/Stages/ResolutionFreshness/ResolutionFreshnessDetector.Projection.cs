// -----------------------------------------------------------------------
// <copyright file="ResolutionFreshnessDetector.Projection.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

public static partial class ResolutionFreshnessDetector
{
    private static Dictionary<Guid, IReadOnlyList<StructureResolutionOccupantDto>> Project(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        List<WorkingOccupant> occupants)
    {
        var order = new Dictionary<Guid, int>(competition.StageIds.Count);
        for (var index = 0; index < competition.StageIds.Count; index++)
        {
            order[competition.StageIds[index].Value] = index;
        }

        var stagesById = stages.ToDictionary(stage => stage.Id.Value);
        var matchesByStage = new Dictionary<Guid, ResolutionReleaseMatch[]>();
        if (matchSummariesByStage is null)
        {
            return occupants
                .OrderBy(occupant => order.GetValueOrDefault(occupant.StageId, int.MaxValue))
                .ThenBy(occupant => occupant.Target)
                .ThenBy(occupant => occupant.SlotKey ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(occupant => occupant.GroupId ?? Guid.Empty)
                .ThenBy(occupant => occupant.EntryId)
                .GroupBy(occupant => occupant.StageId)
                .ToDictionary(
                    group => group.Key,
                    group => (IReadOnlyList<StructureResolutionOccupantDto>)[
                        .. group.Select(occupant =>
                        {
                            stagesById.TryGetValue(occupant.StageId, out var stage);
                            var source = SourceStage(occupant, stagesById);
                            IReadOnlyList<ResolutionReleaseMatch>? matches = null;
                            if (matchSummariesByStage is not null)
                            {
                                // A missing stage key means this caller loaded no rows for it.
                                // The structure read writes an empty list for every stage, so a
                                // null dictionary is the case where matches were not loaded at all.
                                matchesByStage.TryGetValue(occupant.StageId, out var loaded);
                                matches = loaded ?? [];
                            }

                            var verdict = ResolutionDefinitiveness.Evaluate(
                                competition,
                                source,
                                QualificationPathOf(source, occupant),
                                occupant.ToAssessment(),
                                stage,
                                stage is null ? null : drawsByStage.For(stage.Id),
                                matches);
                            return occupant.ToDto(verdict.Releasable, verdict.Definitive, stage);
                        })
                    ]);
        }

        foreach (var (stageId, rows) in matchSummariesByStage)
        {
            matchesByStage[stageId.Value] =
            [
                .. rows
                    .Select(row => new ResolutionReleaseMatch(
                        row.Id.Value,
                        row.Status,
                        row.HomeEntryId?.Value,
                        row.AwayEntryId?.Value))
            ];
        }

        return occupants
            .OrderBy(occupant => order.GetValueOrDefault(occupant.StageId, int.MaxValue))
            .ThenBy(occupant => occupant.Target)
            .ThenBy(occupant => occupant.SlotKey ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(occupant => occupant.GroupId ?? Guid.Empty)
            .ThenBy(occupant => occupant.EntryId)
            .GroupBy(occupant => occupant.StageId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<StructureResolutionOccupantDto>)[
                    .. group.Select(occupant =>
                    {
                        stagesById.TryGetValue(occupant.StageId, out var stage);
                        var source = SourceStage(occupant, stagesById);

                        // A missing stage key means this caller loaded no rows for it.
                        // The structure read writes an empty list for every stage, so a
                        // null dictionary is the case where matches were not loaded at all.
                        matchesByStage.TryGetValue(occupant.StageId, out var loaded);
                        IReadOnlyList<ResolutionReleaseMatch> matches = loaded ?? [];

                        var verdict = ResolutionDefinitiveness.Evaluate(
                            competition,
                            source,
                            QualificationPathOf(source, occupant),
                            occupant.ToAssessment(),
                            stage,
                            stage is null ? null : drawsByStage.For(stage.Id),
                            matches);
                        return occupant.ToDto(verdict.Releasable, verdict.Definitive, stage);
                    })
                ]);
    }

    private static Stage? SourceStage(WorkingOccupant occupant, Dictionary<Guid, Stage> stagesById) =>
        occupant.ParsedSourceStageId is { } parsed
        && stagesById.TryGetValue(parsed, out var parsedStage)
            ? parsedStage
            : occupant.DependsOnStageId is { } depends && stagesById.TryGetValue(depends, out var depended)
                ? depended
                : null;

    private static QualificationPath? QualificationPathOf(Stage? source, WorkingOccupant occupant) =>
        source is null || occupant.Kind != ResolutionProvenanceKind.Qualification
            ? null
            : FindQualificationPath(source, occupant.SourcePathId);
}
