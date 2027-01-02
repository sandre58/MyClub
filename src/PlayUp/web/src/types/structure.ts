/**
 * Structure hub reads and Structure / stage-regulation authoring requests.
 */
import type {
  CompetitionStatus,
  ConstraintEnforcement,
  DisciplinaryType,
  DrawConstraintType,
  DrawMode,
  EntryStatus,
  MatchGenerationFormat,
  ProgressionOutcome,
  HeadToHeadMode,
  RankingCriterion,
  RankingScope,
  SelectionMode,
  StageStatus,
  StructureFormatKind,
} from './enums';
import type { DeclaredMember } from './competitions';

/** GET /api/competitions/{id}/structure — Host StructureView (SPA Structure hub). */
export interface StructureView {
  competitionId: string;
  name: string;
  status: CompetitionStatus;
  participants: StructureParticipantsSummary;
  format: StructureFormatSummary;
  regulation: StructureRegulationSummary;
  structure: StructureTopologySummary;
  actions: string[];
  readiness: StructureReadiness;
  /** Per-stage topology + regulation tokens (Regulation hub). */
  stages: StructureStageHubSummary[];
  /**
   * At most one hub-level structural next step (PageHead info pill).
   * Null = no info step (not calm / not success).
   */
  hubNextStep?: StructureHubNextStep | null;
  shortName?: string | null;
  logoMediaId?: string | null;
  scheduledStart?: string | null;
  scheduledEnd?: string | null;
}

export interface StructureParticipantsSummary {
  activeCount: number;
  occupyingCount: number;
  entries: StructureEntry[];
}

export interface StructureEntry {
  entryId: string;
  displayName: string;
  status: EntryStatus;
  shortName?: string | null;
  logoMediaId?: string | null;
  primaryColor?: string | null;
  secondaryColor?: string | null;
  declaredMembers?: DeclaredMember[];
}

export interface StructureHubNextStep {
  code: string;
  stageId: string;
  stageName: string;
}

export interface StructureFormatSummary {
  kind: StructureFormatKind | null;
  primaryStageId: string | null;
  primaryStageName: string | null;
  primaryStageStatus: StageStatus | null;
}

export interface StructureRegulationSummary {
  /** Opaque value to send back when replacing the regulation. */
  version: string;
  minimumTeams: number;
  maximumTeams: number;
  durationPerPeriod: number;
  numberOfPeriods: number;
  winPoints: number;
  drawPoints: number;
  lossPoints: number;
  /** Authorized disciplinary catalogue types (empty = none). Omitted only in older fixtures. */
  allowedTypes?: DisciplinaryType[];
  /** Half-time break minutes (Host). Optional in older fixtures. */
  halfTimeDuration?: number;
  /** Competition MatchRules ExtraTimePolicy present. */
  hasExtraTime?: boolean;
  extraTimeDurationPerPeriod?: number | null;
  extraTimeNumberOfPeriods?: number | null;
  /** Competition MatchRules PenaltyShootoutPolicy present. */
  hasPenaltyShootout?: boolean;
  /** TAB initial kicks per team when hasPenaltyShootout. */
  penaltyInitialKicksPerTeam?: number | null;
  /** Ordered standing ranking criteria. */
  rankingCriteria?: RankingCriterion[];
  /** How head-to-head ranking is applied among tied teams. */
  headToHeadMode?: HeadToHeadMode;
  /** Administrative forfeit score — winner goals. */
  forfeitWinnerGoals?: number;
  /** Administrative forfeit score — loser goals. */
  forfeitLoserGoals?: number;
}

export interface StructureTopologySummary {
  groupCount: number;
  roundCount: number;
  matchdayCount: number;
  slotCount: number;
  hasDrawRules: boolean;
  numberOfPots: number | null;
  matchGenerationFormat: MatchGenerationFormat;
  /** Planned Swiss rounds K when kind is Swiss; null otherwise. */
  swissRoundCount?: number | null;
}

export type StructureNextConstructionStepHint =
  'None' | 'RunDraw' | 'ApplyDraw' | 'BuildSchedule' | 'RunSwissRounds';

export interface StructureReadinessBlocker {
  code: string;
  stageId?: string | null;
}

export interface StructureReadiness {
  readyForNextSlice: boolean;
  readyForDraw: boolean;
  readyForMaterialization: boolean;
  readyForSchedule: boolean;
  readyForMatchOperation: boolean;
  readyForSchedulePath: boolean;
  attachedMatchCount: number;
  blockers: string[];
  blockerDetails: StructureReadinessBlocker[];
  /** Host-authored hub ready-band title; `None` when not applicable. */
  nextConstructionStepHint?: StructureNextConstructionStepHint;
}

/** Shared Swiss next-round readiness (Structure hub, Overview, preview). */
export interface SwissGenerateNextRoundReadiness {
  ready: boolean;
  blockerCodes: string[];
  nextRoundIndex: number;
  generatedRoundCount: number;
  plannedRoundCount: number;
}

