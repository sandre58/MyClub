// -----------------------------------------------------------------------
// <copyright file="ApplyProgressionOutcome.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Progression;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: resolve fixture outcome and apply progression paths
/// to destination population and/or Place (Auto dual-write).
/// </summary>
/// <remarks>
/// Preflights destinations before any mutation (known orchestration failures → zero writes).
/// Population targets call population resolution apply;
/// Place targets dual-write population membership then slot resolution apply.
/// Persistence: caller loads source/destination Stages and <em>all stage matches needed for cup coherence</em>
/// (not only the finished fixture legs), invokes this use case, then calls <c>IUnitOfWork.SaveChangesAsync</c> once.
/// </remarks>
public static class ApplyProgressionOutcome
{
    /// <summary>
    /// Applies progression for a fixture onto already-loaded competition stages.
    /// </summary>
    /// <param name="sourceStage">Stage that owns the finished fixture.</param>
    /// <param name="fixtureId">Fixture whose outcome drives progression.</param>
    /// <param name="matches">All legs attached to <paramref name="fixtureId" />.</param>
    /// <param name="competitionStages">Full competition stage list.</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="coherenceMatches">
    /// Matches on the source stage (and cross-phase destinations when applicable) used for cup-pair coherence and deferred
    /// fill.
    /// When omitted, defaults to <paramref name="matches" /> (fixture legs only).
    /// </param>
    /// <returns>
    /// Applied progression instructions; empty only when the stage has no ProgressionRules.
    /// Rules present but no Path for the fixture PairKey → fail-closed configuration error.
    /// </returns>
    public static IReadOnlyList<ProgressionInstruction> Execute(
        Stage sourceStage,
        FixtureId fixtureId,
        IReadOnlyList<Match> matches,
        IReadOnlyList<Stage> competitionStages,
        IClock clock,
        IReadOnlyList<Match>? coherenceMatches = null)
    {
        ArgumentNullException.ThrowIfNull(sourceStage);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(clock);
        var effectiveCoherence = coherenceMatches is null or { Count: 0 } ? matches : coherenceMatches;

        var canonicalSource = ResolveCanonicalStage(sourceStage.Id, competitionStages);
        var fixture = canonicalSource.GetFixture(fixtureId);
        var rules = canonicalSource.Regulation.ProgressionRules;
        if (rules is null
            && canonicalSource.CupShape is null
            && string.IsNullOrWhiteSpace(fixture.BracketPairKey))
        {
            return [];
        }

        var tieFormat = ResolveRoundTieFormat(canonicalSource, fixtureId);
        EnsureFixtureMatchCoherence(canonicalSource, fixture, matches, tieFormat);

        var sourcePairKey = ResolveSourcePairKey(fixture);
        var snapshot = FixtureConfrontationSnapshotAssembler.Assemble(fixture, matches);
        var outcome = FixtureOutcomeResolver.Resolve(tieFormat, snapshot);

        var formInstructions = CupIntraPhaseFormProgression.Apply(
            canonicalSource,
            sourcePairKey,
            outcome,
            effectiveCoherence,
            clock,
            competitionStages);

        if (rules is null)
        {
            return formInstructions;
        }

        var paths = rules.Paths
            .Where(p => string.Equals(p.SourcePairKey, sourcePairKey, StringComparison.Ordinal))
            .ToArray();

        if (paths.Length == 0)
        {
            return canonicalSource.CupShape is not null
                ? formInstructions
                : throw new ApplicationFailureException(
                    $"Progression rules are configured but no path matches source pair key '{sourcePairKey}' for fixture '{fixtureId}'.",
                    ApplicationErrorCodes.ProgressionPathNotFound);
        }

        var pathInstructions = paths
            .Select(path => ProgressionApplier.Apply(path, sourcePairKey, outcome))
            .ToArray();

        var destinations = new Stage[pathInstructions.Length];
        for (var i = 0; i < pathInstructions.Length; i++)
        {
            var instruction = pathInstructions[i];
            var destination = ResolveCanonicalStage(instruction.StageId, competitionStages);
            switch (instruction.TargetsSlot)
            {
                case true when destination.FindSlot(instruction.SlotKey) is null:
                    throw new ApplicationFailureException(
                        $"Progression destination slot '{instruction.SlotKey}' was not found on stage '{destination.Id}'.",
                        ApplicationErrorCodes.DanglingFeedTarget);
                case true:
                    CupPlaceableSlotDestinationGuard.EnsureSlotDestination(destination, instruction.SlotKey!);
                    break;
            }

            if (instruction.TargetsGroup && destination.FindGroup(instruction.GroupId!.Value) is null)
            {
                throw new ApplicationFailureException(
                    $"Progression destination group '{instruction.GroupId}' was not found on stage '{destination.Id}'.",
                    ApplicationErrorCodes.DanglingFeedTarget);
            }

            destinations[i] = destination;
        }

        for (var i = 0; i < pathInstructions.Length; i++)
        {
            var instruction = pathInstructions[i];
            if (!instruction.TargetsSlot)
            {
                continue;
            }

            SlotOccupancyConflictGuard.EnsureCompatible(
                destinations[i],
                new SlotAssignmentInstruction(instruction.StageId, instruction.SlotKey!, instruction.EntryId));
        }

        for (var i = 0; i < pathInstructions.Length; i++)
        {
            var instruction = pathInstructions[i];
            var path = paths[i];
            var provenance = ResolutionProvenanceFactory.ForProgressionApply(
                canonicalSource.Id,
                path,
                outcome);
            var destinationSnapshots = MaterializedParticipantSnapshots.FromMatches(
                effectiveCoherence.Where(match => match.StageId.Equals(destinations[i].Id)));
            string? formFingerprint = null;
            EntryId? previousFormWitness = null;
            if (path.Destination.TargetsForm)
            {
                formFingerprint = FormPathResolutionKey.FromProgression(canonicalSource.Id, path);
                SwissFormPathReapply.Ensure(
                    destinations[i],
                    formFingerprint,
                    instruction.EntryId,
                    destinationSnapshots);
                previousFormWitness = SwissFormPathReapply.PreviousUnplacedWitness(
                    destinations[i],
                    formFingerprint,
                    instruction.EntryId);
            }

            destinations[i].AddResolvedPopulationEntry(instruction.EntryId, clock, provenance);

            // Form: Path.Destination.TargetsForm retains Placement intent; materialization is
            // AddResolvedPopulationEntry only (no second Composition write).
            if (formFingerprint is not null)
            {
                destinations[i].RecordFormPathResolution(formFingerprint, instruction.EntryId);
                if (previousFormWitness is { } previous && !previous.Equals(instruction.EntryId))
                {
                    destinations[i].RemoveResolvedPopulationEntry(previous, clock, destinationSnapshots);
                }
            }

            if (instruction.TargetsGroup)
            {
                destinations[i].ApplyResolvedGroupEntry(
                    instruction.GroupId!.Value,
                    instruction.EntryId,
                    provenance,
                    destinationSnapshots);
            }
            else if (instruction.TargetsSlot)
            {
                destinations[i].ApplyResolvedEntry(
                    instruction.SlotKey!,
                    instruction.EntryId,
                    clock,
                    provenance,
                    destinationSnapshots);
                DeferredMatchParticipantFill.FillSlot(
                    destinations[i],
                    instruction.SlotKey!,
                    instruction.EntryId,
                    effectiveCoherence,
                    clock);
            }
        }

        return [.. formInstructions, .. pathInstructions];
    }

