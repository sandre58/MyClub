// -----------------------------------------------------------------------
// <copyright file="ProgressionApplyOpportunity.cs" company="Stéphane ANDRE">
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
/// Confrontations whose progression can be offered as an Overview or Structure action.
/// A confrontation is applicable when at least one write still needs applying and none of its writes is blocked.
/// </summary>
internal static class ProgressionApplyOpportunity
{
    /// <summary>
    /// Evaluates every decided confrontation once for Overview and Structure.
    /// </summary>
    internal static IReadOnlyList<ProgressionConfrontationEvaluation> EvaluateAll(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchAttentionSlice>> matchesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matchesByStage);

        if (!competition.Capabilities.CanProgress)
        {
            return [];
        }

        var evaluations = new List<ProgressionConfrontationEvaluation>();
        foreach (var source in stages)
        {
            var matches = matchesByStage.TryGetValue(source.Id, out var loaded) ? loaded : [];
            var earlierWrites = new List<InboundWrite>();
            foreach (var confrontation in ProgressionPathReads.Collect(source, stages, matches))
            {
                var evaluation = Evaluate(confrontation, earlierWrites);
                evaluations.Add(evaluation);
                if (evaluation.Applicable)
                {
                    earlierWrites.AddRange(evaluation.Paths.Select(ToWrite));
                }
            }
        }