export interface SwissNextRoundPreviewPair {
  homeEntryId: string;
  homeDisplayName: string;
  awayEntryId: string;
  awayDisplayName: string;
}

export interface SwissNextRoundPreviewBye {
  entryId: string;
  displayName: string;
}

export interface SwissNextRoundPreviewStanding {
  entryId: string;
  rank: number;
  points: number;
}

/** GET /api/stages/{stageId}/swiss/next-round-preview */
export interface SwissNextRoundPreview {
  ready: boolean;
  blockerCodes: string[];
  nextRoundIndex: number;
  generatedRoundCount: number;
  plannedRoundCount: number;
  pairs: SwissNextRoundPreviewPair[];
  bye: SwissNextRoundPreviewBye | null;
  previewFingerprint?: string | null;
  standings?: SwissNextRoundPreviewStanding[];
}

/** GET structure `stages[]` — Regulation hub stage row. */
export interface StructureStageHubSummary {
  stageId: string;
  name: string;
  status: StageStatus;
  teamCount: number;
  matchCount: number;
  /** Topology: groups in this phase. Optional in older fixtures. */
  groupCount?: number;
  /** Topology: cup rounds in this phase. Optional in older fixtures. */
  roundCount?: number;
  /** Topology: matchdays with at least one attached match (not skeleton seed). */
  matchdayCount?: number;
  /** Topology: matchdays on the stage skeleton, independent of attached matches. */
  configuredMatchdayCount?: number;
  /** Structural schematic occupancy (strip); from hub when present. */
  schematicOccupiedPlaceCount?: number | null;
  /** Topology: bracket / cup slots in this phase. */
  slotCount?: number;
  numberOfPeriods: number;
  durationPerPeriod: number;
  hasExtraTime: boolean;
  extraTimeNumberOfPeriods?: number | null;
  extraTimeDurationPerPeriod?: number | null;
  hasPenaltyShootout: boolean;
  penaltyInitialKicksPerTeam?: number | null;
  /** MatchRules half-time break minutes. */
  halfTimeDuration?: number;
  /** Standing rules are present only when the phase classifies. */
  hasStandingRules?: boolean;
  winPoints?: number | null;
  drawPoints?: number | null;
  lossPoints?: number | null;
  hasDrawRules: boolean;
  /** Topology execution badge when DrawRules engaged (SoT Structure × Draw chrome). */
  drawExecutionBadge?: 'ToLaunch' | 'InProgress' | 'ToApply' | 'Applied' | null;
  drawMode?: DrawMode | null;
  numberOfPots?: number | null;
  hasQualificationRules: boolean;
  qualificationPathCount: number;
  hasProgressionRules: boolean;
  progressionPathCount: number;
  hasTieFormat: boolean;
  numberOfLegs?: number | null;
  aggregateScoring?: boolean | null;
  /** Away-goals rule on the effective TieFormat. */
  hasAwayGoalsRule?: boolean;
  /** Extra-time rule on the confrontation TieFormat. */
  hasTieExtraTime?: boolean;
  /** Penalty-shootout rule on the confrontation TieFormat. */
  hasTiePenaltyShootout?: boolean;
  /** Stage StandingRules ranking criteria when hasStandingRules. */
  rankingCriteria?: RankingCriterion[];
  /** Stage StandingRules head-to-head mode when hasStandingRules. */
  headToHeadMode?: HeadToHeadMode | null;
  hasFinalRankingRules?: boolean;
  finalRankingCount?: number;
  /** Placement paths (rank + outcome), ordered by rank. */
  finalRankings?: StructureFinalRanking[];
  /** Opaque versions of the stored rules, sent back when replacing them. */
  qualificationRulesVersion?: string;
  progressionRulesVersion?: string;
  finalRankingRulesVersion?: string;
  /** Inferred structure format for schematic / badge context. */
  formatKind?: StructureFormatKind | null;
  /** Planned Swiss rounds when formatKind is Swiss. */
  swissRoundCount?: number | null;
  /** Administrative forfeit score — winner goals. */
  forfeitWinnerGoals?: number | null;
  /** Administrative forfeit score — loser goals. */
  forfeitLoserGoals?: number | null;
  /** SeedingRules.NumberOfSeeds when draw seeding is set. */
  numberOfSeeds?: number | null;
  /** DrawRules.Constraints (all stored constraints). */
  drawConstraints?: StructureDrawConstraint[];
  /** Provenance of heritable Match/Standing parts (DefaultsBinding). */
  defaultsBinding?: StructureStageDefaultsBinding;
  /**
   * Consecutive Round runs sharing the same effective TieFormat when hasTieFormat
   * and the stage has rounds; otherwise omitted/null.
   */
  confrontationSegments?: StructureConfrontationSegment[] | null;
  /** Per-phase Structure mutation action codes (server-gated). */
  actions?: string[];
  /** Authoring intents (Round × Outcome → Destination). */
  progressionIntents?: StructureProgressionIntent[] | null;
  /** Machine-readable graph validity codes (Draft-persistable). */
  structureIssues?: string[];
  /** Host-authored presented diagnostics (Gate 3); topology, readiness, attention. */
  presentedIssueCodes?: string[];
  /** Read classifier for fed phase roster gaps (Ready); mirrors Application enum. */
  phaseRosterPresentation?:
    | 'Complete'
    | 'AwaitingInboundQualification'
    | 'CompositionIncomplete'
    | null;
  /** Organizer-problem semantics for selected structure issues. */
  structureIssueSemantics?: OrganizerProblemRead[] | null;
  /** Configured DirectAssignment count (slot → entry). */
  directAssignmentCount?: number;
  /** Runtime population membership size (Draw / Live pool). */
  compositionEntryCount?: number;
  /** Runtime composition entry identities. */
  compositionEntryIds?: string[] | null;
  /**
   * Current composition pot of each entry, in composition order.
   * Present for Groups when pots can be computed; omitted otherwise.
   */
  compositionEntryPots?: { entryId: string; pot: number }[] | null;
  /** Target Places N at T (≠ composition set k). Null = E4 indeterminable. */
  compositionCapacity?: number | null;
  /** Per-group declared capacities in group order. */
  groupCapacities?: number[] | null;
  /**
   * True when group capacities differ. AcrossGroups then compares teams from groups
   * that did not play the same number of matches.
   */
  hasHeterogeneousGroupCapacities?: boolean;
  /** Display names for runtime composition (Draw / Live). */
  compositionPreviewNames?: string[] | null;
  /** Runtime composition entries that are no longer Active (list chrome). */
  compositionIneligibleCount?: number;
  /** Composition band — resolved seat count (hub SoT). */
  compositionBandResolvedCount?: number;
  /** Manual entries set size (Population tile). */
  manualEntryCount?: number;
  /** Entries promised by saved Qual/Prog paths (Host). */
  inboundPopulationCount?: number;
  /** Expected population of the saved phase: manual entries + inbound (Host). */
  expectedPopulationCount?: number;
  /** Replacing the competition regulation updates the bound parts of this phase. */
  receivesCompetitionDefaults?: boolean;
  /** Manual entry identities. */
  manualEntryIds?: string[] | null;
  /** Display names for manual entries. */
  manualEntryPreviewNames?: string[] | null;
  /** Manual entries that are no longer Active. */
  manualEntryIneligibleCount?: number;
  /** True when the phase has no inbound Qualif/Prog feeds. */
  isRootComposition?: boolean;
  /** Stage regulation TieFormat (AddRound copy source); null/omitted when unset. */
  defaultTieFormat?: StructureTieFormatSummary | null;
  /** Authoring intents (1 → N paths). Prefer over flat paths when present. */
  /** Authoring intents (source scope × ranks → destination). Legacy path rules are synthesized on read. */
  qualificationIntents?: StructureQualificationIntent[] | null;
  /** Workspace materialize capability; omitted when the format has no Materialize command. */
  materialize?: StructureMaterialize | null;
  /** Workspace dematerialize capability; omitted when not exposed for this phase. */
  dematerialize?: StructureDematerialize | null;
  /** Persisted multi-round cup tree shape; omitted on legacy mono-round cups. */
  cupShape?: StructureCupShapeDto | null;
  /**
   * Entry-round confrontation count for Cup without cupShape; omitted for tree cups and non-Cup phases.
   */
  cupEntryRoundConfrontationCount?: number | null;
  /** Per-round hub rows when cupShape is set. */
  cupTreeRounds?: StructureCupTreeRoundReadDto[] | null;
  /** Shared Matchs production projection (strip + aside tile). */
  matchProductionPresentation?: StructureMatchProductionPresentation | null;
  /**
   * Swiss next-round readiness for this phase; omitted for non-Swiss formats.
   */
  swissGenerateNextRound?: SwissGenerateNextRoundReadiness | null;
  /** Phase lifecycle band (Prepare / Start / Complete). */
  lifecycle?: StructureStageLifecycle | null;
  /**
   * Server decision for starting a new draw execution.
   * `blockReasonCode` is set when `allowed` is false.
   */
  drawCreateLaunch?: {
    allowed: boolean;
    blockReasonCode: string | null;
    /**
     * Machine fragments for a Groups refusal (group, pot, teams).
     * Omitted when launch is allowed or the refusal has no detail.
     */
    blockDetail?: string[] | null;
  } | null;
  /** Inbound Qual/Prog resolution for Composition Qualifiés; omitted when root composition. */
  inboundComposition?: StructureInboundComposition | null;
  /**
   * Stored resolution occupants and server-computed freshness.
   * Null or omitted when the phase has no provenance.
   */
  resolutionOccupants?: StructureResolutionOccupant[] | null;
  /** Sources whose qualification can be applied from this destination. */
  applicableQualificationSources?:
    StructureApplicableQualificationSource[] | null;
  /** Sources whose progression can be applied from this destination. */
  applicableProgressionSources?: StructureApplicableProgressionSource[] | null;
  /** Inbound sources that cannot be applied, with blocking reasons. */
  blockedInboundSources?: StructureBlockedInboundSource[] | null;
}

