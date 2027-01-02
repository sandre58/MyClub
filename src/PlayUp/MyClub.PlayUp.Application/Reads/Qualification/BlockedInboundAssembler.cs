// -----------------------------------------------------------------------
// <copyright file="BlockedInboundAssembler.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Builds the Structure explanations for inbound qualification and progression sources that cannot be applied.
/// </summary>
internal static class BlockedInboundAssembler
{
    /// <summary>
    /// Qualification and progression explanations for destination <paramref name="destination"/>.
    /// </summary>
    internal static IReadOnlyList<StructureBlockedInboundSourceDto> ForDestination(
        Competition competition,
        Stage destination,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<Guid, IReadOnlyList<StructureResolutionOccupantDto>> resolutionByStage,
        IReadOnlyList<QualificationSourceEvaluation> evaluations,
        IReadOnlyList<ProgressionConfrontationEvaluation> progressionEvaluations)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(drawsByStage);
        ArgumentNullException.ThrowIfNull(resolutionByStage);
        ArgumentNullException.ThrowIfNull(evaluations);
        ArgumentNullException.ThrowIfNull(progressionEvaluations);

        if (!competition.Capabilities.CanProgress || destination.Status == StageStatus.Completed)
        {
            return [];
        }

        var result = new List<StructureBlockedInboundSourceDto>();
        foreach (var evaluation in evaluations)
        {
            var waitsOnDestination = evaluation.Paths.Any(path =>
                path.Read.Destination is { } dest
                && dest.Id.Equals(destination.Id)
                && path.Classification.State != PathApplyState.AlreadyDone);
            if (!waitsOnDestination)
            {
                continue;
            }

            if (evaluation.Applicable)
            {
                continue;
            }

            var reasons = new List<StructureBlockedInboundReasonDto>();
            if (evaluation.MatchesIncomplete)
            {
                reasons.Add(Reason(
                    BlockedInboundCodes.SourceMatchesIncomplete,
                    evaluation.Source,
                    evaluation.Source,
                    BlockedInboundCorrections.FinishSourceMatches));
            }
            else
            {
                foreach (var path in evaluation.Paths.Where(item =>
                             item.Classification.State == PathApplyState.Blocked))
                {
                    var blockedStage = path.Read.Destination ?? evaluation.Source;
                    if (path.Classification.ReasonCode == BlockedInboundCodes.DestinationCompleted
                        && blockedStage.Id.Equals(destination.Id))
                    {
                        continue;
                    }

                    reasons.Add(Explain(
                        competition,
                        stages,
                        evaluation.Source,
                        blockedStage,
                        path,
                        drawsByStage,
                        resolutionByStage) with
                    {
                        FeedKeys = [StructureInboundFeedKey.Qualification(evaluation.Source.Id, path.Read.Path)]
                    });
                }
            }

            var distinct = Deduplicate(reasons);
            if (distinct.Count == 0)
            {
                continue;
            }

            result.Add(new StructureBlockedInboundSourceDto(
                evaluation.Source.Id.Value,
                evaluation.Source.Name.Value,
                "Qualification",
                distinct));
        }

        foreach (var source in stages)
        {
            var blocked = progressionEvaluations
                .Where(evaluation => evaluation.Source.Id.Equals(source.Id) && !evaluation.Applicable)
                .Where(evaluation => evaluation.Paths.Any(path =>
                    path.Read.Destination is { } dest
                    && dest.Id.Equals(destination.Id)
                    && path.Classification.State != PathApplyState.AlreadyDone))
                .ToArray();
            if (blocked.Length == 0)
            {
                continue;
            }

            var reasons = new List<StructureBlockedInboundReasonDto>();
            foreach (var evaluation in blocked)
            {
                if (evaluation.IntraPhase.Classification.State == PathApplyState.Blocked)
                {
                    reasons.Add(ExplainIntraPhase(
                        competition,
                        stages,
                        evaluation,
                        drawsByStage,
                        resolutionByStage));
                }

                foreach (var path in evaluation.Paths.Where(item =>
                             item.Classification.State == PathApplyState.Blocked))
                {
                    var blockedStage = path.Read.Destination ?? evaluation.Source;
                    if (path.Classification.ReasonCode == BlockedInboundCodes.DestinationCompleted
                        && blockedStage.Id.Equals(destination.Id))
                    {
                        continue;
                    }

                    reasons.Add(ExplainProgression(
                        competition,
                        stages,
                        evaluation.Source,
                        blockedStage,
                        path,
                        evaluation.Fixture.Id.Value,
                        drawsByStage,
                        resolutionByStage));
                }
            }

            var distinct = Deduplicate(reasons);
            if (distinct.Count == 0)
            {
                continue;
            }

            result.Add(new StructureBlockedInboundSourceDto(
                source.Id.Value,
                source.Name.Value,
                "Progression",
                distinct));
        }

