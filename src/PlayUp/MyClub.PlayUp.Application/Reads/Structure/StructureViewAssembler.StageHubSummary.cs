// -----------------------------------------------------------------------
// <copyright file="StructureViewAssembler.StageHubSummary.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

public static partial class StructureViewAssembler
{
    private sealed record StageHubRegulationConfrontationSlice(
        StageRegulation Regulation,
        IReadOnlyList<StructureQualificationIntentDto>? QualificationIntents,
        IReadOnlyList<StructureProgressionIntentDto>? ProgressionIntents,
        int QualificationPathCount,
        int ProgressionPathCount,
        bool HasTie,
        IReadOnlyList<StructureConfrontationSegmentDto>? ConfrontationSegments,
        StructureCupShapeDto? CupShape,
        IReadOnlyList<StructureCupTreeRoundReadDto>? CupTreeRounds,
        int? NumberOfLegs,
        bool? AggregateScoring,
        bool HasAwayGoalsRule,
        bool HasTieExtraTime,
        bool HasTiePenaltyShootout);

    private sealed record StageHubRankingsAndConstraintsSlice(
        IReadOnlyList<StructureFinalRankingDto>? FinalRankings,
        IReadOnlyList<StructureDrawConstraintDto>? DrawConstraints);

    private sealed record StageHubWorkspaceAssembliesSlice(
        bool IsRootComposition,
        EntrySetProjection Composition,
        EntrySetProjection ManualEntries,
        int? CompositionCapacity,
        StructureDrawExecutionBadge? DrawExecutionBadge,
        IReadOnlyList<MatchSummaryRow> Summaries,
        IReadOnlyList<string> StructureIssues,
        StructureFormatKind? FormatKind,
        StructureInboundCompositionDto? InboundComposition,
        StructureMaterializeDto? Materialize,
        StructureStageLifecycleDto Lifecycle,
        int CompositionBandResolved,
        int? SchematicOccupiedPlaceCount,
        PhaseRosterPresentationKind? PhaseRosterPresentation,
        StructureDematerializeDto? Dematerialize,
        StructureMatchProductionPresentationDto? MatchProductionPresentation,
        int? CupEntryRoundConfrontationCount);

    private static StructureStageHubSummaryDto BuildStageHubSummary(
        Competition competition,
        Stage stage,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<string> flowIssues,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyList<StructureResolutionOccupantDto>? resolutionOccupants,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        CompetitionFlowAnalysis flowAnalysis,
        IReadOnlyList<QualificationSourceEvaluation> qualificationEvaluations,
        IReadOnlyList<ProgressionConfrontationEvaluation> progressionEvaluations,
        IReadOnlyDictionary<StageId, StructureInboundSourceProgressDto> sourceProgress,
        IReadOnlyDictionary<Guid, IReadOnlyList<StructureResolutionOccupantDto>> resolutionByStage)
    {
        var regulationSlice = BuildStageHubRegulationAndConfrontationSlice(
            competition,
            stage,
            drawsByStage,
            competitionStages,
            matchSummariesByStage,
            penaltiesByStage);
        var rankingsSlice = BuildStageHubRankingsAndDrawConstraints(stage, regulationSlice);
        var workspaceSlice = BuildStageHubWorkspaceAssemblies(
            competition,
            stage,
            drawsByStage,
            competitionStages,
            flowIssues,
            matchSummariesByStage,
            penaltiesByStage,
            regulationSlice,
            flowAnalysis);
        return AssembleStageHubSummaryDtoAndFinalizeDrawLaunch(
            competition,
            stage,
            drawsByStage,
            competitionStages,
            resolutionOccupants,
            penaltiesByStage,
            regulationSlice,
            rankingsSlice,
            workspaceSlice,
            qualificationEvaluations,
            progressionEvaluations,
            sourceProgress,
            resolutionByStage);
    }