export type StructureApplicableQualificationSource = {
  stageId: string;
  stageName: string;
  alsoAppliesToStageNames?: string[] | null;
};

export type StructureApplicableProgressionSource = {
  stageId: string;
  stageName: string;
  fixtureIds: string[];
  alsoAppliesToStageNames?: string[] | null;
  alsoAdvancesInSourceCup?: boolean | null;
};

export type StructureBlockedInboundReasonCode =
  | 'ManualAssignment'
  | 'DrawOccupant'
  | 'StaleOtherPathOccupant'
  | 'OtherPathOccupant'
  | 'UnknownOccupant'
  | 'TeamInAnotherSlot'
  | 'SlotResultChanged'
  | 'ResultChangedAfterApply'
  | 'SwissPreviousTeamOccupiesSlot'
  | 'GroupFull'
  | 'TeamInAnotherGroup'
  | 'SourceMatchesIncomplete'
  | 'SourceCupConflict'
  | 'DestinationCompleted'
  | 'SourceCupCompleted'
  | 'TargetMissing';

export type StructureBlockedInboundCorrection =
  | 'ReplaceOnSchematic'
  | 'ReplaceInPlace'
  | 'ClearManualSlot'
  | 'RemoveManualGroupMember'
  | 'ReleaseDrawPlacements'
  | 'ReleaseIndeterminate'
  | 'IncreaseGroupCapacity'
  | 'FinishSourceMatches'
  | 'CheckSourceRules'
  | 'None';