        return result;
    }

    private static StructureBlockedInboundReasonDto Explain(
        Competition competition,
        IReadOnlyList<Stage> stages,
        Stage source,
        Stage blockedStage,
        ClassifiedQualificationPath path,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<Guid, IReadOnlyList<StructureResolutionOccupantDto>> resolutionByStage)
    {
        var classification = path.Classification;
        var occupantId = classification.OccupantEntryId;
        var occupant = occupantId is { } id
            ? competition.Entries.FirstOrDefault(entry => entry.Id.Equals(id))
            : null;
        var occupants = resolutionByStage.GetValueOrDefault(blockedStage.Id.Value) ?? [];
        var listed = occupantId is { } occupantEntry
            ? occupants.FirstOrDefault(row =>
                row.EntryId == occupantEntry.Value
                && (classification.SlotKey is null
                    || string.Equals(row.SlotKey, classification.SlotKey, StringComparison.Ordinal)))
            : null;
        var origin = listed?.ProvenanceKind.ToString()
                     ?? OriginFromStage(blockedStage, classification);
        var occupantSourceName = listed?.UpstreamStageId is { } upstreamId
            ? stages.FirstOrDefault(stage => stage.Id.Value == upstreamId)?.Name.Value
            : source.Name.Value;
        var code = classification.ReasonCode ?? BlockedInboundCodes.UnknownOccupant;
        if (code is BlockedInboundCodes.OtherPathOccupant or BlockedInboundCodes.UnknownOccupant
            && listed is { State: StructureResolutionFreshness.Perime, ProvenanceKind: ResolutionProvenanceKind.Qualification or ResolutionProvenanceKind.Progression })
        {
            code = BlockedInboundCodes.StaleOtherPathOccupant;
        }

        var (correction, drawCancelRequired) = CorrectionFor(
            competition,
            blockedStage,
            classification,
            listed,
            drawsByStage.For(blockedStage.Id),
            code);

        string? groupName = null;
        if (classification.GroupId is { } groupIdValue)
        {
            groupName = blockedStage.FindGroup(new GroupId(groupIdValue))?.Name;
        }

        return new StructureBlockedInboundReasonDto(
            code,
            blockedStage.Id.Value,
            blockedStage.Name.Value,
            [],
            classification.SlotKey,
            classification.GroupId,
            groupName,
            occupantId?.Value,
            occupant?.DisplayName,
            origin,
            occupantSourceName,
            correction,
            drawCancelRequired);
    }

    private static StructureBlockedInboundReasonDto ExplainProgression(
        Competition competition,
        IReadOnlyList<Stage> stages,
        Stage source,
        Stage blockedStage,
        ClassifiedProgressionPath path,
        Guid fixtureId,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<Guid, IReadOnlyList<StructureResolutionOccupantDto>> resolutionByStage)
    {
        var explained = ExplainClassification(
            competition,
            stages,
            source,
            blockedStage,
            path.Classification,
            drawsByStage,
            resolutionByStage);
        return explained with
        {
            FixtureIds = [fixtureId.ToString()],
            FeedKeys = [StructureInboundFeedKey.Progression(source.Id, path.Read.Path)]
        };
    }

    private static StructureBlockedInboundReasonDto ExplainIntraPhase(
        Competition competition,
        IReadOnlyList<Stage> stages,
        ProgressionConfrontationEvaluation evaluation,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<Guid, IReadOnlyList<StructureResolutionOccupantDto>> resolutionByStage)
    {
        var classification = evaluation.IntraPhase.OccupantClassification
                             ?? evaluation.IntraPhase.Classification;
        var explained = ExplainClassification(
            competition,
            stages,
            evaluation.Source,
            evaluation.Source,
            classification,
            drawsByStage,
            resolutionByStage);
        var code = evaluation.IntraPhase.Classification.ReasonCode ?? BlockedInboundCodes.SourceCupConflict;
        return explained with
        {
            Code = code,
            FixtureIds = [evaluation.Fixture.Id.Value.ToString()]
        };
    }

    private static StructureBlockedInboundReasonDto ExplainClassification(
        Competition competition,
        IReadOnlyList<Stage> stages,
        Stage source,
        Stage blockedStage,
        PathApplyClassification classification,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<Guid, IReadOnlyList<StructureResolutionOccupantDto>> resolutionByStage)
    {
        var occupantId = classification.OccupantEntryId;
        var occupant = occupantId is { } id
            ? competition.Entries.FirstOrDefault(entry => entry.Id.Equals(id))
            : null;
        var occupants = resolutionByStage.GetValueOrDefault(blockedStage.Id.Value) ?? [];
        var listed = occupantId is { } occupantEntry
            ? occupants.FirstOrDefault(row =>
                row.EntryId == occupantEntry.Value
                && (classification.SlotKey is null
                    || string.Equals(row.SlotKey, classification.SlotKey, StringComparison.Ordinal)))
            : null;
        var origin = listed?.ProvenanceKind.ToString()
                     ?? OriginFromStage(blockedStage, classification);
        var occupantSourceName = listed?.UpstreamStageId is { } upstreamId
            ? stages.FirstOrDefault(stage => stage.Id.Value == upstreamId)?.Name.Value
            : source.Name.Value;
        var code = classification.ReasonCode ?? BlockedInboundCodes.UnknownOccupant;
        if (code is BlockedInboundCodes.OtherPathOccupant or BlockedInboundCodes.UnknownOccupant
            && listed is { State: StructureResolutionFreshness.Perime, ProvenanceKind: ResolutionProvenanceKind.Qualification or ResolutionProvenanceKind.Progression })
        {
            code = BlockedInboundCodes.StaleOtherPathOccupant;
        }

        var (correction, drawCancelRequired) = CorrectionFor(
            competition,
            blockedStage,
            classification,
            listed,
            drawsByStage.For(blockedStage.Id),
            code);

        string? groupName = null;
        if (classification.GroupId is { } groupIdValue)
        {
            groupName = blockedStage.FindGroup(new GroupId(groupIdValue))?.Name;
        }

        return new StructureBlockedInboundReasonDto(
            code,
            blockedStage.Id.Value,
            blockedStage.Name.Value,
            [],
            classification.SlotKey,
            classification.GroupId,
            groupName,
            occupantId?.Value,
            occupant?.DisplayName,
            origin,
            occupantSourceName,
            correction,
            drawCancelRequired);
    }

    private static (string Correction, bool DrawCancelRequired) CorrectionFor(
        Competition competition,
        Stage blockedStage,
        PathApplyClassification classification,
        StructureResolutionOccupantDto? listed,
        StageDraws draws,
        string code)
    {
        if (listed is { CascadeReplaceable: true })
        {
            return code == BlockedInboundCodes.SlotResultChanged
                ? (BlockedInboundCorrections.ReplaceInPlace, false)
                : (BlockedInboundCorrections.ReplaceOnSchematic, false);
        }

        if (code == BlockedInboundCodes.ManualAssignment
            && classification.SlotKey is { } slotKey
            && blockedStage.DirectAssignments.Any(assignment =>
                string.Equals(assignment.SlotKey, slotKey, StringComparison.Ordinal))
            && blockedStage.Capabilities.CanEditOperationalAuthoring)
        {
            try
            {
                StructureAppliedDrawSlotPlacementGate.EnsureClearAllowed(blockedStage, draws, slotKey);
                return (BlockedInboundCorrections.ClearManualSlot, false);
            }
            catch (Exception exception) when (exception is DomainException or ApplicationFailureException)
            {
                return (BlockedInboundCorrections.None, false);
            }
        }

        if (code == BlockedInboundCodes.DrawOccupant)
        {
            var applied = draws.Draws.LastOrDefault(draw =>
                DrawAppliedState.IsApplied(draw, blockedStage) || draw.Status == DrawStatus.Cancelled);
            if (applied is not null
                && blockedStage.Status is StageStatus.Draft or StageStatus.Ready)
            {
                var context = DrawActionEvaluator.ForCommand(blockedStage, draws, null);
                var assessment = DrawActionEvaluator.Evaluate(context, applied);
                var cancelRequired = applied.Status != DrawStatus.Cancelled;
                if (assessment.Release.State == StageDrawActionState.Available
                    || (cancelRequired
                        && assessment.Cancel.State == StageDrawActionState.Available))
                {
                    return (BlockedInboundCorrections.ReleaseDrawPlacements, cancelRequired);
                }
            }

            return (BlockedInboundCorrections.None, false);
        }

        if (code == BlockedInboundCodes.GroupFull && classification.GroupId is { } groupId)
        {
            var group = blockedStage.FindGroup(new GroupId(groupId));
            if (group is not null)
            {
                var manual = group.EntryIds.FirstOrDefault(entryId =>
                    !blockedStage.GroupResolutionProvenances.Any(row =>
                        row.GroupId.Equals(group.Id)
                        && row.EntryId.Equals(entryId)
                        && row.ProvenanceKind is ResolutionProvenanceKind.Qualification
                            or ResolutionProvenanceKind.Progression));
                if (manual != default && blockedStage.EvaluateGroupClear(group.Id, manual) is null)
                {
                    return (BlockedInboundCorrections.RemoveManualGroupMember, false);
                }

                var appliedDraw = draws.Draws.Any(draw => DrawAppliedState.IsApplied(draw, blockedStage));
                if (!appliedDraw
                    && competition.Capabilities.CanChangeStructure
                    && blockedStage.Capabilities.CanEditOperationalAuthoring
                    && CountAttachedMatches(blockedStage) == 0)
                {
                    return (BlockedInboundCorrections.IncreaseGroupCapacity, false);
                }
            }

            return (BlockedInboundCorrections.None, false);
        }

        if (code == BlockedInboundCodes.TeamInAnotherGroup
            && classification.GroupId is { } owning
            && classification.OccupantEntryId is { } team)
        {
            if (blockedStage.EvaluateGroupClear(new GroupId(owning), team) is null)
            {
                return (BlockedInboundCorrections.RemoveManualGroupMember, false);
            }

            if (listed is { CascadeReplaceable: true })
            {
                return (BlockedInboundCorrections.ReplaceOnSchematic, false);
            }

            if (listed?.ProvenanceKind == ResolutionProvenanceKind.Draw)
            {
                return CorrectionFor(
                    competition,
                    blockedStage,
                    classification,
                    listed,
                    draws,
                    BlockedInboundCodes.DrawOccupant);
            }
        }

        if (code == BlockedInboundCodes.TargetMissing
            && blockedStage.Capabilities.CanEditResolution)
        {
            return (BlockedInboundCorrections.CheckSourceRules, false);
        }

        if (listed is { Releasable: true, State: StructureResolutionFreshness.Indetermine })
        {
            return (BlockedInboundCorrections.ReleaseIndeterminate, false);
        }

        return (BlockedInboundCorrections.None, false);
    }

    private static int CountAttachedMatches(Stage stage) =>
        stage.Matchdays.SelectMany(matchday => matchday.Fixtures)
            .Concat(stage.Rounds.SelectMany(round => round.Fixtures))
            .SelectMany(fixture => fixture.MatchIds)
            .Distinct()
            .Count();

    private static string? OriginFromStage(Stage stage, PathApplyClassification classification)
    {
        if (classification.SlotKey is { } slotKey)
        {
            return stage.FindSlot(slotKey)?.ResolutionProvenance?.Kind.ToString();
        }

        return null;
    }

    private static StructureBlockedInboundReasonDto Reason(
        string code,
        Stage source,
        Stage blockedStage,
        string correction) =>
        new(
            code,
            blockedStage.Id.Value,
            blockedStage.Name.Value,
            [],
            null,
            null,
            null,
            null,
            null,
            null,
            source.Name.Value,
            correction,
            false);

    private static List<StructureBlockedInboundReasonDto> Deduplicate(
        List<StructureBlockedInboundReasonDto> reasons)
    {
        var result = new List<StructureBlockedInboundReasonDto>();
        foreach (var reason in reasons)
        {
            var existingIndex = result.FindIndex(existing =>
                existing.Code == reason.Code
                && existing.BlockedStageId == reason.BlockedStageId
                && existing.SlotKey == reason.SlotKey
                && existing.GroupId == reason.GroupId
                && existing.OccupantEntryId == reason.OccupantEntryId);
            if (existingIndex >= 0)
            {
                var existing = result[existingIndex];
                result[existingIndex] = existing with
                {
                    FixtureIds =
                    [
                        .. existing.FixtureIds
                            .Concat(reason.FixtureIds)
                            .Distinct(StringComparer.Ordinal)
                    ],
                    FeedKeys = MergeFeedKeys(existing.FeedKeys, reason.FeedKeys)
                };
                continue;
            }

            result.Add(reason);
        }

        return result;
    }

    private static string[]? MergeFeedKeys(
        IReadOnlyList<string>? first,
        IReadOnlyList<string>? second)
    {
        var merged = (first ?? []).Concat(second ?? []).Distinct(StringComparer.Ordinal).ToArray();
        return merged.Length == 0 ? null : merged;
    }
}

/// <summary>
/// Correction codes for a blocked inbound path.
/// </summary>
internal static class BlockedInboundCorrections
{
    public const string ReplaceOnSchematic = "ReplaceOnSchematic";
    public const string ReplaceInPlace = "ReplaceInPlace";
    public const string ClearManualSlot = "ClearManualSlot";
    public const string RemoveManualGroupMember = "RemoveManualGroupMember";
    public const string ReleaseDrawPlacements = "ReleaseDrawPlacements";
    public const string ReleaseIndeterminate = "ReleaseIndeterminate";
    public const string IncreaseGroupCapacity = "IncreaseGroupCapacity";
    public const string FinishSourceMatches = "FinishSourceMatches";
    public const string CheckSourceRules = "CheckSourceRules";
    public const string None = "None";
}
