// -----------------------------------------------------------------------
// <copyright file="StructureViewAssembler.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Assembles <see cref="StructureViewDto"/> from Competition + loaded stages.
/// </summary>
public static class StructureViewAssembler
{
    /// <summary>Blocker: fewer Active entries than EntryRules.MinimumTeams.</summary>
    public const string BlockerInsufficientParticipants = "InsufficientParticipants";

    /// <summary>Blocker: no primary stage.</summary>
    public const string BlockerMissingStage = "MissingStage";

    /// <summary>Blocker: primary stage has no structure.</summary>
    public const string BlockerMissingStructure = "MissingStructure";

    /// <summary>Blocker: Groups format without PotRules.</summary>
    public const string BlockerMissingPotRules = "MissingPotRules";

    /// <summary>Hub ready-band i18n segment when <see cref="StructureReadinessDto.ReadyForNextSlice"/> is true.</summary>
    public const string NextStepNone = "None";

    public const string NextStepRunDraw = "RunDraw";
    public const string NextStepBuildSchedule = "BuildSchedule";
    public const string NextStepRunSwissRounds = "RunSwissRounds";

    public const string NextStepApplyDraw = "ApplyDraw";

    /// <summary>Blocker: Cup slots not a power of two.</summary>
    public const string BlockerCupBracketInvalid = "CupBracketInvalid";

    /// <summary>Blocker: Qualif/Prog graph or inbound WhoFeeds conflicts (Draft persistable; Ready/Prepare blocked).</summary>
    public const string BlockerStructureGraphInvalid = "StructureGraphInvalid";

    /// <summary>Blocker: necessary confrontation cannot always decide a draw (Prepare Gate; not GraphInvalid).</summary>
    public const string BlockerConfrontationUndecidable = "ConfrontationUndecidable";

    /// <summary>Blocker: structural over-capacity on a phase (Prepare Gate; not GraphInvalid).</summary>
    public const string BlockerOverCapacityEdge = "OverCapacityEdge";

    /// <summary>Blocker: outbound extraction exceeds source capacity (Prepare Gate; not GraphInvalid).</summary>
    public const string BlockerOverExtraction = "OverExtraction";

    /// <summary>Action: add participant.</summary>
    public const string ActionAddEntry = "AddEntry";

    /// <summary>Action: configure structure.</summary>
    public const string ActionConfigureStructure = "ConfigureStructure";

    /// <summary>Per-phase action: explicit skeleton rebuild (destructive).</summary>
    public const string ActionRebuildStructure = "RebuildStructure";

    /// <summary>Per-phase action: rename stage (locale).</summary>
    public const string ActionRenameStage = "RenameStage";

    /// <summary>Per-phase action: add matchday (locale).</summary>
    public const string ActionAddMatchday = "AddMatchday";

    /// <summary>Per-phase action: add group (locale).</summary>
    public const string ActionAddGroup = "AddGroup";

    /// <summary>Per-phase action: add round (locale).</summary>
    public const string ActionAddRound = "AddRound";

    /// <summary>Per-phase action: add slot (locale).</summary>
    public const string ActionAddSlot = "AddSlot";

    /// <summary>Per-phase action: assign entry to Cup slot (manual placement).</summary>
    public const string ActionAssignEntryToSlot = "AssignEntryToSlot";

    /// <summary>Per-phase action: clear Cup DirectAssignment.</summary>
    public const string ActionClearSlotAssignment = "ClearSlotAssignment";

    /// <summary>Per-phase action: assign entry to group (manual placement).</summary>
    public const string ActionAssignEntryToGroup = "AssignEntryToGroup";

    /// <summary>Per-phase action: clear group membership (manual).</summary>
    public const string ActionClearEntryFromGroup = "ClearEntryFromGroup";

    /// <summary>Per-phase action: replace the team on a group seat.</summary>
    public const string ActionReplaceEntryInGroup = "ReplaceEntryInGroup";

    /// <summary>Per-phase action: place several teams in one group.</summary>
    public const string ActionAssignEntriesToGroup = "AssignEntriesToGroup";

    /// <summary>Per-phase action: atomically set a group's membership.</summary>
    public const string ActionSetGroupEntries = "SetGroupEntries";

    /// <summary>Per-phase action: set match generation format (locale).</summary>
    public const string ActionReplaceMatchGenerationFormat = "ReplaceMatchGenerationFormat";

    /// <summary>Per-phase action: set Swiss planned rounds (locale).</summary>
    public const string ActionReplaceSwissSettings = "ReplaceSwissSettings";

    /// <summary>Action: replace regulation.</summary>
    public const string ActionReplaceRegulation = "ReplaceRegulation";

    /// <summary>Action: add an additional competition stage (thin authoring).</summary>
    public const string ActionAddCompetitionStage = "AddCompetitionStage";

    /// <summary>Per-phase action: remove this stage (with peer dependency scrubbing).</summary>
    public const string ActionRemoveStage = "RemoveStage";

    /// <summary>Per-phase action: replace qualification rules.</summary>
    public const string ActionReplaceQualificationRules = "ReplaceQualificationRules";

    /// <summary>Per-phase action: replace progression rules.</summary>
    public const string ActionReplaceProgressionRules = "ReplaceProgressionRules";

    /// <summary>Specialize MatchRules (unbind changed heritable parts).</summary>
    public const string ActionReplaceMatchRules = "ReplaceMatchRules";

    /// <summary>Specialize StandingRules (Draft/Ready Structure authoring).</summary>
    public const string ActionReplaceStandingRules = "ReplaceStandingRules";

    /// <summary>Rebind Match or Standing bundle to Competition defaults.</summary>
    public const string ActionBindToCompetition = "BindToCompetition";

    /// <summary>Replace or clear DrawRules.</summary>
    public const string ActionReplaceDrawRules = "ReplaceDrawRules";

    /// <summary>Replace manual entries set (manual population producers).</summary>
    public const string ActionReplaceManualEntries = "ReplaceManualEntries";

    /// <summary>Replace or clear stage default TieFormat.</summary>
    public const string ActionReplaceDefaultTieFormat = "ReplaceDefaultTieFormat";

    /// <summary>Replace or clear a Round TieFormat.</summary>
    public const string ActionReplaceRoundTieFormat = "ReplaceRoundTieFormat";

    /// <summary>Replace or clear FinalRankingRules (final competition ranks).</summary>
    public const string ActionReplaceFinalRankingRules = "ReplaceFinalRankingRules";