export type StructureBlockedInboundReason = {
  code: StructureBlockedInboundReasonCode | string;
  blockedStageId: string;
  blockedStageName: string;
  fixtureIds: string[];
  slotKey: string | null;
  groupId: string | null;
  groupName?: string | null;
  occupantEntryId: string | null;
  occupantName: string | null;
  occupantOrigin:
    'Direct' | 'Draw' | 'Qualification' | 'Progression' | 'Unverified' | null;
  occupantSourceName: string | null;
  correction: StructureBlockedInboundCorrection | string;
  drawCancelRequired: boolean;
  /** Inbound rules concerned by this reason, possibly of another destination. */
  feedKeys?: string[] | null;
};

export type StructureBlockedInboundSource = {
  stageId: string;
  stageName: string;
  kind: 'Qualification' | 'Progression';
  reasons: StructureBlockedInboundReason[];
};

/** Structure GET — one stored resolution occupant. */
export interface StructureResolutionOccupant {
  target: 'Slot' | 'Group' | 'Population';
  entryId: string;
  provenanceKind:
    'Qualification' | 'Progression' | 'Direct' | 'Draw' | 'Unverified';
  sourcePathId: string;
  state: 'AJour' | 'Perime' | 'Indetermine' | 'NonVerifiee';
  slotKey?: string | null;
  groupId?: string | null;
  stalenessCause?:
    'ResultatAmont' | 'RegleQualification' | 'AmontPerime' | null;
  /** Source phase the selection was read from, when the server knows it. */
  upstreamStageId?: string | null;
  indeterminacyCause?:
    | 'MatchNonJoue'
    | 'Egalite'
    | 'SourceAbsente'
    | 'SelectionVide'
    | 'Autre'
    | 'EgaliteClassement'
    | 'ConditionNonRemplie'
    | 'ConfigurationInvalide'
    | null;
  /** Match to open for an indeterminate progression, when known. */
  actionMatchId?: string | null;
  /** Home and away names of `actionMatchId`, when both are known. */
  actionMatchLabel?: string | null;
  /** Host-computed: a cascade replace can replay this stale Qual/Prog occupant. */
  cascadeReplaceable: boolean;
  /** Host-computed: the shared release guards all pass for this unconfirmed place. */
  releasable?: boolean;
  /** Host-computed: this unconfirmed place can no longer be confirmed. */
  definitive?: boolean;
}

/** Hub projection — inbound feed seats (Structure GET, not schematic). */
export interface StructureInboundComposition {
  configuredVolume: number;
  resolvedCount: number;
  rules: StructureInboundFeedRule[];
  /** Match progress of the qualification sources, when the planned number is known. */
  sources?: StructureInboundSourceProgress[] | null;
}

export interface StructureInboundSourceProgress {
  stageId: string;
  finishedMatches: number;
  plannedMatches: number;
}

/** Team that the source results designate, not applied yet. */
export interface StructureInboundArrival {
  entryId: string;
  displayName?: string | null;
  state: 'ToApply' | 'Blocked';
}

export interface StructureInboundFeedRule {
  feedKey: string;
  sourceStageId: string;
  seats: StructureInboundFeedSeat[];
  /** Never counted in `seats` or `resolvedCount`. */
  arrival?: StructureInboundArrival | null;
  /** Regulation path projection (hub SoT for Qualifiés labels). */
  qualificationPath?: StructureQualificationPath | null;
  /** Regulation path projection (hub SoT for Qualifiés labels). */
  progressionPath?: StructureProgressionPath | null;
}

