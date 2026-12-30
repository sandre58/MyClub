// -----------------------------------------------------------------------
// <copyright file="OverviewAssembler.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Assembles the Overview Read projection from competition state.
/// </summary>
/// <remarks>
/// Composes existing Application diagnostics — does not re-implement Domain invariants.
/// Competition Prepare/Start are Host-executable and projected as available actions
/// opportunities when Domain preconditions appear satisfied (not execution guarantees).
/// They are intentional lifecycle transitions — not automatically elevated to naturalProgression.
/// </remarks>
public static partial class OverviewAssembler
{
    /// <summary>Cycle reading: construction (Draft/Ready).</summary>
    public const string CycleConstruction = "Construction";

    /// <summary>Cycle reading: competition in progress (Running/Suspended).</summary>
    public const string CycleInProgress = "InProgress";

    /// <summary>Cycle reading: completed.</summary>
    public const string CycleCompleted = "Completed";

    /// <summary>Cycle reading: archived.</summary>
    public const string CycleArchived = "Archived";

    /// <summary>Preparation focus: configuration / structure work.</summary>
    public const string PreparationFocusSetup = "Setup";

    /// <summary>Preparation focus: Championship calendar generated, ready to start.</summary>
    public const string PreparationFocusGeneratedCalendar = "GeneratedCalendar";

    /// <summary>Result presentation: hero winner (Cup KO without Top-3).</summary>
    public const string OutcomePresentationWinner = "Winner";

    /// <summary>Result presentation: Top-3 podium (Championship / Swiss / FinalRankings 1–3).</summary>
    public const string OutcomePresentationPodium = "Podium";

    /// <summary>Max matchdays in calendar overview preview.</summary>
    public const int CalendarPreviewMatchdayLimit = 3;

    /// <summary>Situation nature: blocking attention.</summary>
    public const string NatureBlocking = "Blocking";

    /// <summary>Situation nature: non-blocking attention (warning).</summary>
    public const string NatureWarning = "Warning";

    /// <summary>Situation nature: informational.</summary>
    public const string NatureInformational = "Informational";

    /// <summary>Impact: construction / structure progress blocked.</summary>
    public const string ImpactBlocksConstruction = "BlocksConstruction";

    /// <summary>Impact: draw pipeline cannot produce a usable result.</summary>
    public const string ImpactBlocksDraw = "BlocksDraw";

    /// <summary>Impact: sporting progression / qualification cannot advance.</summary>
    public const string ImpactBlocksProgression = "BlocksProgression";

    /// <summary>Transition readiness: materialize matches path.</summary>
    public const string TransitionMaterializeMatches = "MaterializeMatches";

    /// <summary>Transition readiness: Cup from occupied slots (distinct from skeleton MaterializeMatches).</summary>
    public const string TransitionMaterializeFromOccupiedSlots = "MaterializeFromOccupiedSlots";

    /// <summary>Transition readiness: Swiss GenerateNextRound path.</summary>
    public const string TransitionGenerateNextRound = "GenerateNextRound";

    /// <summary>Transition readiness: draw path identifiable (structure/pots/bracket).</summary>
    public const string TransitionDraw = "Draw";

    /// <summary>Blocker: Swiss stage is not Running yet.</summary>
    public const string BlockerSwissStageNotRunning = SwissGenerateNextRoundBlockers.StageNotRunning;

    /// <summary>Blocker: previous Swiss round matches are not all Finished.</summary>
    public const string BlockerSwissAwaitingRoundResults = SwissGenerateNextRoundBlockers.AwaitingRoundResults;

    /// <summary>Blocker: all planned Swiss rounds already generated.</summary>
    public const string BlockerSwissRoundsComplete = SwissGenerateNextRoundBlockers.RoundsComplete;

    /// <summary>Blocker: fewer than two active entries for Swiss pairing.</summary>
    public const string BlockerSwissInsufficientParticipants = SwissGenerateNextRoundBlockers.InsufficientParticipants;

