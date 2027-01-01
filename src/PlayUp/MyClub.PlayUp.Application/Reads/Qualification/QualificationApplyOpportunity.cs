// -----------------------------------------------------------------------
// <copyright file="QualificationApplyOpportunity.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Source phases whose qualification can be offered as an Overview or Structure action.
/// A source is applicable when at least one of its paths still needs applying and none of its paths is blocked.
/// </summary>
internal static class QualificationApplyOpportunity
{
    /// <summary>
    /// Applicable source phases in competition order.
    /// </summary>
    internal static IReadOnlyList<Stage> ApplicableSources(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchAttentionSlice>> matchesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        return
        [
            .. EvaluateAll(competition, stages, matchesByStage, penaltiesByStage)
                .Where(source => source.Applicable)
                .Select(source => source.Source)
        ];
    }

    /// <summary>
    /// Evaluates every qualification source once for Overview and Structure.
    /// </summary>
    internal static IReadOnlyList<QualificationSourceEvaluation> EvaluateAll(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchAttentionSlice>> matchesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matchesByStage);
        ArgumentNullException.ThrowIfNull(penaltiesByStage);

        if (!competition.Capabilities.CanProgress)
        {
            return [];
        }

        var evaluations = new List<QualificationSourceEvaluation>();
        foreach (var source in stages)
        {
            var matches = matchesByStage.TryGetValue(source.Id, out var loaded) ? loaded : [];
            var paths = QualificationPathReads.Collect(
                competition,
                source,
                stages,
                matches,
                penaltiesByStage);
            if (paths.Count == 0)
            {
                continue;
            }

            var matchesIncomplete = QualificationApplyReadiness.HasIncompleteMatches(
                competition,
                source,
                matches);
            var classified = new List<ClassifiedQualificationPath>(paths.Count);
            foreach (var path in paths)
            {
                classified.Add(new ClassifiedQualificationPath(path, PathApplyClassifier.ClassifyQualification(path)));
            }

            var overflow = PathApplyClassifier.GroupOverflow(
            [
                .. classified.Select(path => new InboundWrite(
                    path.Read.Destination,
                    path.Read.Path.Destination,
                    path.Read.ExpectedEntryId,
                    path.Classification.State))
            ]);
            foreach (var (index, classification) in overflow)
            {
                classified[index] = classified[index] with { Classification = classification };
            }

            ApplySwissBatchBlock(classified);

            var blocked = matchesIncomplete
                          || classified.Any(path => path.Classification.State == PathApplyState.Blocked);
            var destinationsToApply = classified
                .Where(path => path.Classification.State == PathApplyState.ToApply && path.Read.Destination is not null)
                .Select(path => path.Read.Destination!.Id)
                .Distinct()
                .ToArray();
            evaluations.Add(new QualificationSourceEvaluation(
                source,
                Applicable: !blocked && destinationsToApply.Length > 0,
                destinationsToApply,
                classified,
                matchesIncomplete,
                HasPlayedMatches: true));
        }

        return evaluations;
    }

    /// <summary>
    /// Qualification sources that destination <paramref name="destination"/> can apply.
    /// </summary>
    internal static IReadOnlyList<StructureApplicableQualificationSourceDto> ApplicableSourcesForDestination(
        Stage destination,
        IReadOnlyList<Stage> stages,
        IReadOnlyList<QualificationSourceEvaluation> evaluations)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(evaluations);

        if (destination.Status == StageStatus.Completed)
        {
            return [];
        }

        var names = stages.ToDictionary(stage => stage.Id, stage => stage.Name.Value);
        var result = new List<StructureApplicableQualificationSourceDto>();
        foreach (var evaluation in evaluations)
        {
            if (!evaluation.Applicable
                || !evaluation.DestinationStageIdsToApply.Contains(destination.Id))
            {
                continue;
            }

            var also = evaluation.DestinationStageIdsToApply
                .Where(id => !id.Equals(destination.Id))
                .Select(id => names.GetValueOrDefault(id) ?? id.Value.ToString())
                .ToArray();
            result.Add(new StructureApplicableQualificationSourceDto(
                evaluation.Source.Id.Value,
                evaluation.Source.Name.Value,
                also.Length == 0 ? null : also));
        }

        return result;
    }

    private static void ApplySwissBatchBlock(List<ClassifiedQualificationPath> classified)
    {
        var writes = classified
            .Where(path => path.Read.Destination is not null)
            .Select(path => (
                Destination: path.Read.Destination!,
                Fingerprint: path.Read.Path.Destination.TargetsForm || path.Read.Path.Destination.TargetsPopulation
                    ? FormPathResolutionKey.FromQualification(path.Read.Source.Id, path.Read.Path)
                    : null,
                EntryId: path.Read.ExpectedEntryId))
            .ToArray();
        foreach (var departure in SwissFormPathReapply.PlanDepartureCandidates(writes))
        {
            if (!SwissFormPathReapply.OccupiesSlot(departure.Destination, departure.EntryId))
            {
                continue;
            }

            for (var index = 0; index < classified.Count; index++)
            {
                var current = classified[index];
                if (current.Classification.State == PathApplyState.AlreadyDone)
                {
                    continue;
                }

                classified[index] = current with
                {
                    Classification = PathApplyClassification.Blocked(
                        BlockedInboundCodes.SwissPreviousTeamOccupiesSlot,
                        occupantEntryId: departure.EntryId)
                };
            }

            return;
        }
    }
}

/// <summary>
/// One evaluated qualification source.
/// </summary>
internal sealed record QualificationSourceEvaluation(
    Stage Source,
    bool Applicable,
    IReadOnlyList<StageId> DestinationStageIdsToApply,
    IReadOnlyList<ClassifiedQualificationPath> Paths,
    bool MatchesIncomplete,
    bool HasPlayedMatches);

/// <summary>
/// One qualification path with its apply classification.
/// </summary>
internal sealed record ClassifiedQualificationPath(
    QualificationPathRead Read,
    PathApplyClassification Classification);