export interface StructureInboundFeedSeat {
  entryId?: string | null;
  displayName?: string | null;
  placed: boolean;
}

/** GET structure `stages[].lifecycle` — Structure N2 cycle band. */
export interface StructureStageLifecycle {
  transition: StructureStageLifecycleTransition;
  matchProgress?: StructureStageLifecycleMatchProgress | null;
  revertTransition?: StructureStageLifecycleTransition | null;
  /** Running → Ready when no match has started; omitted when unavailable. */
  cancelStartTransition?: StructureStageLifecycleTransition | null;
  cupExploitationEntryIntegrity?: StructureCupExploitationEntryIntegrity | null;
}

/** Running / Suspended cup entry integrity (read signal only). */
export interface StructureCupExploitationEntryIntegrity {
  placementIncomplete: boolean;
  materializedEntryMatchesIncomplete: boolean;
  revertToReadyPossible: boolean;
  revertBlockedReasonCode?: string | null;
}

export type StructureStageLifecycleTransitionCode =
  'PrepareStage' | 'StartStage' | 'CompleteStage';

export type StructureStageLifecycleRevertCode =
  'RevertToDraftStage' | 'RevertToReadyStage' | 'SuspendStage' | 'ResumeStage';

export type StructureStageLifecycleMutationCode =
  StructureStageLifecycleTransitionCode | StructureStageLifecycleRevertCode;

import type { OrganizerProblemRead } from './organizerProblem';

export type { OrganizerProblemRead } from './organizerProblem';

export interface StructureStageLifecycleTransition {
  code:
    | StructureStageLifecycleTransitionCode
    | StructureStageLifecycleRevertCode
    | null;
  enabled: boolean;
  disabledReasonCode?: string | null;
  remediation?: StructureStageLifecycleRemediation | null;
  problem?: OrganizerProblemRead | null;
}

export interface StructureStageLifecycleRemediation {
  href: string;
  labelKey: string;
}

export interface StructureStageLifecycleMatchProgress {
  total: number;
  finished: number;
  cancelled: number;
  open: number;
  canComplete: boolean;
  missingPlannedMatchCount?: number;
}

/** One qualification authoring intent. */
export type QualificationIntentSourceKind =
  'SingleGroup' | 'EachGroup' | 'Overall' | 'AcrossGroups';

export interface StructureQualificationIntent {
  intentId: string;
  order: number;
  sourceKind: QualificationIntentSourceKind;
  positionFrom: number;
  positionTo: number;
  destinationStageId: string;
  /**
   * Cup Place slot keys (Expand index ↔ key). Empty/omitted when not slot-targeting.
   * Mutually exclusive with destinationGroupIds. Both empty = Population.
   * Wire camelCase matches Domain DestinationSlotKeys.
   */
  destinationSlotKeys?: string[] | null;
  /**
   * Groups A1 Place group ids (Expand index ↔ group). Duplicates allowed.
   * Mutually exclusive with destinationSlotKeys and destinationForm.
   */
  destinationGroupIds?: string[] | null;
  /**
   * Champ/Swiss Form Placement (Domain ForForm).
   * Mutually exclusive with destinationSlotKeys and destinationGroupIds.
   */
  destinationForm?: boolean | null;
  groupId?: string | null;
  groupName?: string | null;
  acrossGroupsPosition?: number | null;
  minimumPoints?: number | null;
  /** Expanded entry count toward destination population. */
  destinationCount?: number;
}

/** One qualification path for Structure authoring / impact preview. */
export interface StructureQualificationPath {
  order: number;
  selectionMode: SelectionMode;
  selectionValue: number;
  destinationStageId: string;
  /**
   * Destination slot when targeting Cup Place (Auto); null/omitted when
   * targeting phase Population or Groups Place.
   */
  destinationSlotKey?: string | null;
  /** Groups A1 destination group when targeting a poule; null otherwise. */
  destinationGroupId?: string | null;
  /** Champ/Swiss Form Placement when true. */
  destinationForm?: boolean | null;
  rankingScope?: RankingScope | null;
  groupId?: string | null;
  /** Resolved group display name when groupId is set. */
  groupName?: string | null;
  acrossGroupsPosition?: number | null;
  selectionEndValue?: number | null;
  minimumPoints?: number | null;
}

/** One progression authoring intent. */
export interface StructureProgressionIntent {
  intentId: string;
  order: number;
  roundId: string;
  roundName?: string | null;
  outcome: ProgressionOutcome;
  destinationStageId: string;
  /**
   * Cup Place slot keys (fixture index ↔ key). Empty/omitted when not slot-targeting.
   * Mutually exclusive with destinationGroupIds. Both empty = Population.
   */
  destinationSlotKeys?: string[] | null;
  /**
   * Groups A1 Place group ids (fixture index ↔ group). Duplicates allowed.
   * Mutually exclusive with destinationSlotKeys and destinationForm.
   */
  destinationGroupIds?: string[] | null;
  /**
   * Champ/Swiss Form Placement (Domain ForForm).
   * Mutually exclusive with destinationSlotKeys and destinationGroupIds.
   */
  destinationForm?: boolean | null;
  /** Expand preview: fixture count on the round. */
  expandedPathCount?: number;
}

