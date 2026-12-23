// -----------------------------------------------------------------------
// <copyright file="StructureViewAssembler.BuildReadiness.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

public static partial class StructureViewAssembler
{
    private static StructureReadinessDto BuildReadiness(
        Competition competition,
        Stage? primary,
        StructureFormatKind? formatKind,
        StructureTopologySummaryDto structure,
        int attachedMatchCount,
        IReadOnlyList<StructureStageHubSummaryDto> stageHubs,
        IReadOnlyList<Stage> stages)
    {
        var activeCount = competition.Entries.Count(entry => entry.Status == EntryStatus.Active);
        var blockerDetails = CollectReadinessBlockerDetails(competition, primary, formatKind, stageHubs, stages, activeCount);
        var blockers = DeriveLegacyBlockerCodes(blockerDetails);
        var (readyForDraw, readyForSchedulePath, readyForMaterialization) =
            EvaluatePrimaryFormatReadinessFlags(
                competition,
                primary,
                formatKind,
                structure,
                blockers,
                activeCount);

        return AssembleStructureReadinessDto(
            competition,
            primary,
            formatKind,
            structure,
            attachedMatchCount,
            stageHubs,
            blockerDetails,
            blockers,
            readyForDraw,
            readyForSchedulePath,
            readyForMaterialization);
    }

    private static List<StructureReadinessBlockerDto> CollectReadinessBlockerDetails(
        Competition competition,
        Stage? primary,
        StructureFormatKind? formatKind,
        IReadOnlyList<StructureStageHubSummaryDto> stageHubs,
        IReadOnlyList<Stage> stages,
        int activeCount)
    {
        var blockerDetails = new List<StructureReadinessBlockerDto>();
        var minimum = competition.Regulation.EntryRules.MinimumTeams;
        if (activeCount < minimum)
        {
            blockerDetails.Add(new StructureReadinessBlockerDto(BlockerInsufficientParticipants, null));
        }

        if (primary is null)
        {
            blockerDetails.Add(new StructureReadinessBlockerDto(BlockerMissingStage, null));
        }
        else if (formatKind is null)
        {
            blockerDetails.Add(new StructureReadinessBlockerDto(BlockerMissingStructure, null));
        }

        if (stageHubs.Any(hub =>
                hub.StructureIssues is { Count: > 0 } issues
                && issues.Any(CompetitionFlowAnalyzer.IsStructureGraphGateIssue)))
        {
            blockerDetails.Add(new StructureReadinessBlockerDto(BlockerStructureGraphInvalid, null));
        }

        if (stageHubs.Any(hub =>
                hub.StructureIssues is { Count: > 0 } issues
                && issues.Contains(IssueConfrontationUndecidable, StringComparer.Ordinal)))
        {
            blockerDetails.Add(new StructureReadinessBlockerDto(BlockerConfrontationUndecidable, null));
        }

        if (stageHubs.Any(hub =>
                hub.StructureIssues is { Count: > 0 } issues
                && issues.Contains(IssueOverCapacityEdge, StringComparer.Ordinal)))
        {
            blockerDetails.Add(new StructureReadinessBlockerDto(BlockerOverCapacityEdge, null));
        }

        if (stageHubs.Any(hub =>
                hub.StructureIssues is { Count: > 0 } issues
                && issues.Contains(IssueOverExtraction, StringComparer.Ordinal)))
        {
            blockerDetails.Add(new StructureReadinessBlockerDto(BlockerOverExtraction, null));
        }

        foreach (var hub in stageHubs)
        {
            if (hub.FormatKind == StructureFormatKind.Cup)
            {
                var stage = stages.FirstOrDefault(candidate => candidate.Id.Value == hub.StageId);
                if (stage is not null
                    && CupPrepareBracketReadiness.ShouldSurfaceCupBracketInvalidBlocker(stage))
                {
                    blockerDetails.Add(new StructureReadinessBlockerDto(BlockerCupBracketInvalid, hub.StageId));
                }
            }

            if (hub is { FormatKind: StructureFormatKind.Groups, HasDrawRules: true, NumberOfPots: null })
            {
                blockerDetails.Add(new StructureReadinessBlockerDto(BlockerMissingPotRules, hub.StageId));
            }
        }

        return blockerDetails;
    }

