// -----------------------------------------------------------------------
// <copyright file="PrepareStage.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: configuration gates then WhoFeeds then local <see cref="Stage.Prepare"/>.
/// </summary>
/// <remarks>
/// Hosts must call this use case for Draft → Ready — not <see cref="Stage.Prepare"/> alone.
/// Domain validates local structure and local path destinations only.
/// Application validates outbound StageId/SlotKey destinations and WhoFeeds (inbound).
/// Null <c>Round.TieFormat</c> is allowed (no override; effective format inherits the stage default,
/// else single leg via <c>TieFormat.ResolveEffective</c>) — same contract as ApplyDraw / materialize.
/// </remarks>
public static class PrepareStage
{
    /// <summary>
    /// Throws when Prepare must be refused, without changing any stage.
    /// The command and the reads share this rule.
    /// </summary>
    /// <param name="competition">Competition owning the stages.</param>
    /// <param name="target">Stage to prepare.</param>
    /// <param name="drawsByStage">Draws keyed by stage.</param>
    /// <param name="competitionStages">All competition stages (already loaded).</param>
    public static void EnsureReady(
        Competition competition,
        Stage target,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competition);
        EnsureStageGates(target, drawsByStage, competitionStages);
        EnsureNoParallelRootChampionships(target, competitionStages);

        if (CupPrepareBracketReadiness.ShouldSurfaceCupBracketInvalidBlocker(target))
        {
            throw new ApplicationFailureException(
                $"Stage '{target.Id}' prepare refused: cup entry bracket shape is invalid.",
                ApplicationErrorCodes.CupStageBracketInvalid);
        }