/** One progression path for Structure authoring / impact preview. */
export interface StructureProgressionPath {
  /** Structural source key (Cup = BracketPair.PairKey). */
  sourcePairKey: string;
  outcome: ProgressionOutcome;
  destinationStageId: string;
  /**
   * Destination slot when targeting Cup Place; null/omitted when targeting
   * phase Population, Form, or Groups Place.
   */
  destinationSlotKey?: string | null;
  /** Groups A1 destination group when targeting a poule; null otherwise. */
  destinationGroupId?: string | null;
  /** Champ/Swiss Form Placement when true. */
  destinationForm?: boolean | null;
  /** Human label (includes PairKey when materialized). */
  sourceLabel?: string | null;
  /** Secondary Match #n within round or matchday when known. */
  matchNumberInContainer?: number | null;
}

/** DELETE /api/competitions/{id}/stages/{stageId} */
export interface RemoveCompetitionStageResponse {
  removedStageId: string;
  scrubbedQualificationPaths: number;
  scrubbedProgressionPaths: number;
  structure: StructureView;
}

/** Persisted cup-tree shape on structure hub reads. */
export interface StructureCupShapeDto {
  firstRoundConfrontations: number;
  roundCount: number;
  thirdPlace: boolean;
}

/** One competitive / third-place round row on the structure hub. */
export interface StructureCupTreeRoundReadDto {
  cupTreeRoundNumber: number;
  roundId: string;
  name: string;
  tieFormat: StructureTieFormatSummary;
  materializeEligibleCount: number;
  materializeCommandEnabled: boolean;
  matchSlotCapacity?: number;
  materializedMatchSlotCount?: number;
  applyProgressionFixtureIds?: string[] | null;
}

/** POST /api/competitions/{id}/stages — identity + skeleton */
export type AddCompetitionStageRequest = {
  format: StructureFormatKind | string;
  name: string;
  groupCount?: number | null;
  participantsPerGroup?: number | null;
  groupCapacities?: number[] | null;
  bracketSize?: number | null;
  firstRoundConfrontations?: number | null;
  roundCount?: number | null;
  thirdPlace?: boolean | null;
  matchGenerationFormat?: MatchGenerationFormat | null;
  swissRoundCount?: number | null;
};

/** POST /api/competitions/{id}/stages */
export interface AddCompetitionStageResponse {
  stageId: string;
  name: string;
  structure: StructureView;
}

/** Before | After an existing anchor stage. */
export type StageInsertPosition = 'Before' | 'After';

/** POST /api/competitions/{id}/stages/insert — birth fields plus anchor placement. */
export type InsertCompetitionStageRequest = AddCompetitionStageRequest & {
  anchorStageId: string;
  position: StageInsertPosition;
};

/** POST /api/competitions/{id}/stages/insert */
export interface InsertCompetitionStageResponse {
  stageId: string;
  name: string;
  structure: StructureView;
}

/** PUT /api/competitions/{id}/stages/order — permutation of current stage ids. */
export type SetCompetitionStageOrderRequest = {
  stageIds: string[];
};

/** PUT /api/stages/{id}/structure — same-kind skeleton rebuild */
export type RebuildStageStructureRequest = {
  format: StructureFormatKind | string;
  stageName?: string | null;
  groupCount?: number | null;
  participantsPerGroup?: number | null;
  groupCapacities?: number[] | null;
  bracketSize?: number | null;
  firstRoundConfrontations?: number | null;
  roundCount?: number | null;
  thirdPlace?: boolean | null;
  matchGenerationFormat?: MatchGenerationFormat | null;
  swissRoundCount?: number | null;
};

export interface RebuildStageStructureResponse {
  impact: StructureRebuildImpact;
  structure: StructureView;
}

/** PUT /api/stages/{id}/qualification-rules — non-empty intents, or an explicit clear. */
export type ReplaceQualificationRulesRequest = {
  /** `qualificationRulesVersion` the change is based on. */
  expectedVersion: string;
} & ({ intents: StructureQualificationIntent[] } | { clear: true });

/** PUT /api/stages/{id}/progression-rules — non-empty intents, or an explicit clear. */
export type ReplaceProgressionRulesRequest = {
  /** `progressionRulesVersion` the change is based on. */
  expectedVersion: string;
} & ({ intents: StructureProgressionIntent[] } | { clear: true });

/** PUT /api/stages/{id}/final-ranking-rules — non-empty paths, or an explicit clear. */
export type ReplaceStageFinalRankingRulesRequest = {
  /** `finalRankingRulesVersion` the change is based on. */
  expectedVersion: string;
} & ({ paths: StructureFinalRanking[] } | { clear: true });