        return evaluations;
    }

    /// <summary>
    /// Progression sources that destination <paramref name="destination"/> can apply.
    /// </summary>
    internal static IReadOnlyList<StructureApplicableProgressionSourceDto> ApplicableSourcesForDestination(
        Stage destination,
        IReadOnlyList<Stage> stages,
        IReadOnlyList<ProgressionConfrontationEvaluation> evaluations)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(evaluations);

        if (destination.Status == StageStatus.Completed)
        {
            return [];
        }

        var names = stages.ToDictionary(stage => stage.Id, stage => stage.Name.Value);
        var result = new List<StructureApplicableProgressionSourceDto>();
        foreach (var source in stages)
        {
            var applicable = evaluations
                .Where(evaluation =>
                    evaluation.Source.Id.Equals(source.Id)
                    && evaluation.Applicable
                    && evaluation.DestinationStageIdsToApply.Contains(destination.Id))
                .ToArray();
            if (applicable.Length == 0)
            {
                continue;
            }

            var also = applicable
                .SelectMany(evaluation => evaluation.DestinationStageIdsToApply)
                .Where(id => !id.Equals(destination.Id))
                .Distinct()
                .Select(id => names.GetValueOrDefault(id) ?? id.Value.ToString())
                .ToArray();
            result.Add(new StructureApplicableProgressionSourceDto(
                source.Id.Value,
                source.Name.Value,
                [.. applicable.Select(evaluation => evaluation.Fixture.Id.Value)],
                also.Length == 0 ? null : also,
                applicable.Any(evaluation => evaluation.AlsoAdvancesInSourceCup) ? true : null));
        }

        return result;
    }

    /// <summary>
    /// Overview progression actions: one grouped action per source with external writes, plus internal-only cup advances.
    /// </summary>
    internal static IReadOnlyList<OverviewActionDto> OverviewActions(
        IReadOnlyList<Stage> stages,
        IReadOnlyList<ProgressionConfrontationEvaluation> evaluations,
        IReadOnlyDictionary<Guid, Guid> fixtureToMatch)
    {
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(evaluations);
        ArgumentNullException.ThrowIfNull(fixtureToMatch);

        var names = stages.ToDictionary(stage => stage.Id, stage => stage.Name.Value);
        var actions = new List<OverviewActionDto>();
        var groupedFixtures = new HashSet<Guid>();
        foreach (var source in stages)
        {
            var applicable = evaluations
                .Where(evaluation =>
                    evaluation.Source.Id.Equals(source.Id)
                    && evaluation.Applicable
                    && evaluation.DestinationStageIdsToApply.Count > 0)
                .ToArray();
            if (applicable.Length == 0)
            {
                continue;
            }

            foreach (var evaluation in applicable)
            {
                groupedFixtures.Add(evaluation.Fixture.Id.Value);
            }

            var first = applicable[0];
            var fixtureIds = applicable.Select(evaluation => evaluation.Fixture.Id.Value).ToArray();
            Guid? matchId = fixtureToMatch.TryGetValue(first.Fixture.Id.Value, out var mid) ? mid : null;
            var destinations = applicable
                .SelectMany(evaluation => evaluation.DestinationStageIdsToApply)
                .Distinct()
                .Select(id => names.GetValueOrDefault(id) ?? id.Value.ToString())
                .ToArray();
            var parameters = new Dictionary<string, string>
            {
                ["stageName"] = source.Name.Value,
                ["destinationStageNames"] = string.Join(", ", destinations)
            };
            if (applicable.Any(evaluation => evaluation.AlsoAdvancesInSourceCup))
            {
                parameters["alsoAdvancesInSourceCup"] = "true";
            }

            actions.Add(new OverviewActionDto(
                OverviewAssembler.ActionApplyProgression,
                false,
                source.Id.Value,
                MatchId: matchId,
                FixtureId: first.Fixture.Id.Value,
                Params: parameters,
                FixtureIds: fixtureIds));
        }

        foreach (var source in stages)
        {
            var internalOnly = evaluations
                .Where(evaluation =>
                    evaluation.Source.Id.Equals(source.Id)
                    && evaluation.Applicable
                    && evaluation.DestinationStageIdsToApply.Count == 0
                    && evaluation.AlsoAdvancesInSourceCup
                    && !groupedFixtures.Contains(evaluation.Fixture.Id.Value))
                .ToArray();
            if (internalOnly.Length == 0)
            {
                continue;
            }

            foreach (var evaluation in internalOnly)
            {
                groupedFixtures.Add(evaluation.Fixture.Id.Value);
            }

            var first = internalOnly[0];
            var fixtureIds = internalOnly.Select(evaluation => evaluation.Fixture.Id.Value).ToArray();
            Guid? matchId = fixtureToMatch.TryGetValue(first.Fixture.Id.Value, out var internalMid)
                ? internalMid
                : null;
            var parameters = new Dictionary<string, string>
            {
                ["stageName"] = source.Name.Value,
                ["alsoAdvancesInSourceCup"] = "true"
            };

            actions.Add(new OverviewActionDto(
                OverviewAssembler.ActionApplyProgression,
                false,
                source.Id.Value,
                MatchId: matchId,
                FixtureId: first.Fixture.Id.Value,
                Params: parameters,
                FixtureIds: fixtureIds));
        }

        return actions;
    }

    private static InboundWrite ToWrite(ClassifiedProgressionPath path) => new(
        path.Read.Destination,
        path.Read.Path.Destination,
        path.Read.ExpectedEntryId,
        path.Classification.State);

    /// <summary>
    /// Evaluates one confrontation as it will be applied, after the earlier ones of the same source.
    /// </summary>
    /// <param name="confrontation">Decided confrontation to evaluate.</param>
    /// <param name="earlierWrites">Writes of the source's applicable confrontations that are applied first.</param>
    private static ProgressionConfrontationEvaluation Evaluate(
        ProgressionConfrontationRead confrontation,
        List<InboundWrite> earlierWrites)
    {
        var classified = new List<ClassifiedProgressionPath>(confrontation.Paths.Count);
        foreach (var path in confrontation.Paths)
        {
            classified.Add(new ClassifiedProgressionPath(path, PathApplyClassifier.ClassifyProgression(path)));
        }

        var overflow = PathApplyClassifier.GroupOverflow(
        [
            .. earlierWrites,
            .. classified.Select(ToWrite)
        ]);
        foreach (var (position, classification) in overflow)
        {
            var index = position - earlierWrites.Count;
            classified[index] = classified[index] with { Classification = classification };
        }

        ApplySwissBatchBlock(classified);

        var intra = ClassifyIntraPhase(confrontation);
        var blocked = classified.Any(path => path.Classification.State == PathApplyState.Blocked)
                      || intra.Classification.State == PathApplyState.Blocked;
        var destinationsToApply = classified
            .Where(path => path.Classification.State == PathApplyState.ToApply && path.Read.Destination is not null)
            .Select(path => path.Read.Destination!.Id)
            .Distinct()
            .ToArray();
        var alsoAdvances = intra.Classification.State == PathApplyState.ToApply;
        var applicable = !blocked
                         && (destinationsToApply.Length > 0 || alsoAdvances);
        return new ProgressionConfrontationEvaluation(
            confrontation.Source,
            confrontation.Fixture,
            applicable,
            destinationsToApply,
            alsoAdvances,
            classified,
            intra);
    }

    private static ClassifiedIntraPhaseProgression ClassifyIntraPhase(ProgressionConfrontationRead confrontation)
    {
        if (confrontation.IntraPhaseTargets.Count == 0)
        {
            return new ClassifiedIntraPhaseProgression(PathApplyClassification.AlreadyDone, null, null);
        }

        var source = confrontation.Source;
        if (source.Status == StageStatus.Completed)
        {
            return new ClassifiedIntraPhaseProgression(
                PathApplyClassification.Blocked(BlockedInboundCodes.SourceCupCompleted),
                null,
                null);
        }

        PathApplyClassification? pending = null;
        foreach (var target in confrontation.IntraPhaseTargets)
        {
            var classification = ClassifyIntraPhaseTarget(source, target.SlotKey, target.EntryId);
            if (classification.State == PathApplyState.Blocked)
            {
                return new ClassifiedIntraPhaseProgression(
                    PathApplyClassification.Blocked(
                        BlockedInboundCodes.SourceCupConflict,
                        classification.SlotKey,
                        classification.OccupantEntryId),
                    classification,
                    target.SlotKey);
            }

            if (classification.State == PathApplyState.ToApply)
            {
                pending = classification;
            }
        }

        return new ClassifiedIntraPhaseProgression(
            pending ?? PathApplyClassification.AlreadyDone,
            pending,
            pending?.SlotKey);
    }

    private static PathApplyClassification ClassifyIntraPhaseTarget(
        Stage source,
        string slotKey,
        EntryId expectedEntryId)
    {
        if (source.FindSlot(slotKey) is null)
        {
            return PathApplyClassification.Blocked(BlockedInboundCodes.TargetMissing, slotKey);
        }

        var occupant = source.FindSlot(slotKey)?.EntryId;
        if (occupant is { } current && current.Equals(expectedEntryId))
        {
            return PathApplyClassification.AlreadyDone;
        }

        if (source.DirectAssignments.Any(assignment =>
                string.Equals(assignment.SlotKey, slotKey, StringComparison.Ordinal))
            || occupant is not null)
        {
            return PathApplyClassification.Blocked(
                OccupiedIntraPhaseCode(source, slotKey, expectedEntryId),
                slotKey,
                occupant);
        }

        var roundSlots = IntraPhaseRoundSlotKeys(source, slotKey);
        if (source.Slots.Any(slot =>
                roundSlots.Contains(slot.SlotKey)
                && slot.EntryId is { } other
                && other.Equals(expectedEntryId)
                && !string.Equals(slot.SlotKey, slotKey, StringComparison.Ordinal)))
        {
            var other = source.Slots.First(slot =>
                roundSlots.Contains(slot.SlotKey)
                && slot.EntryId is { } entry
                && entry.Equals(expectedEntryId)
                && !string.Equals(slot.SlotKey, slotKey, StringComparison.Ordinal));
            return PathApplyClassification.Blocked(
                BlockedInboundCodes.TeamInAnotherSlot,
                other.SlotKey,
                expectedEntryId);
        }

        return PathApplyClassification.ToApply;
    }

    private static HashSet<string> IntraPhaseRoundSlotKeys(Stage source, string slotKey)
    {
        var pair = source.BracketPairs.FirstOrDefault(candidate =>
            string.Equals(candidate.SlotAKey, slotKey, StringComparison.Ordinal)
            || string.Equals(candidate.SlotBKey, slotKey, StringComparison.Ordinal));
        if (pair is null)
        {
            return [slotKey];
        }

        return
        [
            .. source.BracketPairs
                .Where(candidate => candidate.RoundNumber == pair.RoundNumber)
                .SelectMany(candidate => new[] { candidate.SlotAKey, candidate.SlotBKey })
        ];
    }

    private static string OccupiedIntraPhaseCode(Stage source, string slotKey, EntryId expectedEntryId)
    {
        var slot = source.FindSlot(slotKey);
        if (slot?.EntryId is { } occupant && occupant.Equals(expectedEntryId))
        {
            return BlockedInboundCodes.SlotResultChanged;
        }

        if (source.DirectAssignments.Any(assignment =>
                string.Equals(assignment.SlotKey, slotKey, StringComparison.Ordinal)))
        {
            return BlockedInboundCodes.ManualAssignment;
        }

        return slot?.ResolutionProvenance?.Kind switch
        {
            ResolutionProvenanceKind.Direct => BlockedInboundCodes.ManualAssignment,
            ResolutionProvenanceKind.Draw => BlockedInboundCodes.DrawOccupant,
            ResolutionProvenanceKind.Qualification or ResolutionProvenanceKind.Progression =>
                BlockedInboundCodes.OtherPathOccupant,
            _ => BlockedInboundCodes.UnknownOccupant
        };
    }

    private static void ApplySwissBatchBlock(List<ClassifiedProgressionPath> classified)
    {
        var writes = classified
            .Where(path => path.Read.Destination is not null)
            .Select(path => (
                Destination: path.Read.Destination!,
                Fingerprint: path.Read.Path.Destination.TargetsForm
                    ? FormPathResolutionKey.FromProgression(path.Read.Source.Id, path.Read.Path)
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
/// One evaluated progression confrontation.
/// </summary>
internal sealed record ProgressionConfrontationEvaluation(
    Stage Source,
    Fixture Fixture,
    bool Applicable,
    IReadOnlyList<StageId> DestinationStageIdsToApply,
    bool AlsoAdvancesInSourceCup,
    IReadOnlyList<ClassifiedProgressionPath> Paths,
    ClassifiedIntraPhaseProgression IntraPhase);

/// <summary>
/// One progression path with its apply classification.
/// </summary>
internal sealed record ClassifiedProgressionPath(
    ProgressionPathRead Read,
    PathApplyClassification Classification);

/// <summary>
/// Intra-phase cup advancement of one confrontation.
/// </summary>
internal sealed record ClassifiedIntraPhaseProgression(
    PathApplyClassification Classification,
    PathApplyClassification? OccupantClassification,
    string? SlotKey);