    private static StageHubRegulationConfrontationSlice BuildStageHubRegulationAndConfrontationSlice(
        Competition competition,
        Stage stage,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var regulation = stage.Regulation;
        var qualificationIntents = StructureQualProgHubIntentsMapper.MapQualificationIntents(
            stage,
            regulation.QualificationRules);
        var progressionIntents = StructureQualProgHubIntentsMapper.MapProgressionIntents(
            stage,
            regulation.ProgressionRules);
        var qualificationPathCount = regulation.QualificationRules?.Paths.Count ?? 0;
        var progressionPathCount = regulation.ProgressionRules?.Paths.Count ?? 0;
        var storedTie = regulation.TieFormat
                        ?? stage.Rounds.Select(round => round.TieFormat).FirstOrDefault(tie => tie is not null);
        var hasTie = storedTie is not null;
        var confrontationSegments = stage.Rounds.Count > 0
            ? stage.CupShape is not null
                ? CupTreeReadSupport.BuildConfrontationSegments(stage)
                : BuildConfrontationSegments(stage)
            : null;
        var cupShape = CupTreeReadSupport.MapCupShape(stage);
        var cupTreeRounds = stage.CupShape is null
            ? null
            : CupTreeReadSupport.AssembleCupTreeRounds(
                competition,
                stage,
                drawsByStage.For(stage.Id),
                competitionStages,
                matchSummariesByStage,
                penaltiesByStage);
        int? numberOfLegs;
        bool? aggregateScoring;
        bool hasAwayGoalsRule;
        bool hasTieExtraTime;
        bool hasTiePenaltyShootout;
        if (confrontationSegments is { Count: > 0 })
        {
            var first = confrontationSegments[0];
            numberOfLegs = first.NumberOfLegs;
            aggregateScoring = first.AggregateScoring;
            hasAwayGoalsRule = first.HasAwayGoalsRule;
            hasTieExtraTime = first.HasTieExtraTime;
            hasTiePenaltyShootout = first.HasTiePenaltyShootout;
        }
        else if (hasTie)
        {
            var tie = storedTie!;
            numberOfLegs = tie.NumberOfLegs;
            aggregateScoring = tie.AggregateScoring;
            hasAwayGoalsRule = tie.AwayGoalsRule is not null;
            hasTieExtraTime = tie.ExtraTimeRule is not null;
            hasTiePenaltyShootout = tie.PenaltyShootoutRule is not null;
        }
        else
        {
            numberOfLegs = null;
            aggregateScoring = null;
            hasAwayGoalsRule = false;
            hasTieExtraTime = false;
            hasTiePenaltyShootout = false;
        }

        return new StageHubRegulationConfrontationSlice(
            regulation,
            qualificationIntents,
            progressionIntents,
            qualificationPathCount,
            progressionPathCount,
            hasTie,
            confrontationSegments,
            cupShape,
            cupTreeRounds,
            numberOfLegs,
            aggregateScoring,
            hasAwayGoalsRule,
            hasTieExtraTime,
            hasTiePenaltyShootout);
    }

    private static StageHubRankingsAndConstraintsSlice BuildStageHubRankingsAndDrawConstraints(
        Stage stage,
        StageHubRegulationConfrontationSlice regulationSlice)
    {
        var placement = regulationSlice.Regulation.FinalRankingRules;
        var draw = regulationSlice.Regulation.DrawRules;
        IReadOnlyList<StructureFinalRankingDto>? finalRankings = placement?.Paths
            .OrderBy(path => path.Rank)
            .Select(path =>
            {
                var fixture = stage.FindFixtureByBracketPairKey(path.SourcePairKey);
                var matchNumber = fixture is not null
                    ? ConfrontationDisplayOrdinal.TryGetForFixture(stage, fixture.Id)
                    : ConfrontationDisplayOrdinal.TryGetForPairKey(stage, path.SourcePairKey);
                return new StructureFinalRankingDto(
                    path.Rank,
                    path.Outcome,
                    path.SourcePairKey,
                    path.SourcePairKey,
                    fixture?.Id.Value,
                    matchNumber);
            })
            .ToArray();
        IReadOnlyList<StructureDrawConstraintDto>? drawConstraints = draw?.Constraints
            .Select(constraint => new StructureDrawConstraintDto(
                constraint.ConstraintType,
                constraint.Enforcement,
                constraint.MaxPerGroup))
            .ToArray();

        return new StageHubRankingsAndConstraintsSlice(finalRankings, drawConstraints);
    }