    /// <summary>Stage structure issue: qualification destination stage missing from competition.</summary>
    public const string IssueDanglingQualificationTarget = "DanglingQualificationTarget";

    /// <summary>Stage structure issue: qualification Place destination slot missing on target stage.</summary>
    public const string IssueMissingQualificationDestinationSlot = "MissingQualificationDestinationSlot";

    /// <summary>Stage structure issue: qualification Place destination group missing on target stage.</summary>
    public const string IssueMissingQualificationDestinationGroup = "MissingQualificationDestinationGroup";

    /// <summary>Stage structure issue: progression destination stage missing from competition.</summary>
    public const string IssueDanglingProgressionTarget = "DanglingProgressionTarget";

    /// <summary>Stage structure issue: progression destination slot missing on target stage.</summary>
    public const string IssueMissingProgressionDestinationSlot = "MissingProgressionDestinationSlot";

    /// <summary>Stage structure issue: progression destination group missing on target stage.</summary>
    public const string IssueMissingProgressionDestinationGroup = "MissingProgressionDestinationGroup";

    /// <summary>
    /// Stage structure issue: two persisted progression intents share the same round and outcome.
    /// Path-list rules are not scanned — legacy paths coalesce on read.
    /// </summary>
    public const string IssueDuplicateProgressionRoundOutcome = "DuplicateProgressionRoundOutcome";

    /// <summary>Stage structure issue: inbound WhoFeeds InvalidFeed (same-kind duplication).</summary>
    public const string IssueSlotFeedInvalid = CompetitionFlowAnalyzer.SlotFeedInvalid;

    /// <summary>Stage structure issue: inbound WhoFeeds MultipleFeeds (cross-kind rivalry).</summary>
    public const string IssueSlotFeedMultiple = CompetitionFlowAnalyzer.SlotFeedMultiple;

    /// <summary>Stage structure issue: inbound WhoFeeds Missing (empty slot — Signal Incomplete, not GraphInvalid).</summary>
    public const string IssueSlotFeedMissing = CompetitionFlowAnalyzer.SlotFeedMissing;

    /// <summary>Stage structure issue: necessary confrontation undecidable (Prepare Gate; not GraphInvalid).</summary>
    public const string IssueConfrontationUndecidable = CompetitionFlowAnalyzer.ConfrontationUndecidable;

    /// <summary>Stage structure issue: Qual/Prog cycle.</summary>
    public const string IssueCycleDetected = CompetitionFlowAnalyzer.CycleDetected;

    /// <summary>Stage structure issue: non-root phase unfed (Signal).</summary>
    public const string IssueNonRootUnfed = CompetitionFlowAnalyzer.NonRootUnfed;

    /// <summary>Stage structure issue: routing nondeterminism outside WhoFeeds.</summary>
    public const string IssueRoutingNondeterminism = CompetitionFlowAnalyzer.RoutingNondeterminism;

    /// <summary>Stage structure issue: over-capacity (Prepare Gate; not GraphInvalid).</summary>
    public const string IssueOverCapacityEdge = CompetitionFlowAnalyzer.OverCapacityEdge;

    /// <summary>Stage structure issue: over-extraction (Prepare Gate; not GraphInvalid).</summary>
    public const string IssueOverExtraction = CompetitionFlowAnalyzer.OverExtraction;

    /// <summary>Stage structure issue: source population shortfall (Signal).</summary>
    public const string IssueSourcePopulationShortfall = CompetitionFlowAnalyzer.SourcePopulationShortfall;

    /// <summary>Stage structure issue: destination population shortfall (Signal).</summary>
    public const string IssuePopulationShortfall = CompetitionFlowAnalyzer.PopulationShortfall;

    /// <summary>Stage structure issue: authored award unreachable (Result Signal).</summary>
    public const string IssueAuthoredAwardUnreachable = CompetitionFlowAnalyzer.AuthoredAwardUnreachable;

    /// <summary>
    /// Display-name order for entries and declared members (Teams: display name).
    /// </summary>
    private static readonly StringComparer DisplayNameComparer =
        StringComparer.Create(CultureInfo.CurrentCulture, true);