    /// <summary>Blocker: phase composition roster is incomplete.</summary>
    public const string BlockerSwissPhaseRosterIncomplete = SwissGenerateNextRoundBlockers.PhaseRosterIncomplete;

    /// <summary>Blocker: no complete legal Swiss pairing exists.</summary>
    public const string BlockerSwissNoLegalPairing = SwissGenerateNextRoundBlockers.NoLegalPairing;

    public const string BlockerSwissStageSuspended = SwissGenerateNextRoundBlockers.StageSuspended;

    public const string BlockerSwissCompetitionLifecycleBlocked =
        SwissGenerateNextRoundBlockers.CompetitionLifecycleBlocked;

    public const string BlockerSwissStartPhaseForNextRound =
        SwissGenerateNextRoundBlockers.StartPhaseForNextRound;

    /// <summary>Source: competition suspended.</summary>
    public const string SourceCompetitionSuspended = "CompetitionSuspended";

    /// <summary>Prominence: present.</summary>
    public const string ProminencePresent = "Present";

    /// <summary>Prominence: condensed.</summary>
    public const string ProminenceCondensed = "Condensed";

    /// <summary>Prominence: dominant.</summary>
    public const string ProminenceDominant = "Dominant";

    /// <summary>Prominence: absent.</summary>
    public const string ProminenceAbsent = "Absent";

    /// <summary>Action codes (semantic — Host use cases already exist unless noted).</summary>
    public const string ActionPrepareStage = "PrepareStage";

    /// <summary>Start stage.</summary>
    public const string ActionStartStage = "StartStage";

    /// <summary>Complete stage (Running / Suspended → Completed).</summary>
    public const string ActionCompleteStage = "CompleteStage";

    /// <summary>Revert Ready stage to Draft when no matches are attached.</summary>
    public const string ActionRevertToDraftStage = "RevertToDraftStage";

    /// <summary>Suspend a running stage (Running → Suspended).</summary>
    public const string ActionSuspendStage = "SuspendStage";

    /// <summary>Resume a suspended stage (Suspended → Running).</summary>
    public const string ActionResumeStage = "ResumeStage";

    /// <summary>Legacy action id — use <see cref="ActionSuspendStage"/>.</summary>
    public const string ActionRevertToReadyStage = "RevertToReadyStage";

    /// <summary>Publish draw.</summary>
    public const string ActionPublishDraw = "PublishDraw";

    /// <summary>Happy-path orchestration: Publish then Apply (recovery remains <see cref="ActionApplyDraw"/>).</summary>
    public const string ActionPublishAndApplyDraw = "PublishAndApplyDraw";

    /// <summary>Apply draw.</summary>
    public const string ActionApplyDraw = "ApplyDraw";

    /// <summary>Materialize matches when determined pairs remain uncovered (Championship / Groups).</summary>
    public const string ActionMaterializeMatches = "MaterializeMatches";

    /// <summary>Materialize Cup confrontations from eligible occupied BracketPairs (Overview execute).</summary>
    public const string ActionMaterializeFromOccupiedSlots = "MaterializeFromOccupiedSlots";

    /// <summary>Action param: create vs complete label (same Host command).</summary>
    public const string ActionParamLabelVariant = "labelVariant";

    /// <summary>Label variant when the stage has no attached matches yet.</summary>
    public const string LabelVariantCreate = "create";

    /// <summary>Label variant when some matches exist and uncovered determined pairs remain.</summary>
    public const string LabelVariantComplete = "complete";

    /// <summary>Action param: attached match count on the target stage.</summary>
    public const string ActionParamAttachedMatchCount = "attachedMatchCount";

    /// <summary>Generate next Swiss round (pairings + Matchday) while Running.</summary>
    public const string ActionGenerateNextRound = "GenerateNextRound";

    /// <summary>Start match.</summary>
    public const string ActionStartMatch = "StartMatch";

    /// <summary>Finish match.</summary>
    public const string ActionFinishMatch = "FinishMatch";

    /// <summary>Apply progression.</summary>
    public const string ActionApplyProgression = "ApplyProgression";