    private static (bool ReadyForDraw, bool ReadyForSchedulePath, bool ReadyForMaterialization)
        EvaluatePrimaryFormatReadinessFlags(
            Competition competition,
            Stage? primary,
            StructureFormatKind? formatKind,
            StructureTopologySummaryDto structure,
            IReadOnlyList<string> blockers,
            int activeCount)
    {
        _ = competition;
        var readyForDraw = false;
        var readyForSchedulePath = false;
        var readyForMaterialization = false;

        if (primary is null || formatKind is null
                           || blockers.Contains(BlockerInsufficientParticipants)
                           || blockers.Contains(BlockerMissingStage)
                           || blockers.Contains(BlockerMissingStructure))
        {
            return (readyForDraw, readyForSchedulePath, readyForMaterialization);
        }

        switch (formatKind)
        {
            case StructureFormatKind.Championship:
                readyForSchedulePath = structure.MatchdayCount > 0;
                readyForMaterialization = activeCount >= 2 && structure.MatchdayCount > 0;
                break;
            case StructureFormatKind.Groups:
                if (structure.HasDrawRules && structure.NumberOfPots is not null)
                {
                    readyForDraw = structure is { GroupCount: >= 2, MatchdayCount: >= 1 };
                    var assigned = primary.Groups.Sum(group => group.EntryIds.Count);
                    readyForMaterialization =
                        assigned >= 2 && primary.Groups.All(group => group.EntryIds.Count >= 2);
                }

                break;
            case StructureFormatKind.Cup:
                var cupEntryPlaces = CupEntryPlaces.Resolve(primary);
                if (cupEntryPlaces is >= 2 && IsPowerOfTwo(cupEntryPlaces.Value))
                {
                    readyForDraw = structure.RoundCount >= 1;
                    readyForMaterialization = false;
                }

                break;
            case StructureFormatKind.Swiss:
                readyForSchedulePath = structure.SwissRoundCount is >= 1;
                readyForMaterialization = false;
                break;
            case null:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(formatKind), formatKind, null);
        }

        return (readyForDraw, readyForSchedulePath, readyForMaterialization);
    }

    private static StructureReadinessDto AssembleStructureReadinessDto(
        Competition competition,
        Stage? primary,
        StructureFormatKind? formatKind,
        StructureTopologySummaryDto structure,
        int attachedMatchCount,
        IReadOnlyList<StructureStageHubSummaryDto> stageHubs,
        IReadOnlyList<StructureReadinessBlockerDto> blockerDetails,
        IReadOnlyList<string> blockers,
        bool readyForDraw,
        bool readyForSchedulePath,
        bool readyForMaterialization)
    {
        _ = structure;
        var readyForSchedule = attachedMatchCount > 0;
        var readyForMatchOperation = attachedMatchCount > 0
                                     && competition.Status is not CompetitionStatus.Completed
                                         and not CompetitionStatus.Archived;

        var constructionBlocked = blockers.Contains(BlockerMissingStage)
                                  || blockers.Contains(BlockerMissingStructure)
                                  || blockers.Contains(BlockerMissingPotRules)
                                  || blockers.Contains(BlockerCupBracketInvalid)
                                  || blockers.Contains(BlockerStructureGraphInvalid)
                                  || blockers.Contains(BlockerConfrontationUndecidable)
                                  || blockers.Contains(BlockerOverCapacityEdge)
                                  || blockers.Contains(BlockerOverExtraction);
        var primaryHub = primary is null
            ? null
            : stageHubs.FirstOrDefault(hub => hub.StageId == primary.Id.Value);

        var drawLaunchOpen = primaryHub is
        {
            HasDrawRules: true,
            DrawExecutionBadge: StructureDrawExecutionBadge.ToLaunch
            or StructureDrawExecutionBadge.InProgress
        };
        var drawApplyOpen =
            primaryHub?.DrawExecutionBadge == StructureDrawExecutionBadge.ToApply;

        var readyForNext = !constructionBlocked
                           && (drawLaunchOpen || drawApplyOpen || readyForSchedulePath);

        var nextStepHint = NextStepNone;
        if (!readyForNext)
        {
            return new StructureReadinessDto(
                readyForNext,
                readyForDraw,
                readyForMaterialization,
                readyForSchedule,
                readyForMatchOperation,
                readyForSchedulePath,
                attachedMatchCount,
                blockers,
                nextStepHint,
                blockerDetails);
        }

        nextStepHint = drawLaunchOpen
            ? NextStepRunDraw
            : drawApplyOpen
                ? NextStepApplyDraw
                : readyForSchedulePath switch
                {
                    true when formatKind == StructureFormatKind.Swiss => NextStepRunSwissRounds,
                    true => NextStepBuildSchedule,
                    _ => nextStepHint
                };

        return new StructureReadinessDto(
            readyForNext,
            readyForDraw,
            readyForMaterialization,
            readyForSchedule,
            readyForMatchOperation,
            readyForSchedulePath,
            attachedMatchCount,
            blockers,
            nextStepHint,
            blockerDetails);
    }
}