/** PUT /api/stages/{id}/match-rules */
export interface ReplaceStageMatchRulesRequest {
  durationPerPeriod: number;
  numberOfPeriods: number;
  halfTimeDuration: number;
  forfeitWinnerGoals?: number;
  forfeitLoserGoals?: number;
  hasExtraTime?: boolean;
  extraTimeDurationPerPeriod?: number | null;
  extraTimeNumberOfPeriods?: number | null;
  hasPenaltyShootout?: boolean;
  penaltyInitialKicksPerTeam?: number | null;
}

/** PUT /api/stages/{id}/standing-rules */
export interface ReplaceStageStandingRulesRequest {
  winPoints: number;
  drawPoints: number;
  lossPoints: number;
  rankingCriteria: RankingCriterion[];
  headToHeadMode?: HeadToHeadMode;
}

/** POST /api/stages/{id}/bind-to-competition */
export interface BindStageRegulationRequest {
  scope: 'Match' | 'Standing';
}

/** PUT /api/stages/{id}/draw-rules */
export interface ReplaceStageDrawRulesRequest {
  clear?: boolean;
  mode?: DrawMode | null;
  numberOfPots?: number | null;
  numberOfSeeds?: number | null;
}

/** PUT /api/stages/{id}/tie-format */
export interface ReplaceStageDefaultTieFormatRequest {
  clear?: boolean;
  numberOfLegs?: number;
  hasAwayGoalsRule?: boolean;
  hasExtraTimeRule?: boolean;
  hasPenaltyShootoutRule?: boolean;
}

/** PUT /api/stages/{id}/tie-format-edits — atomic default + round TieFormat edits. */
export interface ApplyStageTieFormatRoundEditRequest {
  roundId: string;
  clear?: boolean;
  numberOfLegs?: number;
  hasAwayGoalsRule?: boolean;
  hasExtraTimeRule?: boolean;
  hasPenaltyShootoutRule?: boolean;
}

export interface ApplyStageTieFormatEditsRequest {
  replaceDefault?: boolean;
  default?: ReplaceStageDefaultTieFormatRequest;
  roundEdits?: ApplyStageTieFormatRoundEditRequest[];
}

/** PUT /api/stages/{id}/rounds/{roundId}/tie-format */
export interface ReplaceRoundTieFormatRequest {
  clear?: boolean;
  numberOfLegs?: number;
  hasAwayGoalsRule?: boolean;
  hasExtraTimeRule?: boolean;
  hasPenaltyShootoutRule?: boolean;
}

/** Stage regulation or segment TieFormat summary. */
export interface StructureTieFormatSummary {
  numberOfLegs: number;
  aggregateScoring: boolean;
  hasAwayGoalsRule: boolean;
  hasTieExtraTime: boolean;
  hasTiePenaltyShootout: boolean;
}

/** Structure workspace materialize capability (not Overview opportunity). */
export interface StructureMaterialize {
  commandCode: 'MaterializeMatches' | 'MaterializeFromOccupiedSlots';
  labelVariant: 'create' | 'complete' | 'exhausted' | 'idle';
  determinedCount: number;
  eligibleCount: number;
  materializedCount: number;
  commandEnabled: boolean;
  confrontations: StructureMaterializeConfrontation[];
  /** Minimal causal code when the command is disabled and not terminal. */
  disabledReason?: string | null;
  /** Canonical Cup entry-round pairs; omitted or zero when not applicable. */
  canonicalEntryPairCount?: number;
  /** Canonical pairs without two distinct entries; omitted or zero when not applicable. */
  undeterminedCanonicalEntryPairCount?: number;
  /** Groups: entries assigned across pools; omitted or zero when not applicable. */
  groupsPlacementFilledCount?: number;
  /** Groups: sum of group capacities; omitted or zero when not applicable. */
  groupsPlacementCapacityCount?: number;
  /** Groups: confrontations if every pool were filled; omitted or zero when not applicable. */
  prospectiveConfrontationCount?: number;
  /** Cup: match slots left on the creatable round (legs included). */
  creatableRoundRemainingMatchSlots?: number;
  /** Cup: domain cup-tree round number for the creatable round; omitted when not applicable. */
  creatableRoundCupTreeRoundNumber?: number | null;
}

export interface StructureMaterializeConfrontation {
  key: string;
  sideA: string;
  sideB: string;
  determined: boolean;
  materialized: boolean;
  eligible: boolean;
  selectable?: boolean;
  groupName?: string | null;
}

export type StructureDematerializeScope = 'FullPhase' | 'LastSwissRound';

export type DematerializeDisabledReason =
  | 'MatchLifecycleStarted'
  | 'MaterializationStateInconsistent'
  | 'StageLifecycleNotSupported'
  | 'FormatNotSupported';

/** Structure workspace dematerialize capability (sibling of materialize). */
export interface StructureDematerialize {
  enabled: boolean;
  disabledReason?: DematerializeDisabledReason | null;
  scope: StructureDematerializeScope;
}

export type MatchProductionMessageKind =
  'info' | 'success' | 'attention' | 'danger';