    private static StageHubWorkspaceAssembliesSlice BuildStageHubWorkspaceAssemblies(
        Competition competition,
        Stage stage,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<string> flowIssues,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        StageHubRegulationConfrontationSlice regulationSlice,
        CompetitionFlowAnalysis flowAnalysis)
    {
        var regulation = regulationSlice.Regulation;
        var draw = regulation.DrawRules;
        var isRootComposition = StructureStageInboundTopology.IsRootComposition(stage, competitionStages);
        var composition = BuildEntrySetProjection(competition, stage.CompositionEntries);
        var manualEntries = BuildEntrySetProjection(competition, stage.ManualEntries);
        var compositionCapacity = StageCompositionCapacity.Resolve(competition, stage, competitionStages);
        var drawExecutionBadge = ResolveDrawExecutionBadge(stage, drawsByStage.For(stage.Id), draw is not null);
        IReadOnlyList<MatchSummaryRow> summaries = [];
        if (matchSummariesByStage is not null
            && matchSummariesByStage.TryGetValue(stage.Id, out var loadedSummaries))
        {
            summaries = loadedSummaries;
        }

        var structureIssues = BuildStructureIssues(
            competition,
            stage,
            drawsByStage.For(stage.Id),
            competitionStages,
            penaltiesByStage,
            flowIssues,
            draw is not null,
            drawExecutionBadge,
            compositionCapacity);
        var formatKind = StructureSkeleton.InferFormat(stage);
        var inboundComposition = StructureInboundCompositionAssembler.Assemble(
            competition,
            stage,
            drawsByStage.For(stage.Id),
            competitionStages,
            penaltiesByStage,
            matchSummariesByStage);
        var materialize = StructureMaterializeAssembler.Assemble(
            competition,
            stage,
            drawsByStage.For(stage.Id),
            competitionStages,
            summaries,
            penaltiesByStage,
            inboundComposition,
            matchSummariesByStage);
        var lifecycle = StructureStageLifecycleAssembler.Assemble(
            new StructureStageLifecycleInput(
                competition,
                stage,
                competitionStages,
                drawsByStage,
                structureIssues,
                summaries,
                formatKind,
                draw is not null,
                regulation.QualificationRules is not null,
                regulation.ProgressionRules is not null,
                isRootComposition,
                composition.Count,
                compositionCapacity,
                manualEntries.Count,
                drawExecutionBadge,
                materialize,
                penaltiesByStage,
                matchSummariesByStage,
                flowAnalysis));

        var compositionBandResolved = StructureCompositionGaugeAssembler.ResolveResolvedSeatCount(
            stage,
            competitionStages,
            composition.Count,
            inboundComposition,
            compositionCapacity);

        var schematicOccupiedPlaceCount = ResolveSchematicOccupiedPlaceCount(
            competition,
            stage,
            drawsByStage.For(stage.Id),
            competitionStages,
            penaltiesByStage,
            compositionCapacity,
            formatKind);

        PhaseRosterPresentationKind? phaseRosterPresentation = null;
        if (stage.Status == StageStatus.Ready && !isRootComposition)
        {
            phaseRosterPresentation = PhaseRosterPresentationClassifier.Classify(
                competition,
                stage,
                drawsByStage.For(stage.Id),
                competitionStages,
                penaltiesByStage,
                matchSummariesByStage);
        }

        var dematerialize = StructureDematerializeAssembler.Assemble(competition, stage, summaries);
        var hasDrawRules = regulation.DrawRules is not null;
        var matchProductionPresentation = StructureMatchProductionPresentationAssembler.Assemble(
            new StructureMatchProductionPresentationAssembler.Input(
                competition,
                stage,
                drawsByStage.For(stage.Id),
                competitionStages,
                formatKind,
                materialize,
                dematerialize,
                CountAttachedMatches(stage),
                regulationSlice.NumberOfLegs,
                MapDefaultTieFormat(regulation.TieFormat),
                compositionCapacity,
                compositionBandResolved,
                phaseRosterPresentation,
                lifecycle,
                hasDrawRules,
                drawExecutionBadge,
                inboundComposition,
                penaltiesByStage,
                matchSummariesByStage));

        var cupEntryRoundConfrontationCount = formatKind == StructureFormatKind.Cup && regulationSlice.CupShape is null
            ? CupLegacyEntryRoundConfrontationCountRead.TryResolve(stage)
            : null;

        return new StageHubWorkspaceAssembliesSlice(
            isRootComposition,
            composition,
            manualEntries,
            compositionCapacity,
            drawExecutionBadge,
            summaries,
            structureIssues,
            formatKind,
            inboundComposition,
            materialize,
            lifecycle,
            compositionBandResolved,
            schematicOccupiedPlaceCount,
            phaseRosterPresentation,
            dematerialize,
            matchProductionPresentation,
            cupEntryRoundConfrontationCount);
    }

