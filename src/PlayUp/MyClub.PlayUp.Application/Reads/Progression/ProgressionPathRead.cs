// -----------------------------------------------------------------------
// <copyright file="ProgressionPathRead.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// One evaluated progression path of a decided confrontation.
/// </summary>
/// <param name="Source">Phase that owns the confrontation.</param>
/// <param name="Fixture">Materialized confrontation.</param>
/// <param name="Path">Progression path.</param>
/// <param name="Destination">Destination phase when it belongs to the competition.</param>
/// <param name="ExpectedEntryId">Team selected by the confrontation outcome.</param>
/// <param name="Satisfaction">Destination satisfaction, or <see langword="null"/> when the destination is missing.</param>
internal sealed record ProgressionPathRead(
    Stage Source,
    Fixture Fixture,
    ProgressionPath Path,
    Stage? Destination,
    EntryId ExpectedEntryId,
    DestinationSatisfaction.Kind? Satisfaction);

/// <summary>
/// Collects decided progression confrontations with the same readiness as Needs Attention.
/// </summary>
internal static class ProgressionPathReads
{
    /// <summary>
    /// Collects every decided confrontation of <paramref name="source"/> that still has progression work or a recorded outcome.
    /// Unplayed or undecided confrontations are omitted.
    /// </summary>
    internal static IReadOnlyList<ProgressionConfrontationRead> Collect(
        Stage source,
        IReadOnlyList<Stage> stages,
        IReadOnlyList<MatchAttentionSlice> matches)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matches);

        var paths = source.Regulation.ProgressionRules?.Paths ?? [];
        var pairKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in paths)
        {
            pairKeys.Add(path.SourcePairKey);
        }

        if (source.CupShape is not null)
        {
            foreach (var pair in source.BracketPairs)
            {
                pairKeys.Add(pair.PairKey);
            }
        }

        var confrontations = new List<ProgressionConfrontationRead>();
        foreach (var round in source.Rounds)
        {
            foreach (var fixture in round.Fixtures)
            {
                if (string.IsNullOrWhiteSpace(fixture.BracketPairKey)
                    || !pairKeys.Contains(PairKey.Create(fixture.BracketPairKey).Value))
                {
                    continue;
                }

                if (fixture.Attachments.Count == 0
                    || !FixtureConfrontationSnapshotAssembler.AreLegsReadyForResolution(fixture, matches))
                {
                    continue;
                }

                FixtureOutcome outcome;
                try
                {
                    var snapshot = FixtureConfrontationSnapshotAssembler.Assemble(fixture, matches);
                    outcome = FixtureOutcomeResolver.Resolve(
                        Stage.ResolveEffectiveTieFormat(round, source.Regulation),
                        snapshot);
                }
                catch (Exception exception) when (exception is DomainException or ApplicationFailureException)
                {
                    continue;
                }

                var sourcePairKey = PairKey.Create(fixture.BracketPairKey).Value;
                var fixturePaths = paths
                    .Where(path => string.Equals(path.SourcePairKey, sourcePairKey, StringComparison.Ordinal))
                    .ToArray();
                var reads = new List<ProgressionPathRead>(fixturePaths.Length);
                foreach (var path in fixturePaths)
                {
                    ProgressionInstruction instruction;
                    try
                    {
                        instruction = ProgressionApplier.Apply(path, sourcePairKey, outcome);
                    }
                    catch (Exception exception) when (exception is DomainException or ApplicationFailureException)
                    {
                        continue;
                    }

                    var destination = stages.FirstOrDefault(stage => stage.Id.Equals(path.Destination.StageId));
                    DestinationSatisfaction.Kind? satisfaction = destination is null
                        ? null
                        : DestinationSatisfaction.EvaluateProgression(
                            destination,
                            source.Id,
                            path,
                            instruction.EntryId);
                    reads.Add(new ProgressionPathRead(
                        source,
                        fixture,
                        path,
                        destination,
                        instruction.EntryId,
                        satisfaction));
                }

                var intraPhase = CupIntraPhaseFormProgression.ListFeedTargets(source, sourcePairKey, outcome);
                if (reads.Count == 0 && intraPhase.Count == 0)
                {
                    continue;
                }

                confrontations.Add(new ProgressionConfrontationRead(
                    source,
                    fixture,
                    outcome,
                    reads,
                    intraPhase));
            }
        }

        return confrontations;
    }
}

/// <summary>
/// One decided confrontation and the progression writes it would perform.
/// </summary>
internal sealed record ProgressionConfrontationRead(
    Stage Source,
    Fixture Fixture,
    FixtureOutcome Outcome,
    IReadOnlyList<ProgressionPathRead> Paths,
    IReadOnlyList<(string SlotKey, EntryId EntryId)> IntraPhaseTargets);
