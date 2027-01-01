// -----------------------------------------------------------------------
// <copyright file="StructureInboundArrivalAssembler.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Adds the expected teams and the source match progress to an inbound composition.
/// Seats and counts stay untouched: gates and gauges read them, and an expected team must not open any of them.
/// </summary>
internal static class StructureInboundArrivalAssembler
{
    /// <summary>
    /// Match progress of every phase that owns qualification rules, when its planned matches are known.
    /// </summary>
    internal static IReadOnlyDictionary<StageId, StructureInboundSourceProgressDto> SourceProgress(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchAttentionSlice>> matchesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matchesByStage);

        var result = new Dictionary<StageId, StructureInboundSourceProgressDto>();
        if (!competition.Capabilities.CanProgress)
        {
            return result;
        }

        foreach (var source in stages)
        {
            if (source.Regulation.QualificationRules is not { Paths.Count: > 0 })
            {
                continue;
            }

            var matches = matchesByStage.TryGetValue(source.Id, out var loaded) ? loaded : [];
            var (finished, planned) = QualificationApplyReadiness.CountMatches(competition, source, matches);
            if (planned > 0)
            {
                result[source.Id] = new StructureInboundSourceProgressDto(source.Id.Value, finished, planned);
            }
        }

        return result;
    }

    /// <summary>
    /// Returns <paramref name="composition"/> with the expected teams of <paramref name="destination"/>.
    /// </summary>
    internal static StructureInboundCompositionDto? Attach(
        StructureInboundCompositionDto? composition,
        Competition competition,
        Stage destination,
        IReadOnlyList<QualificationSourceEvaluation> qualificationEvaluations,
        IReadOnlyList<ProgressionConfrontationEvaluation> progressionEvaluations,
        IReadOnlyDictionary<StageId, StructureInboundSourceProgressDto> sourceProgress)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(qualificationEvaluations);
        ArgumentNullException.ThrowIfNull(progressionEvaluations);
        ArgumentNullException.ThrowIfNull(sourceProgress);

        if (composition is null || destination.Status == StageStatus.Completed)
        {
            return composition;
        }

        var names = competition.Entries.ToDictionary(entry => entry.Id, entry => entry.DisplayName);
        var arrivals = new Dictionary<string, StructureInboundArrivalDto>(StringComparer.Ordinal);
        foreach (var evaluation in qualificationEvaluations.Where(source => !source.MatchesIncomplete))
        {
            foreach (var path in evaluation.Paths)
            {
                Add(
                    StructureInboundFeedKey.Qualification(evaluation.Source.Id, path.Read.Path),
                    path.Read.Destination,
                    path.Read.ExpectedEntryId,
                    path.Classification.State,
                    evaluation.Applicable);
            }
        }

        foreach (var evaluation in progressionEvaluations)
        {
            foreach (var path in evaluation.Paths)
            {
                Add(
                    StructureInboundFeedKey.Progression(evaluation.Source.Id, path.Read.Path),
                    path.Read.Destination,
                    path.Read.ExpectedEntryId,
                    path.Classification.State,
                    evaluation.Applicable);
            }
        }

        var sources = composition.Rules
            .Where(rule => rule.QualificationPath is not null)
            .Select(rule => new StageId(rule.SourceStageId))
            .Distinct()
            .Where(sourceProgress.ContainsKey)
            .Select(id => sourceProgress[id])
            .ToArray();
        return composition with
        {
            Rules =
            [
                .. composition.Rules.Select(rule => arrivals.TryGetValue(rule.FeedKey, out var arrival)
                    ? rule with { Arrival = arrival }
                    : rule)
            ],
            Sources = sources.Length == 0 ? null : sources
        };

        void Add(string feedKey, Stage? target, EntryId entryId, PathApplyState state, bool applicable)
        {
            if (state == PathApplyState.AlreadyDone || target is null || !target.Id.Equals(destination.Id))
            {
                return;
            }

            arrivals[feedKey] = new StructureInboundArrivalDto(
                entryId.Value,
                names.GetValueOrDefault(entryId),
                applicable ? StructureInboundArrivalState.ToApply : StructureInboundArrivalState.Blocked);
        }
    }
}