    private static StructureStageHubSummaryDto AssembleStageHubSummaryDtoAndFinalizeDrawLaunch(
        Competition competition,
        Stage stage,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<StructureResolutionOccupantDto>? resolutionOccupants,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        StageHubRegulationConfrontationSlice regulationSlice,
        StageHubRankingsAndConstraintsSlice rankingsSlice,
        StageHubWorkspaceAssembliesSlice workspaceSlice,
        IReadOnlyList<QualificationSourceEvaluation> qualificationEvaluations,
        IReadOnlyList<ProgressionConfrontationEvaluation> progressionEvaluations,
        IReadOnlyDictionary<StageId, StructureInboundSourceProgressDto> sourceProgress,
        IReadOnlyDictionary<Guid, IReadOnlyList<StructureResolutionOccupantDto>> resolutionByStage)
    {
        var regulation = regulationSlice.Regulation;
        var match = regulation.MatchRules;
        var standing = regulation.StandingRules;
        var draw = regulation.DrawRules;
        var placement = regulation.FinalRankingRules;

        var summary = new StructureStageHubSummaryDto(
            stage.Id.Value,
            stage.Name.Value,
            stage.Status,
            CountStageTeams(competition, stage),
            CountAttachedMatches(stage),
            stage.Groups.Count,
            stage.Rounds.Count,
            CountMatchdaysWithAttachedMatches(stage),
            StructureSkeleton.ResolveConfiguredMatchdayCount(stage, workspaceSlice.FormatKind),
            stage.PlaceableSlotCount,
            match.Duration.NumberOfPeriods,
            match.Duration.DurationPerPeriod,
            match.ExtraTimePolicy is not null,
            match.ExtraTimePolicy?.NumberOfPeriods,
            match.ExtraTimePolicy?.DurationPerPeriod,
            match.PenaltyShootoutPolicy is not null,
            match.PenaltyShootoutPolicy?.InitialKicksPerTeam,
            standing is not null,
            standing?.Points.WinPoints,
            standing?.Points.DrawPoints,
            standing?.Points.LossPoints,
            draw is not null,
            draw?.Mode,
            draw?.PotRules?.NumberOfPots,
            regulation.QualificationRules is not null,
            regulationSlice.QualificationPathCount,
            regulation.ProgressionRules is not null,
            regulationSlice.ProgressionPathCount,
            regulationSlice.HasTie,
            regulationSlice.NumberOfLegs,
            regulationSlice.AggregateScoring,
            new StructureDrawCreateLaunchDto(true, null),
            regulationSlice.HasAwayGoalsRule,
            regulationSlice.HasTieExtraTime,
            regulationSlice.HasTiePenaltyShootout,
            standing?.RankingCriteria,
            placement is not null,
            placement?.Paths.Count ?? 0,
            rankingsSlice.FinalRankings,
            workspaceSlice.FormatKind,
            stage.SwissSettings?.RoundCount,
            match.AdministrativeResultPolicy.ForfeitWinnerGoals,
            match.AdministrativeResultPolicy.ForfeitLoserGoals,
            draw?.SeedingRules?.NumberOfSeeds,
            rankingsSlice.DrawConstraints,
            MapDefaultsBinding(stage),
            regulationSlice.ConfrontationSegments,
            BuildStageActions(competition, stage, drawsByStage.For(stage.Id), competitionStages),
            regulationSlice.QualificationIntents,
            regulationSlice.ProgressionIntents,
            workspaceSlice.StructureIssues,
            PhaseRosterPresentation: workspaceSlice.PhaseRosterPresentation,
            StructureIssueSemantics: OrganizerProblemSemanticsResolver.CollectStructureIssueSemantics(
                workspaceSlice.StructureIssues),
            HalfTimeDuration: match.Duration.HalfTimeDuration,
            DirectAssignmentCount: stage.DirectAssignments.Count,
            CompositionEntryCount: workspaceSlice.Composition.Count,
            CompositionEntryIds: workspaceSlice.Composition.EntryIds,
            CompositionCapacity: workspaceSlice.CompositionCapacity,
            CompositionPreviewNames: workspaceSlice.Composition.PreviewNames,
            CompositionIneligibleCount: workspaceSlice.Composition.IneligibleCount,
            ManualEntryCount: workspaceSlice.ManualEntries.Count,
            ManualEntryIds: workspaceSlice.ManualEntries.EntryIds,
            ManualEntryPreviewNames: workspaceSlice.ManualEntries.PreviewNames,
            ManualEntryIneligibleCount: workspaceSlice.ManualEntries.IneligibleCount,
            IsRootComposition: workspaceSlice.IsRootComposition,
            GroupCapacities: stage.Groups.Count == 0 ? null : [.. stage.Groups.Select(group => group.Capacity)],
            DefaultTieFormat: MapDefaultTieFormat(regulation.TieFormat),
            DrawExecutionBadge: workspaceSlice.DrawExecutionBadge,
            Materialize: workspaceSlice.Materialize,
            Dematerialize: workspaceSlice.Dematerialize,
            Lifecycle: workspaceSlice.Lifecycle,
            InboundComposition: StructureInboundArrivalAssembler.Attach(
                workspaceSlice.InboundComposition,
                competition,
                stage,
                qualificationEvaluations,
                progressionEvaluations,
                sourceProgress),
            CompositionBandResolvedCount: workspaceSlice.CompositionBandResolved,
            SchematicOccupiedPlaceCount: workspaceSlice.SchematicOccupiedPlaceCount,
            MatchProductionPresentation: workspaceSlice.MatchProductionPresentation,
            ResolutionOccupants: resolutionOccupants,
            CompositionEntryPots: BuildCompositionEntryPots(stage, workspaceSlice.FormatKind),
            CupShape: regulationSlice.CupShape,
            CupTreeRounds: regulationSlice.CupTreeRounds,
            CupEntryRoundConfrontationCount: workspaceSlice.CupEntryRoundConfrontationCount,
            HasHeterogeneousGroupCapacities: stage.Groups.Count > 0 && stage.UniformGroupCapacity is null,
            HeadToHeadMode: standing?.HeadToHeadMode,
            InboundPopulationCount: StructurePopulationVolume.InboundConfiguredVolume(competitionStages, stage.Id),
            ExpectedPopulationCount: StructurePopulationVolume.ExpectedOccupancy(stage, competitionStages),
            ReceivesCompetitionDefaults: stage.ReceivesCompetitionDefaults,
            ApplicableQualificationSources: QualificationApplyOpportunity.ApplicableSourcesForDestination(
                stage,
                competitionStages,
                qualificationEvaluations),
            ApplicableProgressionSources: ProgressionApplyOpportunity.ApplicableSourcesForDestination(
                stage,
                competitionStages,
                progressionEvaluations),
            BlockedInboundSources: BlockedInboundAssembler.ForDestination(
                competition,
                stage,
                competitionStages,
                drawsByStage,
                resolutionByStage,
                qualificationEvaluations,
                progressionEvaluations),
            QualificationRulesVersion: ContentVersion.Of(regulation.QualificationRules),
            ProgressionRulesVersion: ContentVersion.Of(regulation.ProgressionRules),
            FinalRankingRulesVersion: ContentVersion.Of(regulation.FinalRankingRules));

        var swissGenerate = workspaceSlice.FormatKind == StructureFormatKind.Swiss
            ? SwissNextRoundPreviewAssembler.ToReadinessDto(
                SwissNextRoundPlanning.Evaluate(
                    competition,
                    stage,
                    workspaceSlice.Summaries,
                    competitionStages,
                    penaltiesByStage))
            : null;

        // DrawCreateLaunch on summary is provisional until Evaluate runs here.
        return summary with
        {
            DrawCreateLaunch = StructureDrawCreateLaunchGate.Evaluate(
                competition,
                stage,
                drawsByStage.For(stage.Id),
                competitionStages,
                summary,
                workspaceSlice.DrawExecutionBadge,
                workspaceSlice.Summaries),
            SwissGenerateNextRound = swissGenerate
        };
    }
}