    /// <summary>Apply qualification.</summary>
    public const string ActionApplyQualification = "ApplyQualification";

    /// <summary>Complete competition.</summary>
    public const string ActionCompleteCompetition = "CompleteCompetition";

    /// <summary>Archive competition.</summary>
    public const string ActionArchiveCompetition = "ArchiveCompetition";

    /// <summary>Prepare competition (Draft → Ready).</summary>
    public const string ActionPrepareCompetition = "PrepareCompetition";

    /// <summary>Start competition (Ready → Running).</summary>
    public const string ActionStartCompetition = "StartCompetition";

    /// <summary>Suspend competition (Running → Suspended). Does not suspend stages.</summary>
    public const string ActionSuspendCompetition = "SuspendCompetition";

    /// <summary>Resume competition (Suspended → Running). Does not resume stages.</summary>
    public const string ActionResumeCompetition = "ResumeCompetition";

    /// <summary>Blocker: Cup stage lacks enough uncovered occupied slots for from-slots materialization.</summary>
    /// <remarks>Retained for clients/tests; no longer attached as a standing regulation gap when absent.</remarks>
    public const string BlockerInsufficientOccupiedSlots = "InsufficientOccupiedSlots";

    /// <summary>Sport unit kind: championship / groups / Swiss matchday.</summary>
    public const string UnitKindMatchday = "Matchday";

    /// <summary>Sport unit kind: cup elimination round.</summary>
    public const string UnitKindRound = "Round";

    /// <summary>
    /// Preparation structural tip priority — first matching projected action wins.
    /// PrepareCompetition / StartCompetition / SuspendCompetition / ResumeCompetition stay in
    /// availableActions only — never naturalProgression.
    /// AddEntry is never a tip (Teams / Needs attention).
    /// </summary>
    internal static readonly string[] ConstructionStructuralProgressionPriority =
    [
        ActionApplyProgression,
        ActionApplyQualification,
        ActionMaterializeFromOccupiedSlots,
        ActionGenerateNextRound,
        ActionPrepareStage,
        ActionStartStage,
        ActionMaterializeMatches,
        ActionPublishAndApplyDraw,
        ActionApplyDraw
    ];

    /// <summary>
    /// In-progress structural tip priority — first matching <see cref="OverviewActionDto.Code"/> wins.
    /// Semantic order (not incidental list order). No consultation / match-hub fallback tip.
    /// </summary>
    internal static readonly string[] InProgressStructuralProgressionPriority =
    [
        ActionApplyProgression,
        ActionMaterializeFromOccupiedSlots,
        ActionGenerateNextRound,
        ActionPublishAndApplyDraw,
        ActionApplyDraw,
        ActionApplyQualification,
        ActionPrepareStage,
        ActionStartStage,
        ActionMaterializeMatches,
        ActionCompleteCompetition
    ];

    /// <summary>
    /// Builds the Overview view.
    /// </summary>
    /// <param name="competition">Loaded competition.</param>
    /// <param name="stages">Stages in competition order.</param>
    /// <param name="drawsByStage">Draws keyed by stage.</param>
    /// <param name="matchesByStage">Summary rows keyed by stage.</param>
    /// <param name="schedulesByStage">Calendar schedules keyed by stage identity (placements source).</param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <returns>Overview projection DTO.</returns>
    public static OverviewViewDto Assemble(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>> matchesByStage,
        IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matchesByStage);

