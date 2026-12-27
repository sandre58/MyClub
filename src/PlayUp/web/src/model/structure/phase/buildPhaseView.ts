import { structureFormatKindLabel } from '../../../i18n/enumLabels';
import { materializePresentationForStage } from '../fiche/structureOperationalCopy';
import { shouldShowAsideMatchsTile } from '../matchs/structureMatchsSectionUi';
import {
  entryPlaceProjectionFromSchematic,
  placedEntryIdsFromSchematic,
} from '../draw/structureEntryPlacementProjection';
import { countSchematicOccupiedPlaces } from '../schematic/structurePlaceOccupancy';
import {
  areDrawRulesLockedByExecution,
  canAuthorStageDrawRules,
  stageHasPublishedAppliedDraw,
  drawCreateLaunchBlockCopy,
  pickActiveDraw,
  resolveDrawReadinessChecklist,
} from '../draw/drawUi';
import {
  drawCreateBlockDetailNameIndex,
  formatDrawCreateBlockDetailLines,
} from '../draw/drawCreateBlockDetail';
import {
  formatReleaseDrawnTeamsLabel,
  resolveServerReleaseCta,
} from '../draw/drawActions';
import { hasStaleDrawResolutionOccupant } from '../resolution/structureResolutionOccupants';
import {
  isSlotFeedAwaitingDraw,
  structureIssueBannersForTile,
  structureIssuesForTile,
} from '../issues/structureDiagnosticPresentation';
import { structureDiagnosticContextFromStage } from '../issues/structureDiagnosticContext';
import { structureFicheIssueCodes } from '../issues/structureStagePresentedIssues';
import { stageHasPopulationShortfall } from '../issues/structureReadinessSummary';
import { outboundSortiesFeeds } from '../intents/structureSortiesIntentFeed';
import {
  expectedPopulationOccupancy,
  inboundPopulationConfiguredVolume,
} from '../composition/structurePopulationVolume';
import {
  isMatchFrameBound,
  isStandingFrameBound,
  relevantPhaseSections,
} from '../structureHubSections';
import { resolvePlacesN } from '../composition/structurePlaces';
import { canOfferGroupManualPlacement } from '../draw/manualGroupPlacementUi';
import {
  listCupManualPlaces,
  listManualPlacesForFormat,
} from '../draw/manualPlacementUi';
import {
  groupFeeds,
  inboundFeeds,
  outboundFeeds,
} from '../composition/structurePhaseFeeds';
import { compositionQualifierFeedGroups } from '../composition/structureCompositionQualifierFeeds';
import {
  hasCompositionTeamsInboundMerge,
  inboundEntryProvenanceByEntryId,
  resolveCompositionResolvedGaugeStats,
  listCompositionTeamRows,
} from '../composition/compositionTeamsInboundRows';
import {
  resolveCompositionBandResolvedGaugeStats,
  resolveCompositionResolvedSeatCount,
  resolveCompositionTeamsGaugeVariant,
} from '../composition/compositionBandGauge';
import { listComposedManualEntries } from '../composition/composedManualEntries';
import {
  hasEngagedTeamsSectionContent,
  resolveCompositionPopulationGaugeCurrent,
  resolveCompositionTileMode,
  resolvePlacesStripLayout,
  resolveTeamsSectionRuntimePresentation,
  shouldShowCompositionPrepActions,
  shouldShowCompositionTeamsSection,
} from '../composition/compositionTilePresentation';
import type { TFunction } from 'i18next';
import type {
  StageOverview,
  StageSchematic,
  StructureStageHubSummary,
  StructureView,
} from '../../../types';

export interface PhaseViewInput {
  data: StructureView;
  stage: StructureStageHubSummary;
  /** Undefined until the schematic read succeeds. */
  schematic: StageSchematic | undefined;
  /** Undefined while the stage overview is not read. */
  overview: StageOverview | undefined;
  language: string;
  t: TFunction<'structure'>;
  tDraw: TFunction<'draw'>;
}