    /// <summary>
    /// Resolves the structural PairKey for Apply from the execution fixture.
    /// Requires <see cref="Fixture.BracketPairKey"/> (fail-closed).
    /// </summary>
    private static string ResolveSourcePairKey(Fixture fixture) =>
        !string.IsNullOrWhiteSpace(fixture.BracketPairKey)
            ? BracketPair.NormalizePairKey(fixture.BracketPairKey)
            : throw new ApplicationFailureException(
                $"Fixture '{fixture.Id}' has no BracketPairKey; cannot resolve progression paths.",
                ApplicationErrorCodes.FixtureInvalid);

    private static Stage ResolveCanonicalStage(
        StageId stageId,
        IReadOnlyList<Stage> competitionStages)
    {
        var stage = competitionStages.FirstOrDefault(s => s.Id.Equals(stageId));
        return stage
               ?? throw new ApplicationFailureException(
                   $"Stage '{stageId}' is not part of the competition stages list.",
                   ApplicationErrorCodes.StageNotInCompetition);
    }

    private static TieFormat ResolveRoundTieFormat(Stage stage, FixtureId fixtureId)
    {
        var round = stage.Rounds.FirstOrDefault(r => r.Fixtures.Any(f => f.Id.Equals(fixtureId)))
                    ?? throw new ApplicationFailureException(
                        $"Fixture '{fixtureId}' is not hosted by a Round (Matchday fixtures cannot drive Progression).",
                        ApplicationErrorCodes.TieFormatRequired);
        return Stage.ResolveEffectiveTieFormat(round, stage.Regulation);
    }

    private static void EnsureFixtureMatchCoherence(
        Stage canonicalSource,
        Fixture fixture,
        IReadOnlyList<Match> matches,
        TieFormat tieFormat)
    {
        if (fixture.Attachments.Count != tieFormat.NumberOfLegs)
        {
            throw new ApplicationFailureException(
                $"Fixture '{fixture.Id}' attachments count must equal TieFormat.NumberOfLegs ({tieFormat.NumberOfLegs}).",
                ApplicationErrorCodes.FixtureInvalid);
        }

        if (matches.Count != fixture.Attachments.Count)
        {
            throw new ApplicationFailureException(
                $"Fixture '{fixture.Id}' requires all attached matches to be provided.",
                ApplicationErrorCodes.FixtureInvalid);
        }

        var provided = matches.Select(m => m.Id).ToHashSet();
        foreach (var attachment in fixture.Attachments)
        {
            if (!provided.Contains(attachment.MatchId))
            {
                throw new ApplicationFailureException(
                    $"Match '{attachment.MatchId}' attached to fixture '{fixture.Id}' was not provided.",
                    ApplicationErrorCodes.FixtureInvalid);
            }
        }

        if (matches.Any(match => !fixture.MatchIds.Contains(match.Id)
                                 || !match.StageId.Equals(canonicalSource.Id)
                                 || !match.CompetitionId.Equals(canonicalSource.CompetitionId)))
        {
            throw new ApplicationFailureException(
                $"Fixture '{fixture.Id}' is not coherently bound to the provided matches.",
                ApplicationErrorCodes.FixtureInvalid);
        }
    }
}