        var summaryByStage = matchesByStage.ToDictionary(
            pair => pair.Key,
            pair => StageStartReadinessGuard.ToSummaryRows(pair.Value));
        return Assemble(competition, stages, drawsByStage, summaryByStage, schedulesByStage, penaltiesByStage);
    }

    /// <summary>
    /// Builds the Overview view from projected match summary rows.
    /// </summary>
    /// <param name="competition">Loaded competition.</param>
    /// <param name="stages">Stages in competition order.</param>
    /// <param name="drawsByStage">Draws keyed by stage.</param>
    /// <param name="matchesByStage">Summary rows keyed by stage.</param>
    /// <param name="schedulesByStage">Calendar schedules keyed by stage identity (placements source).</param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <returns>Overview projection DTO.</returns>
    public static OverviewViewDto Assemble(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matchesByStage);

        using var scope = ReadScope.Open();
        var slicesByStage = MatchAttentionSlice.FromSummaryRows(matchesByStage);
        var (attention, attentionStructureView) = NeedsAttentionAssembler.AssembleWithStructureView(
            competition,
            stages,
            drawsByStage,
            slicesByStage,
            penaltiesByStage);
        var structureView = attentionStructureView
                            ?? StructureViewAssembler.Assemble(competition, stages, drawsByStage, penaltiesByStage);
        var completion = competition.Status is CompetitionStatus.Running or CompetitionStatus.Suspended
            ? CompletionAnalyzer.Analyze(competition, stages, slicesByStage, attention, penaltiesByStage)
            : null;

        var fixtureToMatch = BuildFixtureToMatchMap(stages);
        var situations = BuildSituations(competition, structureView, attention, stages, fixtureToMatch);
        var attentionSummary = BuildAttentionSummary(situations);

        var matchCounts = BuildMatchCounts(matchesByStage);
        var cycleReading = BuildCycleReading(competition.Status);
        var preparationFocus = ResolvePreparationFocus(
            cycleReading.Code,
            competition.Status,
            structureView.Format.Kind,
            matchCounts.Total);
        var calendarSummary = preparationFocus == PreparationFocusGeneratedCalendar
            ? BuildCalendarSummary(
                competition,
                stages,
                matchesByStage,
                schedulesByStage,
                matchCounts.Total,
                structureView.Format.PrimaryStageId)
            : null;
        var operationalFocus = BuildOperationalFocus(
            competition,
            stages,
            drawsByStage,
            matchesByStage,
            schedulesByStage,
            matchCounts,
            structureView.Format.Kind,
            penaltiesByStage);
        var competitionOutcome = BuildCompetitionOutcome(
            competition,
            stages,
            matchesByStage,
            structureView.Format.Kind,
            penaltiesByStage);
        var dimensions = BuildDimensions(competition, structureView, stages, drawsByStage, matchCounts, matchesByStage, penaltiesByStage);
        var actions = BuildActions(
            competition,
            stages,
            drawsByStage,
            matchesByStage,
            structureView,
            attention,
            completion,
            fixtureToMatch,
            penaltiesByStage);
        var progression = ResolveNaturalProgression(competition, actions);
        var closure = new OverviewClosureHintDto(
            completion?.CanCompleteNormally ?? false,
            completion?.Reasons.Select(reason => reason.Code).ToArray() ?? [],
            CountPlacesLockedByCompletion(stages, structureView));

        return new OverviewViewDto(
            competition.Id.Value,
            competition.Name.Value,
            competition.Status,
            competition.CompletionMode,
            BuildPeriod(stages, schedulesByStage),
            cycleReading,
            preparationFocus,
            calendarSummary,
            competitionOutcome,
            dimensions,
            operationalFocus,
            situations,
            attentionSummary,
            actions,
            progression,
            closure,
            competition.CanBeDeleted(stages.Select(stage => stage.Status)));
    }

    /// <summary>
    /// Host-owned preparation sub-situation — not a cycleReading code.
    /// GeneratedCalendar: Construction + Championship + Ready + matches.total &gt; 0.
    /// </summary>
    internal static string ResolvePreparationFocus(
        string cycleReadingCode,
        CompetitionStatus status,
        StructureFormatKind? formatKind,
        int matchTotal) =>
        cycleReadingCode == CycleConstruction && status == CompetitionStatus.Ready &&
        formatKind == StructureFormatKind.Championship && matchTotal > 0
            ? PreparationFocusGeneratedCalendar
            : PreparationFocusSetup;

    /// <summary>
    /// Calendar overview synthesis for GeneratedCalendar — primary Championship stage (may still be Draft/Ready).
    /// Does not use ReferenceStage (Running/Completed only).
    /// </summary>
    internal static OverviewCalendarSummaryDto BuildCalendarSummary(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage,
        int matchTotal,
        Guid? primaryStageId)
    {
        Stage? stage = null;
        if (primaryStageId is { } id)
        {
            stage = stages.FirstOrDefault(candidate => candidate.Id.Value == id);
        }

        stage ??= stages.FirstOrDefault();
        if (stage is null)
        {
            return new OverviewCalendarSummaryDto(0, matchTotal, [], null);
        }

        var names = EntryDisplayNames.ToMap(competition);
        var matches = matchesByStage.TryGetValue(stage.Id, out var list) ? list : [];
        var byId = matches.ToDictionary(match => match.Id);
        var units = EnumerateSportUnits(stage, byId)
            .Where(unit => unit.UnitKind == UnitKindMatchday)
            .ToArray();

        var preview = units
            .Take(CalendarPreviewMatchdayLimit)
            .Select(unit => new OverviewCalendarMatchdayPreviewDto(
                unit.MatchdayNumber ?? unit.Order,
                unit.Matches.Count))
            .ToArray();

        return new OverviewCalendarSummaryDto(
            units.Length,
            matchTotal,
            preview,
            ResolveCalendarNextMatch(stage, units, names, schedulesByStage));
    }

    private static OverviewCalendarNextMatchDto? ResolveCalendarNextMatch(
        Stage stage,
        IReadOnlyList<SportUnitSlice> units,
        IReadOnlyDictionary<EntryId, string> names,
        IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage)
    {
        var candidates = new List<(OverviewCalendarNextMatchDto Dto, DateTimeOffset? Start)>();
        foreach (var unit in units)
        {
            foreach (var match in unit.Matches)
            {
                if (match.Status != MatchStatus.Scheduled)
                {
                    continue;
                }

                DateTimeOffset? scheduledAt = null;
                if (FindPlacement(schedulesByStage, stage.Id, match.Id) is { } placement)
                {
                    scheduledAt = placement.Start;
                }

                candidates.Add((
                    new OverviewCalendarNextMatchDto(
                        match.Id.Value,
                        stage.Id.Value,
                        unit.MatchdayNumber,
                        scheduledAt,
                        EntryDisplayNames.Resolve(names, match.HomeEntryId),
                        EntryDisplayNames.Resolve(names, match.AwayEntryId)),
                    scheduledAt));
            }
        }

        return candidates
            .OrderBy(candidate => candidate.Start is null ? 1 : 0)
            .ThenBy(candidate => candidate.Start ?? DateTimeOffset.MaxValue)
            .ThenBy(candidate => candidate.Dto.MatchdayNumber ?? int.MaxValue)
            .Select(candidate => candidate.Dto)
            .FirstOrDefault();
    }

    private static IReadOnlyList<MatchPlacement> SchedulePlacements(
        IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage,
        StageId stageId) =>
        schedulesByStage.TryGetValue(stageId, out var schedule) ? schedule.Placements : [];

    private static MatchPlacement? FindPlacement(
        IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage,
        StageId stageId,
        MatchId matchId) =>
        schedulesByStage.TryGetValue(stageId, out var schedule) && schedule.TryGetMatchPlacement(matchId, out var placement)
            ? placement
            : null;

    /// <summary>
    /// Derives operational calendar bounds from match placements (min/max start).
    /// Null when no placement exists — not declared competition season dates.
    /// </summary>
    private static OverviewCompetitionPeriodDto? BuildPeriod(IReadOnlyList<Stage> stages, IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage)
    {
        DateTimeOffset? earliest = null;
        DateTimeOffset? latest = null;

        foreach (var stage in stages)
        {
            foreach (var placement in SchedulePlacements(schedulesByStage, stage.Id))
            {
                var start = placement.Start;
                if (earliest is null || start < earliest)
                {
                    earliest = start;
                }

                if (latest is null || start > latest)
                {
                    latest = start;
                }
            }
        }

        return earliest is null && latest is null ? null : new OverviewCompetitionPeriodDto(earliest, latest);
    }

    private static OverviewCycleReadingDto BuildCycleReading(CompetitionStatus status) =>
        status switch
        {
            CompetitionStatus.Draft or CompetitionStatus.Ready => new OverviewCycleReadingDto(CycleConstruction),
            CompetitionStatus.Running or CompetitionStatus.Suspended => new OverviewCycleReadingDto(CycleInProgress),
            CompetitionStatus.Completed => new OverviewCycleReadingDto(CycleCompleted),
            CompetitionStatus.Archived => new OverviewCycleReadingDto(CycleArchived),
            _ => new OverviewCycleReadingDto(CycleConstruction)
        };

    private static OverviewMatchCountsDto BuildMatchCounts(
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage)
    {
        var live = 0;
        var scheduled = 0;
        var finished = 0;
        var postponed = 0;
        var cancelled = 0;

        foreach (var matches in matchesByStage.Values)
        {
            foreach (var match in matches)
            {
                switch (match.Status)
                {
                    case MatchStatus.Live:
                        live++;
                        break;
                    case MatchStatus.Scheduled:
                        scheduled++;
                        break;
                    case MatchStatus.Finished:
                        finished++;
                        break;
                    case MatchStatus.Postponed:
                        postponed++;
                        break;
                    case MatchStatus.Cancelled:
                        cancelled++;
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(matchesByStage));
                }
            }
        }

        return new OverviewMatchCountsDto(
            live,
            scheduled,
            finished,
            postponed,
            cancelled,
            live + scheduled + finished + postponed + cancelled);
    }

    /// <summary>
    /// Natural progression hint: one structural tip, or null when none.
    /// Draft/Ready: <see cref="ConstructionStructuralProgressionPriority"/> —
    /// null is a valid calm Construction state (no ContinueStructure fallback).
    /// Running/Suspended: <see cref="InProgressStructuralProgressionPriority"/> —
    /// null is a valid calm-competition outcome (not OpenMatches fallback).
    /// </summary>
    private static OverviewNaturalProgressionDto? ResolveNaturalProgression(
        Competition competition,
        IReadOnlyList<OverviewActionDto> actions) =>
        competition.Status switch
        {
            CompetitionStatus.Draft or CompetitionStatus.Ready =>
                ResolveConstructionStructuralProgression(actions),
            CompetitionStatus.Running or CompetitionStatus.Suspended =>
                ResolveInProgressStructuralProgression(actions),
            CompetitionStatus.Completed or CompetitionStatus.Archived => null,
            _ => null
        };

    /// <summary>
    /// Picks the highest-priority structural transition during Preparation (Draft/Ready).
    /// Returns null when none — valid calm Construction state (SPA may still show lifecycle alone).
    /// </summary>
    internal static OverviewNaturalProgressionDto? ResolveConstructionStructuralProgression(
        IReadOnlyList<OverviewActionDto> actions) =>
        (from code in ConstructionStructuralProgressionPriority
         where actions.Any(action => action.Code == code)
         select new OverviewNaturalProgressionDto(code)).FirstOrDefault();

    /// <summary>
    /// Picks the highest-priority structural transition among projected actions.
    /// Returns null when none — valid In-progress calm state.
    /// </summary>
    internal static OverviewNaturalProgressionDto? ResolveInProgressStructuralProgression(
        IReadOnlyList<OverviewActionDto> actions) =>
        (from code in InProgressStructuralProgressionPriority
         where actions.Any(action => action.Code == code)
         select new OverviewNaturalProgressionDto(code)).FirstOrDefault();

    private static int CountPlacesLockedByCompletion(
        IReadOnlyList<Stage> stages,
        StructureViewDto structureView)
    {
        var openStageIds = stages
            .Where(stage => stage.Status is StageStatus.Running or StageStatus.Suspended)
            .Select(stage => stage.Id.Value)
            .ToHashSet();
        return structureView.Stages
            .Where(hub => openStageIds.Contains(hub.StageId))
            .SelectMany(hub => hub.ResolutionOccupants ?? [])
            .Count(occupant => occupant.Releasable);
    }
}