        EnsureStructureGraph(competition, target, drawsByStage, competitionStages);
    }

    /// <summary>
    /// Validates configuration gates and global slot feeds when needed, then prepares the stage.
    /// </summary>
    /// <param name="target">Stage to prepare.</param>
    /// <param name="drawsByStage">Draws keyed by stage.</param>
    /// <param name="competitionStages">All competition stages (already loaded).</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <returns>Per-slot resolutions when feeds were validated; empty when the stage has no slots.</returns>
    public static IReadOnlyList<SlotFeedResolution> Execute(
        Stage target,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Stage> competitionStages,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(clock);

        EnsureStageGates(target, drawsByStage, competitionStages);
        CupCanonicalBracketTopologyGate.EnsureBeforePrepare(target);
        var resolutions = ResolveSlotFeeds(target, drawsByStage, competitionStages);
        target.Prepare(clock);
        return resolutions;
    }

    private static void EnsureStageGates(
        Stage target,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(competitionStages);

        EnsureStageInCompetition(target, competitionStages);
        EnsureOutboundPathDestinations(target, competitionStages);
        StagePrepareAttributionGuard.Ensure(target);
        EnsurePrepareGateDiagnostics(target, competitionStages, drawsByStage);
        CupCanonicalBracketTopologyGate.EnsureValidShape(target);
        var cupRegime = CupPrepareBracketRegimeResolver.Resolve(target);
        if (CupPrepareBracketReadiness.RejectsCanonicalPowerOfTwo(target, cupRegime))
        {
            throw new ApplicationFailureException(
                $"Stage '{target.Id}' prepare refused: cup entry bracket shape is invalid.",
                ApplicationErrorCodes.CupStageBracketInvalid);
        }

        if (target.IsSwiss)
        {
            EnsureSwissInboundVolume(target, competitionStages);
        }

        _ = ResolveSlotFeeds(target, drawsByStage, competitionStages);
        target.EnsureCanPrepare();
    }

    private static IReadOnlyList<SlotFeedResolution> ResolveSlotFeeds(
        Stage target,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Stage> competitionStages)
    {
        if (target.Slots.Count == 0)
        {
            return [];
        }

        var snapshot = SlotFeedSnapshotAssembler.Assemble(target, drawsByStage.For(target.Id), competitionStages);
        var resolutions = SlotFeedResolver.ResolveAll(snapshot);

        var failures = resolutions
            .Where(r => r.Status is FeedResolutionStatus.InvalidFeed or FeedResolutionStatus.MultipleFeeds)
            .ToArray();
        if (failures.Length == 0) return resolutions;
        var summary = string.Join(
            ", ",
            failures.Select(f => $"{f.SlotKey}:{f.Status}"));
        throw new ApplicationFailureException(
            $"Stage '{target.Id}' slot feeds are invalid: {summary}.",
            ApplicationErrorCodes.SlotFeedsInvalid);
    }

    private static void EnsureNoParallelRootChampionships(Stage target, IReadOnlyList<Stage> competitionStages)
    {
        if (!ParallelRootChampionshipGuard.HasViolation(competitionStages))
        {
            return;
        }

        if (StructureSkeleton.InferFormat(target) is not StructureFormatKind.Championship
            || !StructureStageInboundTopology.IsRootComposition(target, competitionStages))
        {
            return;
        }

        throw new ApplicationFailureException(
            ParallelRootChampionshipGuard.RefusalMessage,
            ApplicationErrorCodes.InvalidStructureIntent);
    }

    private static void EnsureStructureGraph(
        Competition competition,
        Stage target,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Stage> competitionStages)
    {
        var analysis = CompetitionFlowAnalyzer.Analyze(competition, competitionStages, drawsByStage);
        var invalid = analysis.Feed
            .Concat(analysis.Topology)
            .Concat(analysis.Capacity)
            .Concat(analysis.Execution)
            .Concat(analysis.Result)
            .Where(diagnostic => diagnostic.StageId == target.Id.Value)
            .Select(diagnostic => diagnostic.Code)
            .Concat(StructurePathDestinationIssues.Build(target, competitionStages))
            .Where(CompetitionFlowAnalyzer.IsStructureGraphGateIssue)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (invalid.Length > 0)
        {
            throw new ApplicationFailureException(
                $"Stage '{target.Id}' prepare refused: {string.Join(", ", invalid)}.",
                ApplicationErrorCodes.StructureGraphInvalid);
        }
    }

    /// <summary>
    /// Applies Prepare Gate policy on CompetitionFlowAnalyzer facts for the target stage.
    /// </summary>
    private static void EnsurePrepareGateDiagnostics(
        Stage target,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage)
    {
        var execution = CompetitionFlowAnalyzer.AnalyzeExecution([target]);
        var capacity = CompetitionFlowAnalyzer.AnalyzeCapacity(competitionStages);
        var topology = CompetitionFlowAnalyzer.AnalyzeTopology(competitionStages, drawsByStage);

        var gateCodes = execution
            .Concat(capacity)
            .Concat(topology)
            .Where(diagnostic =>
                diagnostic.StageId == target.Id.Value
                && CompetitionFlowAnalyzer.IsPrepareGateIssue(diagnostic.Code))
            .Select(diagnostic => diagnostic.Code)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (gateCodes.Length == 0)
        {
            return;
        }

        var primary = gateCodes[0];
        var code = primary switch
        {
            CompetitionFlowAnalyzer.ConfrontationUndecidable => ApplicationErrorCodes.ConfrontationUndecidable,
            CompetitionFlowAnalyzer.CycleDetected => ApplicationErrorCodes.StructureCycleDetected,
            CompetitionFlowAnalyzer.RoutingNondeterminism => ApplicationErrorCodes.RoutingNondeterminism,
            CompetitionFlowAnalyzer.OverCapacityEdge => ApplicationErrorCodes.OverCapacityEdge,
            CompetitionFlowAnalyzer.OverExtraction => ApplicationErrorCodes.OverExtraction,
            CompetitionFlowAnalyzer.MissingQualificationSourceGroup => ApplicationErrorCodes.QualificationGroupNotFound,
            _ => ApplicationErrorCodes.SlotFeedsInvalid
        };

        throw new ApplicationFailureException(
            $"Stage '{target.Id}' prepare refused: {string.Join(", ", gateCodes)}.",
            code);
    }

    /// <summary>
    /// Swiss-only volume gate. <see cref="CompetitionFlowAnalyzer.IsPrepareGateIssue"/> stays unchanged,
    /// so Cup and Groups are not refused for <see cref="CompetitionFlowAnalyzer.OverCapacityEdge"/>.
    /// </summary>
    private static void EnsureSwissInboundVolume(Stage target, IReadOnlyList<Stage> competitionStages)
    {
        if (target.SwissSettings?.TeamCount is not { } teamCount)
        {
            return;
        }

        var inbound = StructurePopulationVolume.InboundConfiguredVolume(competitionStages, target.Id);
        if (inbound <= teamCount)
        {
            return;
        }

        throw new ApplicationFailureException(
            $"Stage '{target.Id}' prepare refused: inbound volume {inbound} exceeds Swiss team count {teamCount}.",
            ApplicationErrorCodes.OverCapacityEdge);
    }

    private static void EnsureStageInCompetition(
        Stage target,
        IReadOnlyList<Stage> competitionStages)
    {
        if (competitionStages.Any(s => s.Id.Equals(target.Id)))
        {
            return;
        }

        throw new ApplicationFailureException(
            $"Stage '{target.Id}' is not part of the competition stages list.",
            ApplicationErrorCodes.StageNotInCompetition);
    }

    /// <summary>
    /// Outbound Qualification / Progression destinations must exist in the competition
    /// and expose the declared SlotKey.
    /// </summary>
    private static void EnsureOutboundPathDestinations(
        Stage source,
        IReadOnlyList<Stage> competitionStages)
    {
        if (source.Regulation.QualificationRules is { } qualification)
        {
            foreach (var path in qualification.Paths)
            {
                if (path.Destination.TargetsPopulation)
                {
                    EnsureOutboundPopulationDestination(
                        source,
                        competitionStages,
                        path.Destination.StageId,
                        "Qualification");
                    continue;
                }

                if (path.Destination.TargetsForm)
                {
                    EnsureOutboundFormDestination(
                        source,
                        competitionStages,
                        path.Destination.StageId,
                        "Qualification");
                    continue;
                }

                if (path.Destination.TargetsGroup)
                {
                    EnsureOutboundGroupDestination(
                        source,
                        competitionStages,
                        path.Destination.StageId,
                        path.Destination.GroupId!.Value,
                        "Qualification");
                    continue;
                }

                EnsureOutboundDestination(
                    source,
                    competitionStages,
                    path.Destination.StageId,
                    path.Destination.SlotKey!,
                    "Qualification");
            }
        }

        if (source.Regulation.ProgressionRules is not { } progression)
        {
            return;
        }

        foreach (var path in progression.Paths)
        {
            if (path.Destination.TargetsPopulation)
            {
                EnsureOutboundPopulationDestination(
                    source,
                    competitionStages,
                    path.Destination.StageId,
                    "Progression");
                continue;
            }

            if (path.Destination.TargetsForm)
            {
                EnsureOutboundFormDestination(
                    source,
                    competitionStages,
                    path.Destination.StageId,
                    "Progression");
                continue;
            }

            if (path.Destination.TargetsGroup)
            {
                EnsureOutboundGroupDestination(
                    source,
                    competitionStages,
                    path.Destination.StageId,
                    path.Destination.GroupId!.Value,
                    "Progression");
                continue;
            }

            EnsureOutboundDestination(
                source,
                competitionStages,
                path.Destination.StageId,
                path.Destination.SlotKey!,
                "Progression");
        }
    }

    [SuppressMessage("ReSharper", "ParameterOnlyUsedForPreconditionCheck.Local", Justification = "False positive")]
    private static void EnsureOutboundPopulationDestination(
        Stage source,
        IReadOnlyList<Stage> competitionStages,
        StageId destinationStageId,
        string mechanism)
    {
        if (destinationStageId.Equals(source.Id))
        {
            throw new ApplicationFailureException(
                $"{mechanism} population destination cannot target the source stage (use a slot destination for intra-phase placement).",
                ApplicationErrorCodes.DanglingFeedTarget);
        }

        if (competitionStages.Any(s => s.Id.Equals(destinationStageId)))
        {
            return;
        }

        throw new ApplicationFailureException(
            $"{mechanism} destination stage '{destinationStageId}' is not part of the competition stages list.",
            ApplicationErrorCodes.StageNotInCompetition);
    }

    /// <summary>
    /// ForForm is allowed only toward Championship / Swiss-shaped stages (authoring matrix).
    /// Not a Domain invariant — Prepare/API gate only.
    /// </summary>
    [SuppressMessage("ReSharper", "ParameterOnlyUsedForPreconditionCheck.Local", Justification = "False positive")]
    private static void EnsureOutboundFormDestination(
        Stage source,
        IReadOnlyList<Stage> competitionStages,
        StageId destinationStageId,
        string mechanism)
    {
        if (destinationStageId.Equals(source.Id))
        {
            throw new ApplicationFailureException(
                $"{mechanism} form destination cannot target the source stage.",
                ApplicationErrorCodes.DanglingFeedTarget);
        }

        var destination = competitionStages.FirstOrDefault(s => s.Id.Equals(destinationStageId))
                          ?? throw new ApplicationFailureException(
                              $"{mechanism} destination stage '{destinationStageId}' is not part of the competition stages list.",
                              ApplicationErrorCodes.StageNotInCompetition);

        if (IsFormPlacementEligible(destination))
        {
            return;
        }

        throw new ApplicationFailureException(
            $"{mechanism} form destination requires a Championship or Swiss stage structure.",
            ApplicationErrorCodes.DanglingFeedTarget);
    }

    /// <summary>
    /// Returns whether a stage can receive a form destination: Championship or Swiss.
    /// </summary>
    internal static bool IsFormPlacementEligible(Stage destination) =>
        destination.IsSwiss
        || (destination.Matchdays.Count > 0 && destination.Groups.Count == 0);

    private static void EnsureOutboundDestination(
        Stage source,
        IReadOnlyList<Stage> competitionStages,
        StageId destinationStageId,
        SlotKey slotKey,
        string mechanism)
    {
        if (destinationStageId.Equals(source.Id))
        {
            return;
        }

        var destination = competitionStages.FirstOrDefault(s => s.Id.Equals(destinationStageId))
                          ?? throw new ApplicationFailureException(
                              $"{mechanism} destination stage '{destinationStageId}' is not part of the competition stages list.",
                              ApplicationErrorCodes.StageNotInCompetition);

        if (destination.FindSlot(slotKey.Value) is not null)
        {
            return;
        }

        throw new ApplicationFailureException(
            $"{mechanism} destination slot '{slotKey}' was not found on stage '{destination.Id}'.",
            ApplicationErrorCodes.DanglingFeedTarget);
    }

    private static void EnsureOutboundGroupDestination(
        Stage source,
        IReadOnlyList<Stage> competitionStages,
        StageId destinationStageId,
        GroupId groupId,
        string mechanism)
    {
        if (destinationStageId.Equals(source.Id))
        {
            return;
        }

        var destination = competitionStages.FirstOrDefault(s => s.Id.Equals(destinationStageId))
                          ?? throw new ApplicationFailureException(
                              $"{mechanism} destination stage '{destinationStageId}' is not part of the competition stages list.",
                              ApplicationErrorCodes.StageNotInCompetition);

        if (destination.FindGroup(groupId) is not null)
        {
            return;
        }

        throw new ApplicationFailureException(
            $"{mechanism} destination group '{groupId}' was not found on stage '{destination.Id}'.",
            ApplicationErrorCodes.DanglingFeedTarget);
    }
}