export interface StructureMatchProductionGauge {
  current: number;
  capacity: number;
  messageCode: string;
  messageKind: MatchProductionMessageKind;
  /** When true, canonical entry-round gaps block StartStage while Ready. */
  blocksPhaseStart?: boolean;
}

export interface StructureMatchProductionMaterializeAction {
  visible: boolean;
  enabled: boolean;
  commandCode: StructureMaterialize['commandCode'];
  labelVariant: StructureMaterialize['labelVariant'];
  disabledReason?: string | null;
}

export interface StructureMatchProductionDematerializeAction {
  visible: boolean;
  enabled: boolean;
  disabledReason?: DematerializeDisabledReason | null;
  scope?: StructureDematerializeScope | null;
}

export interface StructureMatchProductionFrozenPartial {
  current: number;
  capacity: number;
  messageCode: string;
  messageKind: MatchProductionMessageKind;
}

export interface StructureMatchProductionPresentation {
  productionVisible: boolean;
  showPrimaryGauge: boolean;
  primaryGauge: StructureMatchProductionGauge;
  primaryGaugeMode: 'materialized' | 'determined';
  prerequisiteGauge?: StructureMatchProductionGauge | null;
  frozenPartial?: StructureMatchProductionFrozenPartial | null;
  followUp?: {
    messageCode: string;
    messageKind: MatchProductionMessageKind;
  } | null;
  materialize: StructureMatchProductionMaterializeAction;
  dematerialize: StructureMatchProductionDematerializeAction;
}

/** Round identity + display name inside a confrontation segment. */
export interface StructureConfrontationRoundRef {
  roundId: string;
  name: string;
  /** Stage round order (0-based). */
  sortOrder: number;
  /** True when the round has no stored TieFormat and inherits the phase default. */
  inheritsDefaultTieFormat: boolean;
}

/**
 * Consecutive rounds that share the same effective TieFormat
 * (legs + aggregate / away goals / tie ET / TAB).
 */
export interface StructureConfrontationSegment {
  rounds: StructureConfrontationRoundRef[];
  numberOfLegs: number;
  aggregateScoring: boolean;
  hasAwayGoalsRule: boolean;
  hasTieExtraTime: boolean;
  hasTiePenaltyShootout: boolean;
}

/** Whether a heritable part still follows Competition defaults. */
export interface StructureHeritablePartBinding {
  isBound: boolean;
}

/**
 * Stage DefaultsBinding projection — never value equality.
 * Standing parts are null when the phase does not classify.
 */
export interface StructureStageDefaultsBinding {
  matchDuration: StructureHeritablePartBinding;
  extraTime: StructureHeritablePartBinding;
  penaltyShootout: StructureHeritablePartBinding;
  administrativeResult: StructureHeritablePartBinding;
  points: StructureHeritablePartBinding | null;
  rankingCriteria: StructureHeritablePartBinding | null;
}

export interface StructureFinalRanking {
  rank: number;
  outcome: ProgressionOutcome;
  /** Structural source key (Cup = BracketPair.PairKey). */
  sourcePairKey: string;
  sourceLabel?: string | null;
  /** Optional execution fixture when the PairKey is materialized (read overlay). */
  boundFixtureId?: string | null;
  /** Secondary Match #n within round or matchday when known. */
  matchNumberInContainer?: number | null;
}

export interface StructureDrawConstraint {
  type: DrawConstraintType;
  enforcement: ConstraintEnforcement;
  maxPerGroup?: number | null;
}

/** POST /api/competitions/{id}/structure */
export type ConfigureStructureRequest = {
  format: StructureFormatKind | string;
  stageName?: string | null;
  groupCount?: number | null;
  participantsPerGroup?: number | null;
  groupCapacities?: number[] | null;
  bracketSize?: number | null;
  firstRoundConfrontations?: number | null;
  roundCount?: number | null;
  thirdPlace?: boolean | null;
  /** Championship / Groups only; ignored for Cup / Swiss. Default SingleRoundRobin on Host. */
  matchGenerationFormat?: MatchGenerationFormat | null;
  /** Swiss planned rounds K (≥ 1). Matchdays created by GenerateNextRound. */
  swissRoundCount?: number | null;
  /** Swiss team count N (2 ≤ N ≤ entry-rules maximum). Builds S1–SN and P1–Pk. */
  swissTeamCount?: number | null;
};

/** Cleared topology counts when an existing skeleton was rebuilt. */
export interface StructureRebuildImpact {
  clearedMatchdays: number;
  clearedGroups: number;
  clearedRounds: number;
  clearedSlots: number;
  clearedDirectAssignments: number;
  clearedCompositionEntries: number;
  clearedDrawRules: boolean;
  clearedSwissSettings: boolean;
  removedQualificationPaths: number;
  removedProgressionPaths: number;
}

/** POST /api/competitions/{id}/structure response. */
export interface ConfigureStructureResponse {
  stageCreated: boolean;
  rebuildImpact: StructureRebuildImpact | null;
  structure: StructureView;
}