/** Everything the phase fiche derives from its reads: what to show and what is allowed. */
export function buildPhaseView({
  data,
  stage,
  schematic,
  overview,
  language,
  t,
  tDraw,
}: PhaseViewInput) {
  const cupPairProductionStates = (() => {
    if (
      !stage ||
      (stage.formatKind !== 'Cup' && stage.formatKind !== 'Swiss') ||
      !stage.materialize?.confrontations.length
    ) {
      return undefined;
    }
    const states: Record<string, 'eligible' | 'incomplete'> = {};
    for (const row of stage.materialize.confrontations) {
      if (row.materialized) {
        continue;
      }
      if (row.eligible) {
        states[row.key] = 'eligible';
      } else if (!row.determined) {
        states[row.key] = 'incomplete';
      }
    }
    return Object.keys(states).length > 0 ? states : undefined;
  })();

  const occupiedPlacesCount = (() => {
    if (!stage) {
      return null;
    }
    if (stage.schematicOccupiedPlaceCount != null) {
      return stage.schematicOccupiedPlaceCount;
    }
    const placesNForOccupancy =
      stage.compositionCapacity ?? resolvePlacesN(stage);
    if (!schematic) {
      return null;
    }
    return countSchematicOccupiedPlaces(
      schematic.cases,
      stage.formatKind,
      placesNForOccupancy,
    );
  })();

  const placedEntryIds = (() => {
    if (!schematic) {
      return new Set<string>();
    }
    return placedEntryIdsFromSchematic(schematic.cases, stage.formatKind);
  })();

  const entryPlaceProjections = (() => {
    if (!schematic) {
      return new Map();
    }
    return entryPlaceProjectionFromSchematic(
      schematic.cases,
      stage.formatKind,
      t,
      schematic,
    );
  })();

  const composedManualEntries = (() => {
    if (!stage) {
      return [];
    }
    return listComposedManualEntries(stage, data.participants.entries);
  })();

  const feeds = inboundFeeds(data, stage.stageId, language, t);
  const feedGroups = groupFeeds(feeds);
  const compositionQualifierGroups = compositionQualifierFeedGroups({
    data,
    inbound: stage.inboundComposition,
    t,
    intentFallbackGroups: feedGroups,
  });
  const qualifiersPanelGroups =
    compositionQualifierGroups.length > 0
      ? compositionQualifierGroups
      : feedGroups;
  // Places N meter / Affectation reserve: Qual + Prog (Population and Place).
  // Place fills occupy capacity even though they skip the Population set.
  const populationFeedVolume = inboundPopulationConfiguredVolume(
    data,
    stage.stageId,
  );
  const pathOutbounds = outboundFeeds(data, stage, language, t);
  const outbounds = outboundSortiesFeeds(
    data,
    stage,
    language,
    t,
    pathOutbounds,
  );
  const outboundGroups = groupFeeds(outbounds);
  const matchBound = isMatchFrameBound(stage.defaultsBinding);
  const standingBound = isStandingFrameBound(stage.defaultsBinding);
  const sections = relevantPhaseSections(stage);
  const actions = stage.actions ?? [];
  const regulationHref = `/competitions/${data.competitionId}/regulation`;
  const activeDraw = pickActiveDraw(overview?.draws ?? []);
  const drawRulesLocked = areDrawRulesLockedByExecution(overview?.draws ?? []);
  const canReplaceDrawRules = actions.includes('ReplaceDrawRules');
  /** P1 authoring (activate / params / deactivate) — Draft only; independent of P3 execution. */
  const canAuthorDrawRulesP1 = canAuthorStageDrawRules(
    stage.status,
    canReplaceDrawRules,
  );
  /** Execution CTA only when DrawRules engage the mechanism. */
  const showDrawCta = stage.hasDrawRules;
  /**
   * Secondary discovery CTA — Groups/Cup, mechanism not yet engaged.
   * Visibility = format + !DrawRules + P1 authoring only.
   * No occupation / Qual / Composition / Places N predicate (Activate ≠ coverage).
   */
  const showActivateDrawCta =
    !stage.hasDrawRules &&
    canAuthorDrawRulesP1 &&
    (stage.formatKind === 'Cup' ||
      stage.formatKind === 'Groups' ||
      stage.formatKind === 'Swiss');
  const hasNonCancelledDraw = (overview?.draws ?? []).some(
    (draw) => draw.status !== 'Cancelled',
  );
  const placesN = stage.compositionCapacity ?? resolvePlacesN(stage);
  const poolFilled = stage.compositionEntryCount ?? 0;
  const isCompletedStage = stage.status === 'Completed';
  const showPoolHint =
    !isCompletedStage && showDrawCta && placesN != null && placesN > 0;
  const overviewSlots = overview?.slots ?? [];
  const overviewDraws = overview?.draws ?? [];
  const drawBracketLaunchFacts = overview?.drawBracketLaunchFacts ?? undefined;
  const drawGateReady =
    overview !== undefined ||
    stage.formatKind === 'Groups' ||
    stage.formatKind === 'Swiss' ||
    !showDrawCta;
  const launchRead = showDrawCta ? stage.drawCreateLaunch : undefined;
  const launchAllowed = launchRead?.allowed === true;
  const launchBlock =
    showDrawCta && launchRead != null && !launchRead.allowed
      ? drawCreateLaunchBlockCopy(launchRead.blockReasonCode)
      : null;
  const createBlockedReason = launchBlock?.reason ?? null;
  const qualifiersConfiguredVolume =
    stage.inboundComposition?.configuredVolume ??
    feedGroups.reduce((sum, group) => sum + group.volume, 0);
  const qualifiersResolvedCount = resolveCompositionResolvedSeatCount(stage);
  const drawReadinessChecklist =
    !isCompletedStage && drawGateReady && (showDrawCta || showActivateDrawCta)
      ? resolveDrawReadinessChecklist({
          compositionEntryCount: poolFilled,
          placesN,
          inboundResolvedCount: qualifiersResolvedCount,
          inboundConfiguredVolume: qualifiersConfiguredVolume,
          isRootComposition: stage.isRootComposition ?? true,
          formatKind: stage.formatKind,
          drawBracketLaunchFacts,
          slots: overviewSlots,
        })
      : null;
  const qualifiersInboundReady = stage.inboundComposition != null;
  const createBlockPresentation = launchBlock?.presentation ?? null;
  const createBlockedShort = launchBlock?.shortKey
    ? t(launchBlock.shortKey)
    : null;
  const createBlockedNamedLines =
    launchBlock != null && createBlockPresentation?.kind === 'inline'
      ? formatDrawCreateBlockDetailLines(
          stage.drawCreateLaunch?.blockDetail,
          drawCreateBlockDetailNameIndex({
            groups: overview?.groups,
            roster: data.participants.entries,
          }),
          t,
        )
      : [];
  const stageHasAppliedDraw = stageHasPublishedAppliedDraw(overviewDraws);
  const releaseCta = resolveServerReleaseCta({
    draws: overviewDraws,
    releaseCandidateDrawId: overview?.releaseCandidateDrawId,
  });
  const releasableDraw = releaseCta.draw;
  const releasableAlignedCount = releaseCta.aligned;
  const showReleaseCta = releasableDraw != null && releasableAlignedCount > 0;
  const releaseButtonLabel =
    releasableDraw != null
      ? formatReleaseDrawnTeamsLabel(tDraw, releasableDraw, overviewDraws)
      : '';

  /** Nouveau path blocked with nothing to manage in the dialog → disable primary CTA. */
  const blockPerformDrawCta =
    showDrawCta && !launchAllowed && !activeDraw && overviewDraws.length === 0;
  /** Inline short caption on the stage card — skip when Release is the unblock action, and
   * skip countMismatch when the filled/capacity ratio already carries the signal. */
  const showCreateBlockedCaption =
    !isCompletedStage &&
    createBlockedShort != null &&
    createBlockPresentation?.kind === 'inline' &&
    !showReleaseCta &&
    !(createBlockedReason === 'countMismatch' && showPoolHint) &&
    createBlockedReason !== 'emptyPool' &&
    createBlockedReason !== 'emptyPoolUpstream';
  const canEditProg = actions.includes('ReplaceProgressionRules');
  const canEditPlacement = actions.includes('ReplaceFinalRankingRules');
  const canEditTie =
    actions.includes('ReplaceDefaultTieFormat') ||
    actions.includes('ReplaceRoundTieFormat');
  const canEditMatch = actions.includes('ReplaceMatchRules');
  const canEditStanding = actions.includes('ReplaceStandingRules');
  const canRebind = actions.includes('BindToCompetition');
  const canRename = actions.includes('RenameStage');
  const canRebuild = actions.includes('RebuildStructure');
  const canCompose = actions.includes('ReplaceManualEntries');

  const canEditQualif = actions.includes('ReplaceQualificationRules');
  const canAssignEntryToSlot =
    (stage.formatKind === 'Cup' || stage.formatKind === 'Swiss') &&
    actions.includes('AssignEntryToSlot');
  const canAssignEntryToGroup =
    stage.formatKind === 'Groups' && actions.includes('AssignEntryToGroup');
  /** Same capacity predicate as schematic click: at least one editable Cup place. */
  const editableManualPlaceCount = (
    stage.formatKind
      ? listManualPlacesForFormat(schematic?.cases ?? [], data.stages, {
          formatKind: stage.formatKind,
        })
      : listCupManualPlaces(schematic?.cases ?? [], data.stages)
  ).filter((place) => place.mode === 'editable').length;
  const canManualPlaceCup =
    canAssignEntryToSlot &&
    schematic !== undefined &&
    editableManualPlaceCount > 0;
  const canManualPlaceGroups =
    canAssignEntryToGroup &&
    schematic !== undefined &&
    canOfferGroupManualPlacement(schematic?.cases ?? [], actions);
  const canManualPlace = canManualPlaceCup || canManualPlaceGroups;
  const cupLikePlaces =
    stage.formatKind === 'Cup' ||
    (stage.formatKind == null && (stage.slotCount ?? 0) > 0);
  const tracksOperationalPlaces =
    placesN != null &&
    placesN > 0 &&
    (stage.formatKind === 'Championship' ||
      stage.formatKind === 'Swiss' ||
      stage.formatKind === 'Groups' ||
      cupLikePlaces);
  const showPlacementBlock =
    showDrawCta ||
    showActivateDrawCta ||
    canManualPlace ||
    tracksOperationalPlaces;
  const finalRankings = stage.finalRankings ?? [];
  const hasExits = outboundGroups.length > 0;
  const hasAttribution = finalRankings.length > 0;
  /** Inter-Stage only — no Sorties create without a downstream peer. */
  const canAddExit = data.stages.length >= 2;
  const canCreateExit = canAddExit && (canEditQualif || canEditProg);
  const canCreateAttribution = canEditPlacement;
  const issueCodes = structureFicheIssueCodes(data, stage);
  const awaitingDraw = isSlotFeedAwaitingDraw(stage);
  const slotFeedMissingActive =
    issueCodes.includes('SlotFeedMissing') && !awaitingDraw;
  /** Banners only — meter owns shortfall/over-capacity/NonRootUnfed(+empty); RESULT merged. */
  const placesBanners = structureIssueBannersForTile(issueCodes, 'places', {
    silenceSlotFeedMissing: awaitingDraw,
  });
  const placesBannersForStrip = placesBanners.filter(
    (code) => !(slotFeedMissingActive && code === 'SlotFeedMissing'),
  );
  /** Detection for rails visibility / attention chrome (all tile-owned codes). */
  const exitsIssues = structureIssuesForTile(issueCodes, 'exits');
  const capacityOwnedIssues = [
    ...structureIssuesForTile(issueCodes, 'capacity'),
    ...(stageHasPopulationShortfall(data, stage) &&
    !issueCodes.includes('PopulationShortfall')
      ? ['PopulationShortfall']
      : []),
  ];
  const confrontationIssues = structureIssuesForTile(
    issueCodes,
    'confrontation',
  );
  const attributionOwnedIssues = structureIssuesForTile(
    issueCodes,
    'attribution',
  );
  const exitsBanners = structureIssueBannersForTile(issueCodes, 'exits');
  const capacityBanners = structureIssueBannersForTile(
    capacityOwnedIssues,
    'capacity',
    {
      meterExpressesPopulationAbsence: stageHasPopulationShortfall(data, stage),
    },
  );
  const confrontationBanners = structureIssueBannersForTile(
    issueCodes,
    'confrontation',
  );
  const standingBanners = structureIssueBannersForTile(issueCodes, 'standing');
  const attributionBanners = structureIssueBannersForTile(
    issueCodes,
    'attribution',
  );
  const showConfrontation =
    sections.includes('confrontation') || confrontationIssues.length > 0;

  const showSortiesRail = hasExits || canCreateExit || exitsIssues.length > 0;
  /** Attribution = KO/Cup only (gated by ReplaceFinalRankingRules), or RESULT diagnostics. */
  const showAttributionRail =
    canEditPlacement || attributionOwnedIssues.length > 0;
  const showOutRail = showSortiesRail || showAttributionRail;
  const formatLabel = stage.formatKind
    ? structureFormatKindLabel(stage.formatKind)
    : null;

  const materializePresentation = materializePresentationForStage(
    stage,
    data.status,
    stage.status,
  );
  const showAsideMatchsSection = shouldShowAsideMatchsTile(
    stage,
    materializePresentation,
  );
  const compositionTileMode = resolveCompositionTileMode(stage);
  const placesStripLayout = resolvePlacesStripLayout(compositionTileMode);
  const compositionPrepActions =
    shouldShowCompositionPrepActions(compositionTileMode);
  const canComposeTeams =
    canCompose && compositionPrepActions && !stageHasAppliedDraw;
  const hasCompositionOperationalSignals =
    showPlacementBlock || showDrawCta || showActivateDrawCta;
  const showPlaceAssignmentSection =
    compositionPrepActions && hasCompositionOperationalSignals;
  const showCompositionDrawSection =
    !compositionPrepActions && (showDrawCta || showActivateDrawCta);
  const showAffectationSection =
    showPlaceAssignmentSection || showCompositionDrawSection;
  const mergeInboundIntoTeams = hasCompositionTeamsInboundMerge(
    compositionTileMode,
    qualifiersPanelGroups,
  );
  const compositionTeamRows = mergeInboundIntoTeams
    ? listCompositionTeamRows(
        compositionTileMode,
        stage,
        data.participants.entries,
        qualifiersPanelGroups,
        stage.inboundComposition,
      )
    : null;
  const entryProvenanceByEntryId = inboundEntryProvenanceByEntryId(
    qualifiersPanelGroups,
  );
  const showQualifiersSection =
    compositionPrepActions && qualifiersPanelGroups.length > 0;
  const teamsHasListContent = hasEngagedTeamsSectionContent(
    compositionTileMode,
    stage,
    data.participants.entries,
    { mergeInboundQualProg: mergeInboundIntoTeams },
  );
  const showTeamsSection = shouldShowCompositionTeamsSection(
    compositionTileMode,
    teamsHasListContent,
    showQualifiersSection,
    showAffectationSection,
  );
  const teamsRuntimePresentation = resolveTeamsSectionRuntimePresentation(
    compositionTileMode,
    stage,
    data.participants.entries,
    compositionTeamRows,
  );
  const showCompositionContentEmpty =
    !showQualifiersSection && !teamsHasListContent && canComposeTeams;
  const showCompositionBandEmpty =
    showCompositionContentEmpty && !showAffectationSection;
  const showPopulationColumn = showTeamsSection || showCompositionContentEmpty;
  const populationMeterCurrent = resolveCompositionPopulationGaugeCurrent(
    compositionTileMode,
    stage,
    expectedPopulationOccupancy(data, stage),
  );
  const compositionResolvedGaugeStats =
    resolveCompositionBandResolvedGaugeStats(stage, placesN) ??
    resolveCompositionResolvedGaugeStats(
      compositionTileMode,
      compositionTeamRows,
      placesN != null && placesN > 0
        ? { resolved: populationMeterCurrent, capacity: placesN }
        : null,
    );
  const gaugeSectionVisible =
    showQualifiersSection || showTeamsSection || showCompositionContentEmpty;
  const showCompositionInboundResolvedGauge =
    compositionResolvedGaugeStats != null &&
    compositionResolvedGaugeStats.total > 0 &&
    gaugeSectionVisible &&
    !(isCompletedStage && showPlacementBlock && compositionPrepActions);
  const showCompositionPopulationGauge =
    compositionTileMode === 'prep' &&
    placesN != null &&
    placesN > 0 &&
    gaugeSectionVisible &&
    !(isCompletedStage && showPlacementBlock && compositionPrepActions);
  const sharedCompositionPopulationGauge =
    showCompositionPopulationGauge && showQualifiersSection && showTeamsSection;
  const stageDiagnosticContext = structureDiagnosticContextFromStage(
    data,
    stage,
  );
  const compositionTeamsGaugeVariant = resolveCompositionTeamsGaugeVariant(
    compositionTileMode,
    compositionResolvedGaugeStats,
  );
  const teamsComposeActionLabel =
    composedManualEntries.length > 0 ||
    (stage.manualEntryPreviewNames?.length ?? 0) > 0 ||
    (stage.manualEntryIneligibleCount ?? 0) > 0
      ? t('entries.editComposition')
      : t('entries.addAffectation');
  const showStaleDrawResolution =
    !isCompletedStage &&
    hasStaleDrawResolutionOccupant(stage.resolutionOccupants) &&
    stageHasAppliedDraw;
  const compositionVisibleSectionCount = [
    showQualifiersSection,
    showTeamsSection,
    showCompositionContentEmpty && !showTeamsSection,
    showPlaceAssignmentSection,
    showCompositionDrawSection,
  ].filter(Boolean).length;
  const compositionGridClass = [
    'structure-phase-composition__grid',
    compositionVisibleSectionCount === 1
      ? 'structure-phase-composition__grid--single-section'
      : null,
    !showQualifiersSection
      ? 'structure-phase-composition__grid--two-cols'
      : null,
    showQualifiersSection
      ? 'structure-phase-composition__grid--with-qualifiers'
      : null,
    showAffectationSection
      ? 'structure-phase-composition__grid--with-manual-entries'
      : null,
    showQualifiersSection && !showTeamsSection
      ? 'structure-phase-composition__grid--without-teams'
      : null,
    sharedCompositionPopulationGauge
      ? 'structure-phase-composition__grid--shared-population-gauge'
      : null,
  ]
    .filter(Boolean)
    .join(' ');

  return {
    cupPairProductionStates,
    occupiedPlacesCount,
    placedEntryIds,
    entryPlaceProjections,
    qualifiersPanelGroups,
    populationFeedVolume,
    outboundGroups,
    matchBound,
    standingBound,
    regulationHref,
    activeDraw,
    drawRulesLocked,
    canAuthorDrawRulesP1,
    showDrawCta,
    showActivateDrawCta,
    hasNonCancelledDraw,
    placesN,
    poolFilled,
    isCompletedStage,
    showPoolHint,
    overviewDraws,
    drawGateReady,
    launchAllowed,
    createBlockedReason,
    qualifiersConfiguredVolume,
    qualifiersResolvedCount,
    drawReadinessChecklist,
    qualifiersInboundReady,
    createBlockedShort,
    createBlockedNamedLines,
    stageHasAppliedDraw,
    releaseCta,
    releasableDraw,
    releasableAlignedCount,
    showReleaseCta,
    releaseButtonLabel,
    blockPerformDrawCta,
    showCreateBlockedCaption,
    canEditProg,
    canEditPlacement,
    canEditTie,
    canEditMatch,
    canEditStanding,
    canRebind,
    canRename,
    canRebuild,
    canEditQualif,
    canManualPlace,
    showPlacementBlock,
    finalRankings,
    hasExits,
    hasAttribution,
    canCreateExit,
    canCreateAttribution,
    slotFeedMissingActive,
    placesBanners,
    placesBannersForStrip,
    exitsBanners,
    capacityBanners,
    confrontationBanners,
    standingBanners,
    attributionBanners,
    showConfrontation,
    showSortiesRail,
    showAttributionRail,
    showOutRail,
    formatLabel,
    materializePresentation,
    showAsideMatchsSection,
    compositionTileMode,
    placesStripLayout,
    compositionPrepActions,
    canComposeTeams,
    showPlaceAssignmentSection,
    showCompositionDrawSection,
    showAffectationSection,
    compositionTeamRows,
    entryProvenanceByEntryId,
    showQualifiersSection,
    teamsHasListContent,
    showTeamsSection,
    teamsRuntimePresentation,
    showCompositionContentEmpty,
    showCompositionBandEmpty,
    showPopulationColumn,
    populationMeterCurrent,
    compositionResolvedGaugeStats,
    showCompositionInboundResolvedGauge,
    showCompositionPopulationGauge,
    sharedCompositionPopulationGauge,
    stageDiagnosticContext,
    compositionTeamsGaugeVariant,
    teamsComposeActionLabel,
    showStaleDrawResolution,
    compositionGridClass,
  };
}