    /// <summary>
    /// Builds the Structure view.
    /// </summary>
    /// <param name="competition">Loaded competition.</param>
    /// <param name="stages">Stages loaded for <see cref="Competition.StageIds"/> (same order).</param>
    /// <param name="drawsByStage">Draws keyed by stage.</param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <param name="sheetMemberRefs">
    /// Optional sheet member references. When provided, declared members get
    /// <see cref="DeclaredMemberDto.ReferencedOnMatchSheet"/> without loading full matches.
    /// </param>
    /// <param name="matchSummariesByStage">
    /// Optional match list rows (home/away) for Structure materialize coverage. Empty when omitted.
    /// </param>
    /// <param name="resolutionByStage">
    /// Optional precomputed resolution occupants (one pass shared with Needs Attention).
    /// </param>
    /// <returns>Structure view DTO.</returns>
    public static StructureViewDto Assemble(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        IReadOnlyList<MatchSheetMemberRef>? sheetMemberRefs = null,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage = null,
        IReadOnlyDictionary<Guid, IReadOnlyList<StructureResolutionOccupantDto>>? resolutionByStage = null)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);

        using var scope = ReadScope.Open();
        scope.CountStructureViewBuild();
        var primary = ResolvePrimaryStage(competition, stages);
        var format = BuildFormatSummary(primary);
        var structure = BuildStructureSummary(primary);
        var participants = BuildParticipants(competition, sheetMemberRefs ?? []);
        var regulation = BuildRegulation(competition);
        var stageHubs = BuildStageHubSummaries(
            competition,
            stages,
            drawsByStage,
            matchSummariesByStage,
            resolutionByStage,
            penaltiesByStage);
        var attachedMatchCount = CountAttachedMatches(primary);
        var readiness = BuildReadiness(
            competition,
            primary,
            format.Kind,
            structure,
            attachedMatchCount,
            stageHubs,
            stages);
        var actions = BuildActions(competition);

        var view = new StructureViewDto(
            competition.Id.Value,
            competition.Name.Value,
            competition.Status,
            participants,
            format,
            regulation,
            structure,
            actions,
            readiness,
            stageHubs,
            null,
            competition.ShortName?.Value,
            competition.LogoMediaId?.Value,
            competition.ScheduledStart,
            competition.ScheduledEnd);

        // Presented diagnostics: one pass after hubs + readiness exist; no feedback into assembly.
        view = view with
        {
            Stages =
            [
                .. view.Stages.Select(stage => stage with
                {
                    PresentedIssueCodes = StructurePresentedStageDiagnostics.CollectPresentedIssueCodes(
                        view,
                        stage)
                })
            ]
        };

        var hubNextStep = StructureHubNextStepResolver.Decide(
            competition,
            stages,
            drawsByStage,
            view,
            matchSummariesByStage);

        return view with { HubNextStep = hubNextStep };
    }

    private static List<StructureStageHubSummaryDto> BuildStageHubSummaries(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyDictionary<Guid, IReadOnlyList<StructureResolutionOccupantDto>>? precomputedResolution,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var analysis = CompetitionFlowAnalyzer.Analyze(competition, stages, drawsByStage);
        var flowIssuesByStage = analysis.Feed
            .Concat(analysis.Topology)
            .Concat(analysis.Capacity)
            .Concat(analysis.Execution)
            .Concat(analysis.Result)
            .Where(diagnostic => diagnostic.StageId is not null)
            .GroupBy(diagnostic => diagnostic.StageId!.Value)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Select(d => d.Code)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray());

        var byId = stages.ToDictionary(stage => stage.Id);
        var resolutionByStage = precomputedResolution
                                ?? ResolutionFreshnessDetector.Evaluate(
                                    competition,
                                    stages,
                                    drawsByStage,
                                    matchSummariesByStage,
                                    penaltiesByStage);
        var ordered = new List<StructureStageHubSummaryDto>(competition.StageIds.Count);
        foreach (var stageId in competition.StageIds)
        {
            if (!byId.TryGetValue(stageId, out var stage))
            {
                continue;
            }

            flowIssuesByStage.TryGetValue(stage.Id.Value, out var flowIssues);
            resolutionByStage.TryGetValue(stage.Id.Value, out var resolutionOccupants);
            ordered.Add(
                BuildStageHubSummary(
                    competition,
                    stage,
                    drawsByStage,
                    stages,
                    flowIssues ?? [],
                    matchSummariesByStage,
                    resolutionOccupants is { Count: > 0 } ? resolutionOccupants : null,
                    penaltiesByStage,
                    analysis));
        }

        return ordered;
    }

    private static StructureStageHubSummaryDto BuildStageHubSummary(
        Competition competition,
        Stage stage,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<string> flowIssues,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyList<StructureResolutionOccupantDto>? resolutionOccupants,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        CompetitionFlowAnalysis flowAnalysis)
    {
        var regulation = stage.Regulation;
        var match = regulation.MatchRules;
        var standing = regulation.StandingRules;
        var draw = regulation.DrawRules;
        var qualificationIntents = StructureQualProgHubIntentsMapper.MapQualificationIntents(
            stage,
            regulation.QualificationRules);
        var progressionIntents = StructureQualProgHubIntentsMapper.MapProgressionIntents(
            stage,
            regulation.ProgressionRules);
        var qualificationPathCount = regulation.QualificationRules?.Paths.Count ?? 0;
        var progressionPathCount = regulation.ProgressionRules?.Paths.Count ?? 0;
        var placement = regulation.FinalRankingRules;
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

        var isRootComposition = StructureStageInboundTopology.IsRootComposition(stage, competitionStages);
        var composition = BuildEntrySetProjection(competition, stage.CompositionEntries);
        var manualEntries = BuildEntrySetProjection(competition, stage.ManualEntries);
        var compositionCapacity = ResolvePlaces(competition, stage, competitionStages);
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
                numberOfLegs,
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

        var cupEntryRoundConfrontationCount = formatKind == StructureFormatKind.Cup && cupShape is null
            ? CupLegacyEntryRoundConfrontationCountRead.TryResolve(stage)
            : null;

        var summary = new StructureStageHubSummaryDto(
            stage.Id.Value,
            stage.Name.Value,
            stage.Status,
            CountStageTeams(competition, stage),
            CountAttachedMatches(stage),
            stage.Groups.Count,
            stage.Rounds.Count,
            CountMatchdaysWithAttachedMatches(stage),
            StructureSkeleton.ResolveConfiguredMatchdayCount(stage, formatKind),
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
            qualificationPathCount,
            regulation.ProgressionRules is not null,
            progressionPathCount,
            hasTie,
            numberOfLegs,
            aggregateScoring,
            new StructureDrawCreateLaunchDto(true, null),
            hasAwayGoalsRule,
            hasTieExtraTime,
            hasTiePenaltyShootout,
            standing?.RankingCriteria,
            placement is not null,
            placement?.Paths.Count ?? 0,
            finalRankings,
            formatKind,
            stage.SwissSettings?.RoundCount,
            match.AdministrativeResultPolicy.ForfeitWinnerGoals,
            match.AdministrativeResultPolicy.ForfeitLoserGoals,
            draw?.SeedingRules?.NumberOfSeeds,
            drawConstraints,
            MapDefaultsBinding(stage),
            confrontationSegments,
            BuildStageActions(competition, stage, drawsByStage.For(stage.Id), competitionStages, penaltiesByStage),
            qualificationIntents,
            progressionIntents,
            structureIssues,
            PhaseRosterPresentation: phaseRosterPresentation,
            StructureIssueSemantics: OrganizerProblemSemanticsResolver.CollectStructureIssueSemantics(
                structureIssues),
            HalfTimeDuration: match.Duration.HalfTimeDuration,
            DirectAssignmentCount: stage.DirectAssignments.Count,
            CompositionEntryCount: composition.Count,
            CompositionEntryIds: composition.EntryIds,
            CompositionCapacity: compositionCapacity,
            CompositionPreviewNames: composition.PreviewNames,
            CompositionIneligibleCount: composition.IneligibleCount,
            ManualEntryCount: manualEntries.Count,
            ManualEntryIds: manualEntries.EntryIds,
            ManualEntryPreviewNames: manualEntries.PreviewNames,
            ManualEntryIneligibleCount: manualEntries.IneligibleCount,
            IsRootComposition: isRootComposition,
            GroupCapacities: stage.Groups.Count == 0 ? null : [.. stage.Groups.Select(group => group.Capacity)],
            DefaultTieFormat: MapDefaultTieFormat(regulation.TieFormat),
            DrawExecutionBadge: drawExecutionBadge,
            Materialize: materialize,
            Dematerialize: dematerialize,
            Lifecycle: lifecycle,
            InboundComposition: inboundComposition,
            CompositionBandResolvedCount: compositionBandResolved,
            SchematicOccupiedPlaceCount: schematicOccupiedPlaceCount,
            MatchProductionPresentation: matchProductionPresentation,
            ResolutionOccupants: resolutionOccupants,
            CompositionEntryPots: BuildCompositionEntryPots(stage, formatKind),
            CupShape: cupShape,
            CupTreeRounds: cupTreeRounds,
            CupEntryRoundConfrontationCount: cupEntryRoundConfrontationCount,
            HasHeterogeneousGroupCapacities: stage.Groups.Count > 0 && stage.UniformGroupCapacity is null,
            HeadToHeadMode: standing?.HeadToHeadMode);

        var swissGenerate = formatKind == StructureFormatKind.Swiss
            ? SwissNextRoundPreviewAssembler.ToReadinessDto(
                SwissNextRoundPlanning.Evaluate(competition, stage, summaries, competitionStages, penaltiesByStage))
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
                drawExecutionBadge,
                summaries),
            SwissGenerateNextRound = swissGenerate
        };
    }

    private static int? ResolveSchematicOccupiedPlaceCount(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        int? placesN,
        StructureFormatKind? formatKind)
    {
        if (placesN is null or <= 0
            || formatKind is not (
                StructureFormatKind.Groups
                or StructureFormatKind.Cup
                or StructureFormatKind.Championship
                or StructureFormatKind.Swiss))
        {
            return null;
        }

        var schematic = StageSchematicAssembler.Assemble(
            stage,
            draws,
            competition,
            competitionStages,
            penaltiesByStage,
            includeGroupSeatModes: false);
        return StructurePlaceOccupancyIssues.CountOccupiedPlaces(schematic, formatKind.Value);
    }

    /// <summary>
    /// Topology signal only: DrawRules engaged → four execution states (not pots / "configured").
    /// </summary>
    internal static StructureDrawExecutionBadge? GetDrawExecutionBadge(
        Stage stage,
        StageDraws draws,
        bool hasDrawRules) =>
        ResolveDrawExecutionBadge(stage, draws, hasDrawRules);

    internal static int? GetCompositionCapacity(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages) =>
        ResolvePlaces(competition, stage, competitionStages);

    internal static int? GetCompositionCapacity(Competition competition, Stage stage) =>
        ResolvePlaces(competition, stage, [stage]);

    private static StructureDrawExecutionBadge? ResolveDrawExecutionBadge(
        Stage stage,
        StageDraws draws,
        bool hasDrawRules)
    {
        if (!hasDrawRules)
        {
            return null;
        }

        Draw? active = null;
        for (var i = draws.Draws.Count - 1; i >= 0; i--)
        {
            var candidate = draws.Draws[i];
            if (candidate.Status == DrawStatus.Cancelled) continue;
            active = candidate;
            break;
        }

        // Groups grid already full: the draw is not required. Cup and other formats keep ToLaunch.
        // An active non-cancelled draw still reports InProgress, ToApply, or Applied.
        return active is null && GroupsGridIsComplete(stage)
            ? null
            : active is null
                ? StructureDrawExecutionBadge.ToLaunch
                : active.Status == DrawStatus.Draft
                    ? StructureDrawExecutionBadge.InProgress
                    : active.Status == DrawStatus.Published
                        ? DrawAppliedState.IsApplied(active, stage)
                            ? StructureDrawExecutionBadge.Applied
                            : StructureDrawExecutionBadge.ToApply
                        : StructureDrawExecutionBadge.ToLaunch;
    }

    /// <summary>
    /// Every group holds exactly <see cref="Group.Capacity"/> members that are still in the composition.
    /// </summary>
    private static bool GroupsGridIsComplete(Stage stage) =>
        StructureSkeleton.InferFormat(stage) == StructureFormatKind.Groups
            && (stage.Groups.Count != 0 && !GroupsPlacementReadiness.BlocksProduction(stage));

    private static StructureTieFormatSummaryDto? MapDefaultTieFormat(TieFormat? tie) =>
        tie is null
            ? null
            : new StructureTieFormatSummaryDto(
                tie.NumberOfLegs,
                tie.AggregateScoring,
                tie.AwayGoalsRule is not null,
                tie.ExtraTimeRule is not null,
                tie.PenaltyShootoutRule is not null);

    private static EntrySetProjection BuildEntrySetProjection(
        Competition competition,
        IReadOnlyList<CompositionEntry> entries)
    {
        var entriesById = competition.Entries.ToDictionary(entry => entry.Id);
        var entryIds = entries.Select(entry => entry.EntryId.Value).ToArray();
        var orderedNames = entries
            .Select(entry => entry.EntryId)
            .Select(entriesById.GetValueOrDefault)
            .Where(entry => entry is not null)
            .Cast<CompetitionEntry>()
            .OrderBy(entry => entry.DisplayName, DisplayNameComparer)
            .Select(entry => entry.DisplayName)
            .ToList();

        var count = entries.Count;
        var preview = orderedNames.ToArray();
        var (_, ineligible) = StructureCompositionEligibility.CountRoster(competition, entries);

        return new EntrySetProjection(count, entryIds, preview, ineligible);
    }

    /// <summary>
    /// Pots of the current composition, in composition order. Entry ids are not the preview-name order.
    /// </summary>
    private static StructureCompositionEntryPotDto[]? BuildCompositionEntryPots(
        Stage stage,
        StructureFormatKind? formatKind)
    {
        if (formatKind != StructureFormatKind.Groups)
        {
            return null;
        }

        var pots = GroupDrawPots.TryRead(stage);
        return pots is null ? null : [.. stage.CompositionEntries.Select(entry => new StructureCompositionEntryPotDto(entry.EntryId.Value, pots[entry.EntryId]))];
    }

    /// <summary>
    /// Places N — target cardinality at T (form capacity; Championship/Swiss root = occupying entries,
    /// fed phase = expected occupancy, or null when that occupancy is unknown).
    /// Never derived from Draw or composition set k. Null means indeterminable, not zero.
    /// DTO name compositionCapacity retained temporarily = target Places, not current k.
    /// Cup: entry places (1st-round cardinality), not total <c>slotCount</c> when multi-round.
    /// </summary>
    private static int? ResolvePlaces(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages) =>
        StructureSkeleton.InferFormat(stage) switch
        {
            StructureFormatKind.Cup => ResolveCupEntryPlaces(stage),
            StructureFormatKind.Championship or StructureFormatKind.Swiss
                => ChampionshipSwissPhasePlaces.ResolvePlacesN(competition, stage, competitionStages),
            StructureFormatKind.Groups => ResolveGroupsPlaces(stage),
            _ => stage.Slots.Count > 0 ? stage.PlaceableSlotCount : null
        };

    /// <summary>
    /// Cup Places N = teams to constitute (entry places). Mono-round: <c>slotCount</c>.
    /// Multi-round classic KO: 1st-round size (e.g. 14 units → 8 places), never total slots.
    /// </summary>
    private static int? ResolveCupEntryPlaces(Stage stage) => CupEntryPlaces.Resolve(stage);

    /// <summary>
    /// Groups Places N = sum of each group's <see cref="Group.Capacity"/> (form fact).
    /// Draw <c>NumberOfPots</c> is never used here — pots are draw-only.
    /// </summary>
    private static int? ResolveGroupsPlaces(Stage stage) => stage.Groups.Count == 0 ? null : stage.TotalGroupCapacity;

    private static List<string> BuildStageActions(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var attachedMatches = CountAttachedMatches(stage);

        var capabilities = stage.Capabilities;
        if (!competition.Capabilities.CanOperate)
        {
            return competition.Capabilities.CanRenameStage && capabilities.CanRenameDisplayName
                ? [ActionRenameStage]
                : [];
        }

        if (capabilities.CanEditStructure)
        {
            return BuildDraftStageActions(competition, stage, draws, competitionStages, penaltiesByStage, attachedMatches);
        }

        if (capabilities.CanEditOperationalAuthoring)
        {
            return BuildReadyStageActions(competition, stage, draws, competitionStages, penaltiesByStage, attachedMatches);
        }

        return capabilities.CanRenameDisplayName ? BuildExploitationStageActions(stage) : [];
    }

    /// <summary>Draft — full form while the competition is still in construction; operational mirror once it is live.</summary>
    private static List<string> BuildDraftStageActions(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        int attachedMatches)
    {
        if (competition.Status is CompetitionStatus.Running or CompetitionStatus.Suspended)
        {
            return BuildOperationalAuthoringActions(competition, stage, draws, competitionStages, penaltiesByStage, attachedMatches);
        }

        var actions = new List<string> { ActionRenameStage, ActionReplaceMatchRules, ActionBindToCompetition };

        if (StageClassification.IsClassifyingPhase(stage))
        {
            actions.Add(ActionReplaceQualificationRules);
        }

        if (StageClassification.IsNonClassifyingPhase(stage))
        {
            actions.Add(ActionReplaceProgressionRules);
            actions.Add(ActionReplaceFinalRankingRules);
        }

        if (stage.Regulation.StandingRules is not null
            && !StageClassification.IsNonClassifyingPhase(stage))
        {
            actions.Add(ActionReplaceStandingRules);
        }

        if (StageNeedsDrawRulesAction(stage))
        {
            actions.Add(ActionReplaceDrawRules);
        }

        actions.Add(ActionReplaceManualEntries);

        if (StageNeedsTieFormatAction(stage))
        {
            actions.Add(ActionReplaceDefaultTieFormat);
            if (stage.Rounds.Count > 0)
            {
                actions.Add(ActionReplaceRoundTieFormat);
            }
        }

        var format = StructureSkeleton.InferFormat(stage);

        if (attachedMatches == 0)
        {
            actions.Add(ActionRebuildStructure);
        }

        if (format is StructureFormatKind.Championship or StructureFormatKind.Groups or null)
        {
            actions.Add(ActionAddMatchday);
        }

        if (format is StructureFormatKind.Groups or null)
        {
            actions.Add(ActionAddGroup);
        }

        switch (format)
        {
            case StructureFormatKind.Cup or null:
                actions.Add(ActionAddRound);
                actions.Add(ActionAddSlot);
                actions.Add(ActionAssignEntryToSlot);
                actions.Add(ActionClearSlotAssignment);
                break;
            case StructureFormatKind.Groups:
                actions.Add(ActionReplaceMatchGenerationFormat);
                actions.Add(ActionAssignEntryToGroup);
                actions.Add(ActionClearEntryFromGroup);
                actions.Add(ActionReplaceEntryInGroup);
                actions.Add(ActionAssignEntriesToGroup);
                actions.Add(ActionSetGroupEntries);
                break;
            case StructureFormatKind.Championship:
                actions.Add(ActionReplaceMatchGenerationFormat);
                break;
            case StructureFormatKind.Swiss:
                actions.Add(ActionReplaceSwissSettings);
                actions.Add(ActionAssignEntryToSlot);
                actions.Add(ActionClearSlotAssignment);
                break;
        }

        if (competition.StageIds.Count > 1 && attachedMatches == 0)
        {
            actions.Add(ActionRemoveStage);
        }

        return actions;
    }

    /// <summary>Ready — operational edits only when no production is attached; form is frozen.</summary>
    private static List<string> BuildReadyStageActions(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        int attachedMatches) =>
        BuildOperationalAuthoringActions(competition, stage, draws, competitionStages, penaltiesByStage, attachedMatches);

    /// <summary>
    /// Rename plus the Ready operational authoring set.
    /// Draft phases under a live competition use the same set when they are not orphans.
    /// </summary>
    private static List<string> BuildOperationalAuthoringActions(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        int attachedMatches)
    {
        var actions = new List<string> { ActionRenameStage };
        if (attachedMatches > 0
            && !CupCanonicalEntryRoundStartGate.BlocksStart(competition, stage, draws, competitionStages, penaltiesByStage))
        {
            if (StructureSkeleton.InferFormat(stage) != StructureFormatKind.Groups) return actions;
            actions.Add(ActionAssignEntryToGroup);
            actions.Add(ActionClearEntryFromGroup);
            actions.Add(ActionReplaceEntryInGroup);
            actions.Add(ActionAssignEntriesToGroup);
            actions.Add(ActionSetGroupEntries);

            return actions;
        }

        AppendReadyOperationalAuthoringActions(actions, stage);
        return actions;
    }

    private static void AppendReadyOperationalAuthoringActions(List<string> actions, Stage stage)
    {
        if (StageClassification.IsClassifyingPhase(stage))
        {
            actions.Add(ActionReplaceQualificationRules);
        }

        if (StageClassification.IsNonClassifyingPhase(stage))
        {
            actions.Add(ActionReplaceProgressionRules);
            actions.Add(ActionReplaceFinalRankingRules);
        }

        actions.Add(ActionReplaceManualEntries);

        var format = StructureSkeleton.InferFormat(stage);
        switch (format)
        {
            case StructureFormatKind.Cup or StructureFormatKind.Swiss or null:
                actions.Add(ActionAssignEntryToSlot);
                actions.Add(ActionClearSlotAssignment);
                break;
            case StructureFormatKind.Groups:
                actions.Add(ActionAssignEntryToGroup);
                actions.Add(ActionClearEntryFromGroup);
                actions.Add(ActionReplaceEntryInGroup);
                actions.Add(ActionAssignEntriesToGroup);
                actions.Add(ActionSetGroupEntries);
                break;
        }
    }

    /// <summary>Running / Suspended — rename + standing recalculation on classifying phases (R-Stand1).</summary>
    private static List<string> BuildExploitationStageActions(Stage stage)
    {
        var actions = new List<string> { ActionRenameStage };
        if (stage.Regulation.StandingRules is not null
            && StageClassification.IsClassifyingPhase(stage))
        {
            actions.Add(ActionReplaceStandingRules);
        }

        return actions;
    }

    private static bool StageNeedsDrawRulesAction(Stage stage)
    {
        if (stage.Regulation.DrawRules is not null)
        {
            return true;
        }

        var format = StructureSkeleton.InferFormat(stage);
        return format is StructureFormatKind.Groups or StructureFormatKind.Cup or StructureFormatKind.Swiss;
    }

    private static bool StageNeedsTieFormatAction(Stage stage) =>
        stage.Regulation.TieFormat is not null || stage.Rounds.Any(round => round.TieFormat is not null) ||
        StructureSkeleton.InferFormat(stage) is StructureFormatKind.Cup;

    /// <summary>
    /// Outbound path destinations of <paramref name="stage" /> that the structure cannot honour.
    /// </summary>
    internal static List<string> BuildPathDestinationIssues(Stage stage, IReadOnlyList<Stage> competitionStages)
    {
        var issues = new List<string>();
        var byId = competitionStages.ToDictionary(candidate => candidate.Id);

        if (stage.Regulation.QualificationRules is { } qualification)
        {
            foreach (var path in qualification.Paths)
            {
                if (path.Destination.StageId.Equals(stage.Id) ||
                    !byId.TryGetValue(path.Destination.StageId, out var destination))
                {
                    issues.Add(IssueDanglingQualificationTarget);
                    continue;
                }

                if (path.Destination.TargetsPopulation)
                {
                    continue;
                }

                if (path.Destination.TargetsForm)
                {
                    // Align with PrepareStage form gate (Champ / Swiss only).
                    if (!PrepareStage.IsFormPlacementEligible(destination))
                    {
                        issues.Add(IssueDanglingQualificationTarget);
                    }

                    continue;
                }

                if (path.Destination.TargetsGroup)
                {
                    if (destination.FindGroup(path.Destination.GroupId!.Value) is null)
                    {
                        issues.Add(IssueMissingQualificationDestinationGroup);
                    }

                    continue;
                }

                if (destination.FindSlot(path.Destination.SlotKey) is null)
                {
                    issues.Add(IssueMissingQualificationDestinationSlot);
                }
            }
        }

        if (stage.Regulation.ProgressionRules is { } progression)
        {
            if (HasDuplicatePersistedProgressionRoundOutcome(progression))
            {
                issues.Add(IssueDuplicateProgressionRoundOutcome);
            }

            foreach (var path in progression.Paths)
            {
                if (path.Destination.TargetsPopulation || path.Destination.TargetsForm)
                {
                    if (path.Destination.StageId.Equals(stage.Id) || !byId.TryGetValue(path.Destination.StageId,
                            out var formOrPopulationDestination))
                    {
                        issues.Add(IssueDanglingProgressionTarget);
                        continue;
                    }

                    if (path.Destination.TargetsForm && !PrepareStage.IsFormPlacementEligible(formOrPopulationDestination))
                    {
                        issues.Add(IssueDanglingProgressionTarget);
                    }

                    continue;
                }

                if (path.Destination.StageId.Equals(stage.Id))
                {
                    if (path.Destination.TargetsGroup)
                    {
                        if (stage.FindGroup(path.Destination.GroupId!.Value) is null)
                        {
                            issues.Add(IssueMissingProgressionDestinationGroup);
                        }
                    }
                    else if (stage.FindSlot(path.Destination.SlotKey) is null)
                    {
                        issues.Add(IssueMissingProgressionDestinationSlot);
                    }

                    continue;
                }

                if (!byId.TryGetValue(path.Destination.StageId, out var destination))
                {
                    issues.Add(IssueDanglingProgressionTarget);
                    continue;
                }

                if (path.Destination.TargetsGroup)
                {
                    if (destination.FindGroup(path.Destination.GroupId!.Value) is null)
                    {
                        issues.Add(IssueMissingProgressionDestinationGroup);
                    }
                }
                else if (destination.FindSlot(path.Destination.SlotKey) is null)
                {
                    issues.Add(IssueMissingProgressionDestinationSlot);
                }
            }
        }

        return issues;
    }

    private static IReadOnlyList<string> BuildStructureIssues(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        IReadOnlyList<string> flowIssues,
        bool hasDrawRules,
        StructureDrawExecutionBadge? drawExecutionBadge,
        int? placesN)
    {
        var issues = BuildPathDestinationIssues(stage, competitionStages);

        issues.AddRange(flowIssues);

        StructurePlaceOccupancyIssues.AppendSchematicPlaceOccupancyIssue(
            issues,
            competition,
            stage,
            draws,
            competitionStages,
            hasDrawRules,
            drawExecutionBadge,
            placesN,
            penaltiesByStage);

        return [.. issues.Distinct(StringComparer.Ordinal)];
    }

    /// <summary>
    /// True when persisted intents repeat a round × outcome. Empty intents (path-list authoring) are ignored.
    /// </summary>
    private static bool HasDuplicatePersistedProgressionRoundOutcome(ProgressionRules progression) =>
        progression.Intents.Count > 0
        && progression.Intents
            .GroupBy(intent => (intent.RoundId, intent.Outcome))
            .Any(group => group.Count() > 1);

    /// <summary>
    /// Groups consecutive rounds that share the same effective TieFormat signature.
    /// </summary>
    private static List<StructureConfrontationSegmentDto> BuildConfrontationSegments(Stage stage)
    {
        var segments = new List<StructureConfrontationSegmentDto>();
        StructureConfrontationSegmentDto? current = null;

        for (var index = 0; index < stage.Rounds.Count; index++)
        {
            var round = stage.Rounds[index];
            var tie = Stage.ResolveEffectiveTieFormat(round, stage.Regulation);
            var roundRef = new StructureConfrontationRoundRefDto(
                round.Id.Value,
                round.Name,
                index,
                round.TieFormat is null);
            if (current is not null && SameTieSignature(current, tie))
            {
                current = current with { Rounds = [.. current.Rounds, roundRef] };
                segments[^1] = current;
                continue;
            }

            current = new StructureConfrontationSegmentDto(
                [roundRef],
                tie.NumberOfLegs,
                tie.AggregateScoring,
                tie.AwayGoalsRule is not null,
                tie.ExtraTimeRule is not null,
                tie.PenaltyShootoutRule is not null);
            segments.Add(current);
        }

        return segments;
    }

    private static bool SameTieSignature(StructureConfrontationSegmentDto segment, TieFormat tie) =>
        segment.NumberOfLegs == tie.NumberOfLegs
        && segment.AggregateScoring == tie.AggregateScoring
        && segment.HasAwayGoalsRule == tie.AwayGoalsRule is not null
        && segment.HasTieExtraTime == tie.ExtraTimeRule is not null
        && segment.HasTiePenaltyShootout == tie.PenaltyShootoutRule is not null;

    private static StructureStageDefaultsBindingDto MapDefaultsBinding(Stage stage)
    {
        var binding = stage.DefaultsBinding;
        var classifying = stage.Regulation.StandingRules is not null;
        var points = classifying
            ? new StructureHeritablePartBindingDto(binding.IsBound(HeritableRegulationPart.Points))
            : null;
        var rankingCriteria = classifying
            ? new StructureHeritablePartBindingDto(binding.IsBound(HeritableRegulationPart.RankingCriteria))
            : null;
        return new StructureStageDefaultsBindingDto(
            new StructureHeritablePartBindingDto(binding.IsBound(HeritableRegulationPart.MatchDuration)),
            new StructureHeritablePartBindingDto(binding.IsBound(HeritableRegulationPart.ExtraTime)),
            new StructureHeritablePartBindingDto(binding.IsBound(HeritableRegulationPart.PenaltyShootout)),
            new StructureHeritablePartBindingDto(binding.IsBound(HeritableRegulationPart.AdministrativeResult)),
            points,
            rankingCriteria);
    }

    /// <summary>
    /// Topology team count: distinct group occupants, else slot capacity, else competition occupying.
    /// </summary>
    private static int CountStageTeams(Competition competition, Stage stage) =>
        stage.IsSwiss
            ? competition.Entries.Count
            : stage.Groups.Count > 0
                ? stage.Groups.SelectMany(group => group.EntryIds).Distinct().Count()
                : stage.Slots.Count > 0
                    ? stage.PlaceableSlotCount
                    : competition.Entries.Count;

    private static int CountAttachedMatches(Stage? primary) =>
        primary?.Matchdays.SelectMany(matchday => matchday.Fixtures)
            .Concat(primary.Rounds.SelectMany(round => round.Fixtures))
            .SelectMany(fixture => fixture.MatchIds)
            .Distinct()
            .Count() ?? 0;

    /// <summary>
    /// Product matchday count for Structure hub topology (excludes skeleton seed matchdays with no matches).
    /// </summary>
    private static int CountMatchdaysWithAttachedMatches(Stage stage) =>
        stage.Matchdays.Count(matchday =>
            matchday.Fixtures.Any(fixture => fixture.MatchIds.Count > 0));

    private static Stage? ResolvePrimaryStage(Competition competition, IReadOnlyList<Stage> stages)
    {
        if (competition.StageIds.Count == 0)
        {
            return null;
        }

        var primaryId = competition.StageIds[0];
        return stages.FirstOrDefault(stage => stage.Id.Equals(primaryId));
    }

    private static StructureParticipantsSummaryDto BuildParticipants(
        Competition competition,
        IReadOnlyList<MatchSheetMemberRef> sheetMemberRefs)
    {
        var sheetReferenced = BuildSheetReferencedMemberIds(sheetMemberRefs);
        var entries = competition.Entries
            .OrderBy(entry => entry.DisplayName, DisplayNameComparer)
            .Select(entry => new StructureEntryDto(
                entry.Id.Value,
                entry.DisplayName,
                entry.Status,
                entry.ShortName?.Value,
                entry.LogoMediaId?.Value,
                entry.PrimaryColor?.Value,
                entry.SecondaryColor?.Value,
                [
                    .. entry.DeclaredMembers
                        .OrderBy(member => member.DisplayName, DisplayNameComparer)
                        .Select(member => new DeclaredMemberDto(
                            member.Id.Value,
                            member.DisplayName,
                            member.Role,
                            sheetReferenced.Contains((entry.Id, member.Id))))
                ]))
            .ToList();
        var active = competition.Entries.Count(entry => entry.Status == EntryStatus.Active);
        var occupying = competition.Entries.Count;
        return new StructureParticipantsSummaryDto(active, occupying, entries);
    }

    /// <summary>
    /// Members still listed on a match composition sheet for their entry side
    /// (same gate as <c>RemoveDeclaredMember</c> for that entry + member).
    /// </summary>
    private static HashSet<(EntryId EntryId, MemberId MemberId)> BuildSheetReferencedMemberIds(
        IReadOnlyList<MatchSheetMemberRef> sheetMemberRefs)
    {
        var referenced = new HashSet<(EntryId, MemberId)>(sheetMemberRefs.Count);
        foreach (var sheetRef in sheetMemberRefs)
        {
            referenced.Add((sheetRef.EntryId, sheetRef.MemberId));
        }

        return referenced;
    }

    private static StructureRegulationSummaryDto BuildRegulation(Competition competition)
    {
        var regulation = competition.Regulation;
        var match = regulation.MatchRules;
        var extra = match.ExtraTimePolicy;
        return new StructureRegulationSummaryDto(
            regulation.EntryRules.MinimumTeams,
            regulation.EntryRules.MaximumTeams,
            match.Duration.DurationPerPeriod,
            match.Duration.NumberOfPeriods,
            regulation.StandingRules.Points.WinPoints,
            regulation.StandingRules.Points.DrawPoints,
            regulation.StandingRules.Points.LossPoints,
            regulation.DisciplinaryRules.AllowedTypes,
            match.Duration.HalfTimeDuration,
            extra is not null,
            extra?.DurationPerPeriod,
            extra?.NumberOfPeriods,
            match.PenaltyShootoutPolicy is not null,
            match.PenaltyShootoutPolicy?.InitialKicksPerTeam,
            regulation.StandingRules.RankingCriteria,
            match.AdministrativeResultPolicy.ForfeitWinnerGoals,
            match.AdministrativeResultPolicy.ForfeitLoserGoals,
            regulation.StandingRules.HeadToHeadMode);
    }

    private static StructureFormatSummaryDto BuildFormatSummary(Stage? primary) =>
        primary is null
            ? new StructureFormatSummaryDto(null, null, null, null)
            : new StructureFormatSummaryDto(
                StructureSkeleton.InferFormat(primary),
                primary.Id.Value,
                primary.Name.Value,
                primary.Status);

    private static StructureTopologySummaryDto BuildStructureSummary(Stage? primary)
    {
        if (primary is null)
        {
            return new StructureTopologySummaryDto(
                0,
                0,
                0,
                0,
                false,
                null,
                MatchGenerationFormat.SingleRoundRobin);
        }

        var drawRules = primary.Regulation.DrawRules;
        return new StructureTopologySummaryDto(
            primary.Groups.Count,
            primary.Rounds.Count,
            primary.Matchdays.Count,
            primary.PlaceableSlotCount,
            drawRules is not null,
            drawRules?.PotRules?.NumberOfPots,
            primary.MatchGenerationFormat,
            primary.SwissSettings?.RoundCount);
    }

    private static StructureReadinessDto BuildReadiness(
        Competition competition,
        Stage? primary,
        StructureFormatKind? formatKind,
        StructureTopologySummaryDto structure,
        int attachedMatchCount,
        IReadOnlyList<StructureStageHubSummaryDto> stageHubs,
        IReadOnlyList<Stage> stages)
    {
        var blockerDetails = new List<StructureReadinessBlockerDto>();

        var activeCount = competition.Entries.Count(entry => entry.Status == EntryStatus.Active);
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

        // Cup / Groups gates apply to every concerned phase, not only the primary hub.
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

        var blockers = DeriveLegacyBlockerCodes(blockerDetails);

        var readyForDraw = false;
        var readyForSchedulePath = false;
        var readyForMaterialization = false;

        if (primary is not null && formatKind is not null
                                && !blockers.Contains(BlockerInsufficientParticipants)
                                && !blockers.Contains(BlockerMissingStage)
                                && !blockers.Contains(BlockerMissingStructure))
        {
            switch (formatKind)
            {
                case StructureFormatKind.Championship:
                    readyForSchedulePath = structure.MatchdayCount > 0;
                    readyForMaterialization = activeCount >= 2 && structure.MatchdayCount > 0;
                    break;
                case StructureFormatKind.Groups:
                    // E1 — MissingPotRules only when draw is engaged; !HasDrawRules must not
                    // open readyForDraw / readyForMaterialization.
                    if (structure.HasDrawRules)
                    {
                        if (structure.NumberOfPots is null)
                        {
                            // Already collected above for all Groups hubs.
                        }
                        else
                        {
                            readyForDraw = structure is { GroupCount: >= 2, MatchdayCount: >= 1 };
                            var assigned = primary.Groups.Sum(group => group.EntryIds.Count);
                            readyForMaterialization =
                                assigned >= 2 && primary.Groups.All(group => group.EntryIds.Count >= 2);
                        }
                    }

                    break;
                case StructureFormatKind.Cup:
                    var cupEntryPlaces = ResolveCupEntryPlaces(primary);
                    if (cupEntryPlaces is null or < 2 || !IsPowerOfTwo(cupEntryPlaces.Value))
                    {
                        // Already collected above for all Cup hubs.
                    }
                    else
                    {
                        // Draw path = structure (rounds + valid entry bracket).
                        // Cup fixtures come only from MaterializeCupFromOccupiedSlots (BracketPair) —
                        // never from MaterializeMatches skeleton.
                        readyForDraw = structure.RoundCount >= 1;
                        readyForMaterialization = false;
                    }

                    break;
                case StructureFormatKind.Swiss:
                    // Round 1 matches come from materialize-from-slots, not MaterializeMatches.
                    readyForSchedulePath = structure.SwissRoundCount is >= 1;
                    readyForMaterialization = false;
                    break;
                case null:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(formatKind), formatKind, null);
            }
        }

        var readyForSchedule = attachedMatchCount > 0;
        var readyForMatchOperation = attachedMatchCount > 0
                                     && competition.Status is not CompetitionStatus.Completed
                                         and not CompetitionStatus.Archived;

        // InsufficientParticipants is Teams SoT — visible Signal, not Structure constructionBlocked.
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

    internal static bool IsCupBracketReadinessInvalid(Stage stage) =>
        CupPrepareBracketReadiness.ShouldSurfaceCupBracketInvalidBlocker(stage);

    internal static IReadOnlyList<string> DeriveLegacyBlockerCodes(
        IReadOnlyList<StructureReadinessBlockerDto> blockerDetails)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);

        return [.. from detail in blockerDetails where seen.Add(detail.Code) select detail.Code];
    }

    private static IReadOnlyList<string> BuildActions(Competition competition) =>
        competition.Status switch
        {
            CompetitionStatus.Completed or CompetitionStatus.Archived => [],
            CompetitionStatus.Running or CompetitionStatus.Suspended => ["WithdrawEntry", "RenameEntry"],
            CompetitionStatus.Draft or CompetitionStatus.Ready =>
            [
                ActionAddEntry,
                ActionConfigureStructure,
                ActionAddCompetitionStage,
                ActionReplaceRegulation,
                "RenameEntry",
                "DeleteEntry"
            ],
            _ => []
        };

    private static bool IsPowerOfTwo(int value) => value > 0 && (value & (value - 1)) == 0;

    private readonly record struct EntrySetProjection(
        int Count,
        IReadOnlyList<Guid> EntryIds,
        IReadOnlyList<string> PreviewNames,
        int IneligibleCount);
}
