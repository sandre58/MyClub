import {
  useIsFetching,
  useMutation,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query';
import {
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from 'react';
import { useSyncWhen } from '@myclub/design-system';
import { useTranslation } from 'react-i18next';
import {
  fetchStageOverview,
  fetchStageSchematic,
  releaseDrawAlignedPlacements,
  renameStage,
  replaceStageDrawRules,
} from '../../../api';
import { ConfirmDialog } from '@myclub/design-system';
import { Tooltip } from '@myclub/design-system';
import {
  GroupsFormatIcon,
  LayersIcon,
  MatchdayStatIcon,
  PlusIcon,
  PencilIcon,
  RoundsStatIcon,
  UnlockIcon,
} from '../../../playup-ui/icons/contentIcons';
import { structureFormatKindLabel } from '../../../i18n/enumLabels';
import { queryKeys } from '../../../queryKeys';
import { notify } from '@myclub/design-system';
import { useClearMutationsOnOpen } from '@myclub/design-system';
import { ErrorState, MutationError } from '../../../ui';
import { scheduleStructureRefresh } from '../structureInvalidation';
import {
  patchDrawRulesDeactivatedOptimistic,
  patchStageNameOptimistic,
} from '../structureQueryCache';
import type {
  SchematicCase,
  StructureStageHubSummary,
  StructureView,
} from '../../../types';
import { EditSkeletonDialog } from '../schematic/StructureGraphDialogs';
import { StructureManualPlacementDialog } from '../draw/StructureManualPlacementDialog';
import { StructureGroupPlacementDialog } from '../draw/StructureGroupPlacementDialog';
import {
  canSetGroupMembership,
  resolveGroupSeatInteraction,
} from '../draw/manualGroupPlacementUi';
import { StructureDrawDialogHost } from '../draw/StructureDrawDialogHost';
import { redoAppliedDraw } from '../draw/drawRedo';
import { StructureCompositionDialog } from '../composition/StructureCompositionDialog';
import { StructurePhaseFicheHeader } from './StructurePhaseFicheHeader';
import { StructureReadinessAttributedBlockerBanner } from '../issues/StructureReadinessAttributedBlockerBanner';
import { blockerDetailsForStage } from '../issues/structureReadinessBlockerDetails';
import { StructurePhaseSchematicAndAside } from '../schematic/StructurePhaseSchematicAndAside';
import { StructurePhaseRailIssueBanner } from '../schematic/structurePhaseRailIssueBanner';
import { materializePresentationForStage } from './structureOperationalCopy';
import { shouldShowAsideMatchsTile } from '../matchs/structureMatchsSectionUi';
import { StructureOperationalIssueBanner } from '../issues/StructureOperationalIssueBanner';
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
  releaseFooterMode,
} from '../draw/drawActions';
import { StructureCascadeReplaceAction } from '../resolution/StructureCascadeReplaceAction';
import { StructureDefinitiveReleaseBanner } from '../resolution/StructureDefinitiveReleaseBanner';
import { StructureDefinitiveReleaseOffer } from '../resolution/StructureDefinitiveReleaseOffer';
import { StructureResolutionReleaseAction } from '../resolution/StructureResolutionReleaseAction';
import { StructureStaleDrawResolutionActions } from '../resolution/StructureStaleDrawResolutionActions';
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
  type StructureSectionId,
} from '../structureHubSections';
import { resolvePlacesN } from '../composition/structurePlaces';
import { resolveStructurePhaseHeroFacts } from './structurePhaseHeroFacts';
import type { StructureFocusId } from '../structureNavigation';
import { canOfferGroupManualPlacement } from '../draw/manualGroupPlacementUi';
import {
  listCupManualPlaces,
  listManualPlacesForFormat,
} from '../draw/manualPlacementUi';
import '../../regulation/regulation-shared.css';

import {
  exitKindsPresent,
  groupFeeds,
  inboundFeeds,
  outboundFeeds,
  type ExitKind,
  type FeedGroup,
} from '../composition/structurePhaseFeeds';
import { CompositionPopulationGauge } from '../composition/CompositionPopulationGauge';
import { CompositionInboundResolvedGauge } from '../composition/CompositionInboundResolvedGauge';
import { StructurePhaseCompositionBand } from '../composition/StructurePhaseCompositionBand';
import { compositionQualifierFeedGroups } from '../composition/structureCompositionQualifierFeeds';
import {
  hasCompositionTeamsInboundMerge,
  inboundEntryProvenanceByEntryId,
  resolveCompositionResolvedGaugeStats,
  listCompositionTeamRows,
} from '../composition/compositionTeamsInboundRows';
import { CompositionQualifiersResolvedMeta } from '../composition/CompositionQualifiersResolvedMeta';
import {
  resolveCompositionBandResolvedGaugeStats,
  resolveCompositionResolvedSeatCount,
  resolveCompositionTeamsGaugeVariant,
} from '../composition/compositionBandGauge';
import { ExitKindMenu } from '../schematic/StructurePhaseRails';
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
import { StructurePhaseRegulationStrip } from '../regulation/StructurePhaseRegulationStrip';
import { useStructureStageLifecycleMutation } from './useStructureStageLifecycleMutation';
import {
  useStructurePhaseDeepLink,
  type EditTarget,
} from './useStructurePhaseDeepLink';
import { useStructureManualPlacementMenu } from './useStructureManualPlacementMenu';
import {
  StructurePhaseRegulationDialogs,
  StructurePhaseRulesDialogs,
} from './StructurePhaseRulesDialogs';

const compactIcon =
  'ds-btn ds-btn--ghost ds-icon-button ds-icon-button--compact';
function stageActions(stage: StructureStageHubSummary): string[] {
  return stage.actions ?? [];
}

export function StructurePhaseFiche({
  data,
  stage,
  onSelectStage,
  initialEdit,
  initialCompose,
  initialFocus,
  initialManual,
  initialDrawWorkflow,
  initialHighlightSlotKey,
  onInitialEditConsumed,
}: {
  data: StructureView;
  stage: StructureStageHubSummary | null;
  onSelectStage?: (stageId: string) => void;
  initialEdit?: StructureSectionId | null;
  initialCompose?: boolean;
  initialFocus?: StructureFocusId | null;
  initialManual?: boolean;
  initialDrawWorkflow?: boolean;
  initialHighlightSlotKey?: string | null;
  onInitialEditConsumed?: () => void;
}) {
  const { t, i18n } = useTranslation('structure');
  const { t: tCommon } = useTranslation('common');
  const { t: tDraw } = useTranslation('draw');
  const queryClient = useQueryClient();
  const structureHubBackgroundRefresh =
    useIsFetching({
      queryKey: queryKeys.competitions.structure(data.competitionId),
    }) > 0;
  const [edit, setEdit] = useState<EditTarget>(null);
  const [rulesEditStage, setRulesEditStage] =
    useState<StructureStageHubSummary | null>(null);
  const [skeletonOpen, setSkeletonOpen] = useState(false);
  const [editingName, setEditingName] = useState(false);
  const [nameDraft, setNameDraft] = useState('');
  const [drawWorkflowOpen, setDrawWorkflowOpen] = useState(false);
  const [deactivateDrawOpen, setDeactivateDrawOpen] = useState(false);
  const [releaseConfirmOpen, setReleaseConfirmOpen] = useState(false);
  const pendingViewDrawFocusRef = useRef(false);
  const [staleRedoConfirmOpen, setStaleRedoConfirmOpen] = useState(false);
  const [staleReleaseConfirmOpen, setStaleReleaseConfirmOpen] = useState(false);
  const [composeOpen, setComposeOpen] = useState(false);
  const [composeFocusSearch, setComposeFocusSearch] = useState(false);
  const [manualOpen, setManualOpen] = useState(false);
  const [manualSlotKey, setManualSlotKey] = useState<string | null>(null);
  const [groupOpen, setGroupOpen] = useState(false);
  const [groupPlace, setGroupPlace] = useState<SchematicCase | null>(null);
  const [fixedGroupId, setFixedGroupId] = useState<string | null>(null);
  const [manualPlacementMenuOpen, setManualPlacementMenuOpen] = useState(false);
  const [groupSession, setGroupSession] = useState(0);

  useSyncWhen(true, stage?.stageId ?? '', () => {
    setEdit(null);
    setRulesEditStage(null);
    setSkeletonOpen(false);
    setEditingName(false);
    setNameDraft('');
    setDrawWorkflowOpen(false);
    setDeactivateDrawOpen(false);
    setReleaseConfirmOpen(false);
    setComposeOpen(false);
    setComposeFocusSearch(false);
    setManualOpen(false);
    setManualSlotKey(null);
    setGroupOpen(false);
    setGroupPlace(null);
  });

  const deactivateDrawMutation = useMutation({
    mutationFn: () => replaceStageDrawRules(stage!.stageId, { clear: true }),
    onSuccess: () => {
      setDeactivateDrawOpen(false);
      patchDrawRulesDeactivatedOptimistic(
        queryClient,
        data.competitionId,
        stage!.stageId,
      );
    },
  });

  const renameMutation = useMutation({
    mutationFn: (name: string) => renameStage(stage!.stageId, name),
    // A pending mutation takes the newest options, so the target is read at start.
    onMutate: () => ({ stageId: stage!.stageId }),
    onSuccess: (_data, name, target) => {
      setEditingName(false);
      patchStageNameOptimistic(
        queryClient,
        data.competitionId,
        target.stageId,
        name,
      );
    },
  });

  const releaseMutation = useMutation({
    mutationFn: (drawId: string) =>
      releaseDrawAlignedPlacements(stage!.stageId, drawId),
    onSuccess: (result) => {
      setReleaseConfirmOpen(false);
      setStaleReleaseConfirmOpen(false);
      pendingViewDrawFocusRef.current = true;
      notify.success(tDraw('toastReleased', { count: result.releasedCount }));
      scheduleStructureRefresh(
        queryClient,
        data.competitionId,
        ['hubStageShell'],
        {
          stageId: stage!.stageId,
        },
      );
    },
  });

  const staleRedoMutation = useMutation({
    mutationFn: (drawId: string) => redoAppliedDraw(stage!.stageId, drawId),
    onSuccess: () => {
      setStaleRedoConfirmOpen(false);
      notify.success(tDraw('toastCreated'));
      scheduleStructureRefresh(
        queryClient,
        data.competitionId,
        ['hubStageShell'],
        {
          stageId: stage!.stageId,
        },
      );
    },
  });

  useClearMutationsOnOpen(deactivateDrawOpen, deactivateDrawMutation);
  useClearMutationsOnOpen(releaseConfirmOpen, releaseMutation);
  useClearMutationsOnOpen(staleRedoConfirmOpen, staleRedoMutation);
  useClearMutationsOnOpen(staleReleaseConfirmOpen, releaseMutation);

  const stageLifecycleMutation = useStructureStageLifecycleMutation(
    data.competitionId,
    stage?.stageId ?? '',
  );
  // The mutation outlives a phase change; its error belongs to one phase only.
  const [cancelStartStageId, setCancelStartStageId] = useState<string | null>(
    null,
  );

  useStructurePhaseDeepLink({
    stage,
    initialEdit,
    initialCompose,
    initialFocus,
    initialManual,
    initialDrawWorkflow,
    initialHighlightSlotKey,
    onInitialEditConsumed,
    setEdit,
    setRulesEditStage,
    setSkeletonOpen,
    setDrawWorkflowOpen,
    setComposeOpen,
    setComposeFocusSearch,
    setManualPlacementMenuOpen,
  });

  const schematicQuery = useQuery({
    queryKey: queryKeys.stages.schematic(stage?.stageId ?? ''),
    queryFn: () => fetchStageSchematic(stage!.stageId),
    enabled: !!stage?.stageId,
  });

  const drawOverviewQuery = useQuery({
    queryKey: queryKeys.stages.detail(stage?.stageId ?? ''),
    queryFn: () => fetchStageOverview(stage!.stageId),
    enabled:
      !!stage?.stageId &&
      (stage.formatKind === 'Groups' ||
        stage.formatKind === 'Cup' ||
        stage.formatKind === 'Swiss' ||
        Boolean(stage.hasDrawRules)),
  });

  const drawOverviewFailed =
    drawOverviewQuery.isError && !drawOverviewQuery.data;

  const cupPairProductionStates = useMemo(() => {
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
  }, [stage]);

  const occupiedPlacesCount = useMemo(() => {
    if (!stage) {
      return null;
    }
    if (stage.schematicOccupiedPlaceCount != null) {
      return stage.schematicOccupiedPlaceCount;
    }
    const placesNForOccupancy =
      stage.compositionCapacity ?? resolvePlacesN(stage);
    if (!schematicQuery.isSuccess || !schematicQuery.data) {
      return null;
    }
    return countSchematicOccupiedPlaces(
      schematicQuery.data.cases,
      stage.formatKind,
      placesNForOccupancy,
    );
  }, [stage, schematicQuery.isSuccess, schematicQuery.data]);

  const placedEntryIds = useMemo(() => {
    if (!stage || !schematicQuery.isSuccess || !schematicQuery.data) {
      return new Set<string>();
    }
    return placedEntryIdsFromSchematic(
      schematicQuery.data.cases,
      stage.formatKind,
    );
  }, [stage, schematicQuery.isSuccess, schematicQuery.data]);

  const entryPlaceProjections = useMemo(() => {
    if (!stage || !schematicQuery.isSuccess || !schematicQuery.data) {
      return new Map();
    }
    return entryPlaceProjectionFromSchematic(
      schematicQuery.data.cases,
      stage.formatKind,
      t,
      schematicQuery.data,
    );
  }, [stage, schematicQuery.isSuccess, schematicQuery.data, t]);

  const composedManualEntries = useMemo(() => {
    if (!stage) {
      return [];
    }
    return listComposedManualEntries(stage, data.participants.entries);
  }, [stage, data.participants.entries]);

  const {
    canShowManualPlacementMenu,
    manualPlacementMenuItems,
    onManualPlacementTargetSelect,
  } = useStructureManualPlacementMenu({
    data,
    stage,
    schematicQuery,
    t,
    setGroupPlace,
    setFixedGroupId,
    setGroupSession,
    setGroupOpen,
    setManualSlotKey,
    setManualOpen,
  });

  useLayoutEffect(() => {
    if (!stage) {
      return;
    }
    if (!pendingViewDrawFocusRef.current) {
      return;
    }
    if (releaseMutation.isPending || drawOverviewQuery.isFetching) {
      return;
    }
    pendingViewDrawFocusRef.current = false;
    const target = document.querySelector<HTMLButtonElement>(
      '[data-structure-phase-operational] button[data-action="view-draw-workflow"]:not(:disabled)',
    );
    target?.focus({ preventScroll: true });
  }, [
    stage,
    drawOverviewQuery.isFetching,
    drawOverviewQuery.data?.releaseCandidateDrawId,
    releaseMutation.isPending,
  ]);

  if (!stage) {
    return (
      <section className="structure-fiche" aria-labelledby="fiche-empty">
        <h2 id="fiche-empty" className="structure-fiche__title">
          {t('hub.phaseFiche')}
        </h2>
        <p className="structure-panel__muted">{t('hub.noPhaseSelectedBody')}</p>
      </section>
    );
  }

  const feeds = inboundFeeds(data, stage.stageId, i18n.language, t);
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
  const pathOutbounds = outboundFeeds(data, stage, i18n.language, t);
  const outbounds = outboundSortiesFeeds(
    data,
    stage,
    i18n.language,
    t,
    pathOutbounds,
  );
  const outboundGroups = groupFeeds(outbounds);
  const matchBound = isMatchFrameBound(stage.defaultsBinding);
  const standingBound = isStandingFrameBound(stage.defaultsBinding);
  const sections = relevantPhaseSections(stage);
  const actions = stageActions(stage);
  const regulationHref = `/competitions/${data.competitionId}/regulation`;
  const activeDraw = pickActiveDraw(drawOverviewQuery.data?.draws ?? []);
  const drawRulesLocked = areDrawRulesLockedByExecution(
    drawOverviewQuery.data?.draws ?? [],
  );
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
  const hasNonCancelledDraw = (drawOverviewQuery.data?.draws ?? []).some(
    (draw) => draw.status !== 'Cancelled',
  );
  const placesN = stage.compositionCapacity ?? resolvePlacesN(stage);
  const poolFilled = stage.compositionEntryCount ?? 0;
  const isCompletedStage = stage.status === 'Completed';
  const showPoolHint =
    !isCompletedStage && showDrawCta && placesN != null && placesN > 0;
  const overviewSlots = drawOverviewQuery.data?.slots ?? [];
  const overviewDraws = drawOverviewQuery.data?.draws ?? [];
  const drawBracketLaunchFacts =
    drawOverviewQuery.data?.drawBracketLaunchFacts ?? undefined;
  const drawGateReady =
    drawOverviewQuery.data !== undefined ||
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
            groups: drawOverviewQuery.data?.groups,
            roster: data.participants.entries,
          }),
          t,
        )
      : [];
  const stageHasAppliedDraw = stageHasPublishedAppliedDraw(overviewDraws);
  const releaseCta = resolveServerReleaseCta({
    draws: overviewDraws,
    releaseCandidateDrawId: drawOverviewQuery.data?.releaseCandidateDrawId,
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

  const beginRename = () => {
    if (!canRename || renameMutation.isPending) return;
    renameMutation.reset();
    setNameDraft(stage.name);
    setEditingName(true);
  };

  const cancelRename = () => {
    if (renameMutation.isPending) return;
    setEditingName(false);
    setNameDraft(stage.name);
    renameMutation.reset();
  };

  const commitRename = () => {
    const next = nameDraft.trim();
    if (!next || renameMutation.isPending) return;
    if (next === stage.name) {
      setEditingName(false);
      return;
    }
    renameMutation.mutate(next);
  };
  const canEditQualif = actions.includes('ReplaceQualificationRules');
  const canAssignEntryToSlot =
    (stage.formatKind === 'Cup' || stage.formatKind === 'Swiss') &&
    actions.includes('AssignEntryToSlot');
  const canAssignEntryToGroup =
    stage.formatKind === 'Groups' && actions.includes('AssignEntryToGroup');
  /** Same capacity predicate as schematic click: at least one editable Cup place. */
  const editableManualPlaceCount = (
    stage.formatKind
      ? listManualPlacesForFormat(
          schematicQuery.data?.cases ?? [],
          data.stages,
          { formatKind: stage.formatKind },
        )
      : listCupManualPlaces(schematicQuery.data?.cases ?? [], data.stages)
  ).filter((place) => place.mode === 'editable').length;
  const canManualPlaceCup =
    canAssignEntryToSlot &&
    schematicQuery.isSuccess &&
    editableManualPlaceCount > 0;
  const canManualPlaceGroups =
    canAssignEntryToGroup &&
    schematicQuery.isSuccess &&
    canOfferGroupManualPlacement(schematicQuery.data?.cases ?? [], actions);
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

  const railIssueBanner = (codes: readonly string[]) =>
    codes.length === 0 ? undefined : (
      <StructurePhaseRailIssueBanner
        codes={codes}
        data={data}
        stage={stage}
        onCancelStart={() => {
          setCancelStartStageId(stage.stageId);
          stageLifecycleMutation.mutate('RevertToReadyStage');
        }}
        cancelStartPending={
          cancelStartStageId === stage.stageId &&
          stageLifecycleMutation.isPending &&
          stageLifecycleMutation.variables === 'RevertToReadyStage'
        }
        cancelStartError={
          cancelStartStageId === stage.stageId
            ? stageLifecycleMutation.error
            : null
        }
      />
    );

  const openCompose = (focusSearch = false) => {
    setComposeFocusSearch(focusSearch);
    setComposeOpen(true);
  };

  const closeRulesEdit = () => {
    setEdit(null);
    setRulesEditStage(null);
  };

  /** Open Qualif/Prog editor for a source stage without changing the selected stage card. */
  const openExitEdit = (
    kind: ExitKind,
    sourceStage: StructureStageHubSummary = stage,
  ) => {
    setRulesEditStage(sourceStage);
    setEdit(kind);
  };

  const exitEditOptions = (): {
    kind: ExitKind;
    label: string;
    onSelect: () => void;
  }[] => {
    const options: {
      kind: ExitKind;
      label: string;
      onSelect: () => void;
    }[] = [];
    if (canEditQualif) {
      options.push({
        kind: 'qualification',
        label: t('fiche.exitKind.qualification'),
        onSelect: () => openExitEdit('qualification'),
      });
    }
    if (canEditProg) {
      options.push({
        kind: 'progression',
        label: t('fiche.exitKind.progression'),
        onSelect: () => openExitEdit('progression'),
      });
    }
    return options;
  };

  const renderAvalSourceAction = (group: FeedGroup): ReactNode => {
    const present = exitKindsPresent(group);
    const peer = data.stages.find((s) => s.stageId === group.peerId);
    if (!peer) return null;

    const peerActions = peer.actions ?? [];
    const options: {
      kind: ExitKind;
      label: string;
      onSelect: () => void;
    }[] = [];

    if (
      present.has('qualification') &&
      peerActions.includes('ReplaceQualificationRules')
    ) {
      options.push({
        kind: 'qualification',
        label: t('fiche.exitKind.qualification'),
        onSelect: () => openExitEdit('qualification', peer),
      });
    }
    if (
      present.has('progression') &&
      peerActions.includes('ReplaceProgressionRules')
    ) {
      options.push({
        kind: 'progression',
        label: t('fiche.exitKind.progression'),
        onSelect: () => openExitEdit('progression', peer),
      });
    }

    if (options.length === 0) return null;

    return <ExitKindMenu label={t('fiche.editExits')} options={options} />;
  };

  const heroFacts = resolveStructurePhaseHeroFacts(stage, showPlacementBlock)
    .map((wire) => {
      const value = wire.value;
      const pluralCount =
        typeof value === 'number' ? value : Number.parseInt(String(value), 10);
      switch (wire.statKey) {
        case 'groups':
          return {
            statKey: wire.statKey,
            value,
            icon: <GroupsFormatIcon size="sm" />,
            label: t('fiche.stat.groups', { count: pluralCount }),
          };
        case 'rounds':
          return {
            statKey: wire.statKey,
            value,
            icon: <RoundsStatIcon size="sm" />,
            label: t('fiche.stat.rounds', { count: pluralCount }),
          };
        case 'third-place':
          return {
            statKey: wire.statKey,
            value: '',
            icon: <RoundsStatIcon size="sm" />,
            label: t('cupShape.thirdPlace'),
          };
        case 'matchdays':
          return {
            statKey: wire.statKey,
            value,
            icon: <MatchdayStatIcon size="sm" />,
            label: t('fiche.stat.matchdays', { count: pluralCount }),
          };
        case 'swiss-rounds':
          return {
            statKey: wire.statKey,
            value,
            icon: <RoundsStatIcon size="sm" />,
            label:
              stage.status === 'Completed'
                ? t('fiche.stat.swissRoundsCompleted', { count: pluralCount })
                : typeof value === 'string' && value.includes('/')
                  ? t('fiche.stat.swissRoundsGeneratedCaption')
                  : t('fiche.stat.rounds', { count: pluralCount }),
          };
        case 'places':
          return {
            statKey: wire.statKey,
            value,
            icon: <LayersIcon size="sm" />,
            label: t('fiche.stat.places', { count: pluralCount }),
          };
      }
    })
    .filter((fact): fact is NonNullable<typeof fact> => fact != null);

  const showHeroStats = heroFacts.length > 0;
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
  const qualifiersResolvedEyebrow = (
    <CompositionQualifiersResolvedMeta
      resolved={qualifiersResolvedCount}
      configured={qualifiersConfiguredVolume}
      ready={qualifiersInboundReady}
    />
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
  const compositionInboundResolvedGaugeFooter =
    showCompositionInboundResolvedGauge &&
    compositionTeamsGaugeVariant === 'resolved' ? (
      <CompositionInboundResolvedGauge
        resolved={compositionResolvedGaugeStats!.resolved}
        total={compositionResolvedGaugeStats!.total}
        mode={compositionTileMode}
      />
    ) : null;
  const compositionPopulationGaugeFooter = showCompositionPopulationGauge ? (
    <CompositionPopulationGauge
      current={populationMeterCurrent}
      capacity={placesN!}
      presentationContext={{
        formatKind: stageDiagnosticContext.formatKind,
        stageStatus: stageDiagnosticContext.stageStatus,
        isEntryBaselineStage: stageDiagnosticContext.isEntryBaselineStage,
        hasInboundQualProgFeed: stageDiagnosticContext.hasInboundQualProgFeed,
        manualEntryCount: compositionPrepActions
          ? stageDiagnosticContext.manualEntryCount
          : (stage.compositionEntryCount ??
            stageDiagnosticContext.manualEntryCount),
      }}
      className={
        sharedCompositionPopulationGauge
          ? 'structure-phase-composition__population-gauge--span-sources'
          : undefined
      }
    />
  ) : null;
  const compositionTeamsGaugeFooter =
    compositionTeamsGaugeVariant === 'entries'
      ? compositionPopulationGaugeFooter
      : compositionInboundResolvedGaugeFooter;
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
  const staleDrawResolutionPanel = showStaleDrawResolution ? (
    <StructureStaleDrawResolutionActions
      activeDraw={activeDraw}
      releaseCta={releaseCta}
      stageDraws={overviewDraws}
      redoPending={staleRedoMutation.isPending}
      releasePending={releaseMutation.isPending}
      redoError={staleRedoMutation.error}
      releaseError={releaseMutation.error}
      confirmRedoOpen={staleRedoConfirmOpen}
      confirmReleaseOpen={staleReleaseConfirmOpen}
      structureStages={data.stages}
      onOpenConfirmRedo={() => setStaleRedoConfirmOpen(true)}
      onOpenConfirmRelease={() => setStaleReleaseConfirmOpen(true)}
      onCancelConfirmRedo={() => setStaleRedoConfirmOpen(false)}
      onCancelConfirmRelease={() => setStaleReleaseConfirmOpen(false)}
      detailGroups={drawOverviewQuery.data?.groups}
      detailRoster={data.participants.entries}
      onConfirmRedo={() => {
        if (activeDraw && !staleRedoMutation.isPending) {
          staleRedoMutation.mutate(activeDraw.id);
        }
      }}
      onConfirmRelease={() => {
        const drawId =
          activeDraw != null && releaseFooterMode(activeDraw) !== 'hidden'
            ? activeDraw.id
            : releasableDraw?.id;
        if (drawId && !releaseMutation.isPending) {
          releaseMutation.mutate(drawId);
        }
      }}
    />
  ) : null;
  const placementOperationalProps = showAffectationSection
    ? {
        competitionId: data.competitionId,
        placesN,
        poolFilled,
        occupiedPlacesCount,
        occupancyReady:
          stage.formatKind === 'Championship' ||
          stage.formatKind === 'Swiss' ||
          schematicQuery.isSuccess,
        showDrawCta,
        showActivateDrawCta: isCompletedStage ? false : showActivateDrawCta,
        showResolvedPoolGauge: compositionPrepActions
          ? showDrawCta ||
            showActivateDrawCta ||
            stage.formatKind === 'Championship' ||
            stage.formatKind === 'Swiss'
          : false,
        compositionTileMode,
        canManualPlace: isCompletedStage ? false : canShowManualPlacementMenu,
        manualPlacementMenuItems,
        onManualPlacementTargetSelect,
        manualPlacementMenuOpen,
        onManualPlacementMenuOpenChange: setManualPlacementMenuOpen,
        canEditDraw: canAuthorDrawRulesP1,
        showReleaseCta: isCompletedStage ? false : showReleaseCta,
        hasNonCancelledDraw,
        activeDraw: Boolean(activeDraw),
        blockPerformDrawCta,
        createBlockedShort,
        createBlockedNamedLines,
        createBlockedReason,
        showCreateBlockedCaption,
        showPoolHint,
        releasableAlignedCount,
        releasableTotal: releaseCta.total,
        releaseButtonLabel,
        releaseDisabled: releaseCta.disabled,
        releaseDisabledReason: releaseCta.disabled
          ? releaseCta.disabledReason
          : null,
        releasePending: releaseMutation.isPending,
        deactivateDrawPending: deactivateDrawMutation.isPending,
        onOpenDrawWorkflow: () => setDrawWorkflowOpen(true),
        onActivateDraw: () => {
          if (canAuthorDrawRulesP1) {
            setEdit('tirage-activate');
          }
        },
        onEditDrawParams: () => {
          if (canAuthorDrawRulesP1) {
            setEdit('tirage-params');
          }
        },
        onManualPlace: () => {
          setManualPlacementMenuOpen(true);
        },
        onReleasePlacements: () => setReleaseConfirmOpen(true),
        onDeactivateDraw: () => setDeactivateDrawOpen(true),
        slotFeedMissingActive,
        drawLaunchable: showDrawCta && launchAllowed,
        drawExecutionBadge: stage.drawExecutionBadge ?? null,
        stageStatus: stage.status,
        slotFeedPresentationContext: {
          formatKind: stageDiagnosticContext.formatKind,
          stageStatus: stageDiagnosticContext.stageStatus,
        },
        drawOperationalReady: drawOverviewFailed ? undefined : drawGateReady,
        drawReadinessChecklist,
        placesDiagnostics:
          placesBannersForStrip.length > 0 ? (
            <StructureOperationalIssueBanner
              codes={placesBannersForStrip}
              diagnosticContext={stageDiagnosticContext}
            />
          ) : undefined,
        staleDrawResolutionPanel,
      }
    : null;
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

  const compositionEmptyAction = canComposeTeams ? (
    <button
      type="button"
      className="ds-btn ds-btn--primary"
      onClick={() => openCompose(false)}
    >
      <PlusIcon size="sm" aria-hidden="true" />
      {t('entries.addAffectation')}
    </button>
  ) : null;

  const compositionComposeToolbar = canComposeTeams ? (
    <Tooltip content={teamsComposeActionLabel}>
      <button
        type="button"
        className={compactIcon}
        aria-label={teamsComposeActionLabel}
        onClick={() => openCompose(false)}
      >
        {teamsHasListContent ? (
          <PencilIcon size="sm" />
        ) : (
          <PlusIcon size="sm" />
        )}
      </button>
    </Tooltip>
  ) : null;
  // Overflow removed — Edit/Delete live in the header toolbar.

  const sortiesEditControl = (() => {
    if (hasExits) {
      const options = exitEditOptions();
      if (options.length === 0) return undefined;
      return <ExitKindMenu label={t('fiche.editExits')} options={options} />;
    }
    if (!canCreateExit) return undefined;
    // Qual XOR Prog — open the single available editor.
    const kind: ExitKind = canEditQualif ? 'qualification' : 'progression';
    return (
      <Tooltip content={t('fiche.addExit')}>
        <button
          type="button"
          className={compactIcon}
          aria-label={t('fiche.addExit')}
          onClick={() => openExitEdit(kind)}
        >
          <PlusIcon size="sm" />
        </button>
      </Tooltip>
    );
  })();

  const attributionEditControl = (() => {
    if (hasAttribution) {
      if (!canEditPlacement) return undefined;
      return (
        <Tooltip content={t('fiche.edit')}>
          <button
            type="button"
            className={compactIcon}
            aria-label={t('fiche.edit')}
            onClick={() => setEdit('placement')}
          >
            <PencilIcon size="sm" />
          </button>
        </Tooltip>
      );
    }
    if (!canCreateAttribution) return undefined;
    return (
      <Tooltip content={t('fiche.addAttribution')}>
        <button
          type="button"
          className={compactIcon}
          aria-label={t('fiche.addAttribution')}
          onClick={() => setEdit('placement')}
        >
          <PlusIcon size="sm" />
        </button>
      </Tooltip>
    );
  })();

  return (
    <StructureDefinitiveReleaseOffer
      competitionId={data.competitionId}
      stageId={stage.stageId}
    >
      <section
        className="structure-fiche structure-fiche--flat"
        aria-labelledby="phase-overview-heading"
      >
        <StructurePhaseFicheHeader
          stage={stage}
          competitionId={data.competitionId}
          competitionStatus={data.status}
          structureStages={data.stages}
          formatLabel={formatLabel}
          editingName={editingName}
          nameDraft={nameDraft}
          renameMutation={renameMutation}
          canRename={canRename && !isCompletedStage}
          compactIcon={compactIcon}
          onNameDraftChange={setNameDraft}
          onBeginRename={beginRename}
          onCancelRename={cancelRename}
          onCommitRename={commitRename}
        />

        {drawOverviewFailed ? (
          <>
            <ErrorState error={drawOverviewQuery.error} />
            <button
              type="button"
              className="ds-btn ds-btn--secondary ds-btn--sm"
              onClick={() => void drawOverviewQuery.refetch()}
            >
              {tCommon('unexpectedError.retry')}
            </button>
          </>
        ) : null}

        <StructureCascadeReplaceAction
          stage={stage}
          competitionId={data.competitionId}
        >
          <StructureResolutionReleaseAction
            stage={stage}
            competitionId={data.competitionId}
          >
            <div
              className={[
                'structure-phase-tile',
                'structure-phase-tile--composition',
                'structure-phase-composition',
                showCompositionBandEmpty
                  ? 'structure-phase-composition--band-empty'
                  : null,
                compositionTileMode === 'exploitation'
                  ? 'structure-phase-composition--mode-exploitation'
                  : null,
                compositionTileMode === 'historical'
                  ? 'structure-phase-composition--mode-historical'
                  : null,
              ]
                .filter(Boolean)
                .join(' ')}
            >
              <StructureDefinitiveReleaseBanner
                stage={stage}
                stages={data.stages}
                competitionId={data.competitionId}
              />
              <StructurePhaseCompositionBand
                showCompositionBandEmpty={showCompositionBandEmpty}
                compositionGridClass={compositionGridClass}
                compositionEmptyAction={compositionEmptyAction}
                showQualifiersSection={showQualifiersSection}
                structureHubBackgroundRefresh={structureHubBackgroundRefresh}
                qualifiersResolvedEyebrow={qualifiersResolvedEyebrow}
                compositionComposeToolbar={compositionComposeToolbar}
                feedGroups={qualifiersPanelGroups}
                inboundComposition={stage.inboundComposition}
                entries={data.participants.entries}
                formatKind={stage.formatKind}
                schematicReady={schematicQuery.isSuccess}
                schematic={
                  schematicQuery.isSuccess ? schematicQuery.data : undefined
                }
                entryPlaceProjections={entryPlaceProjections}
                onViewPhase={onSelectStage}
                renderAvalSourceAction={renderAvalSourceAction}
                compositionPopulationGaugeFooter={compositionTeamsGaugeFooter}
                sharedCompositionPopulationGauge={
                  sharedCompositionPopulationGauge
                }
                showTeamsSection={showTeamsSection}
                showCompositionContentEmpty={showCompositionContentEmpty}
                showPopulationColumn={showPopulationColumn}
                showPlaceAssignmentSection={showPlaceAssignmentSection}
                showCompositionDrawSection={showCompositionDrawSection}
                entryProvenanceByEntryId={entryProvenanceByEntryId}
                compositionTeamRows={compositionTeamRows}
                canCompose={canComposeTeams}
                teamsComposeActionLabel={teamsComposeActionLabel}
                compactIcon={compactIcon}
                openCompose={openCompose}
                teamsHasListContent={teamsHasListContent}
                teamsRuntimePresentation={teamsRuntimePresentation}
                capacityIssueBanner={railIssueBanner(capacityBanners)}
                stage={stage}
                placedEntryIds={placedEntryIds}
                populationFeedVolume={populationFeedVolume}
                placementOperationalProps={placementOperationalProps}
                showPlacementBlock={showPlacementBlock}
                showDrawCta={showDrawCta}
                showActivateDrawCta={showActivateDrawCta}
                competitionId={data.competitionId}
                structureStages={data.stages}
                materializePresentation={materializePresentation}
                stageHasAppliedDraw={stageHasAppliedDraw}
                compositionTileMode={compositionTileMode}
                placesStripLayout={placesStripLayout}
              />
            </div>

            <StructurePhaseSchematicAndAside
              showHeroStats={showHeroStats}
              heroFacts={heroFacts}
              canRebuild={canRebuild}
              onOpenSkeleton={() => setSkeletonOpen(true)}
              schematicQuery={schematicQuery}
              stage={stage}
              initialHighlightSlotKey={initialHighlightSlotKey}
              onInitialHighlightConsumed={onInitialEditConsumed}
              hasExits={hasExits}
              cupPairProductionStates={cupPairProductionStates}
              canManualPlace={canManualPlace}
              onManualPlaceActivate={(place) => {
                const key = place.formPosition.slotKey?.trim();
                if (!key) return;
                setManualSlotKey(key);
                setManualOpen(true);
              }}
              onGroupPlaceActivate={(place) => {
                const interaction = resolveGroupSeatInteraction(place, {
                  actions: stage.actions ?? [],
                });
                if (
                  interaction.kind !== 'place' &&
                  interaction.kind !== 'edit'
                ) {
                  return;
                }
                const seatGroupId =
                  place.formPosition.kind === 'GroupPlace'
                    ? (place.formPosition.groupId?.trim() ?? null)
                    : null;
                if (!seatGroupId) {
                  return;
                }
                if (canSetGroupMembership(stage.actions ?? [])) {
                  setGroupPlace(null);
                  setFixedGroupId(seatGroupId);
                } else {
                  setFixedGroupId(null);
                  setGroupPlace(place);
                }
                setGroupSession((value) => value + 1);
                setGroupOpen(true);
              }}
              groupActions={stage.actions}
              schematicIssuesBanner={(() => {
                const placesBanner = !showPlacementBlock
                  ? railIssueBanner(placesBanners)
                  : undefined;
                const hasCupBracketReadiness =
                  blockerDetailsForStage(
                    data,
                    stage.stageId,
                    'CupBracketInvalid',
                  ).length > 0;
                if (!placesBanner && !hasCupBracketReadiness) {
                  return undefined;
                }
                return (
                  <>
                    {placesBanner}
                    {hasCupBracketReadiness ? (
                      <StructureReadinessAttributedBlockerBanner
                        data={data}
                        stageId={stage.stageId}
                      />
                    ) : null}
                  </>
                );
              })()}
              showAsideMatchsSection={showAsideMatchsSection}
              structureHubBackgroundRefresh={structureHubBackgroundRefresh}
              placementOperationalProps={placementOperationalProps}
              showPlacementBlock={showPlacementBlock}
              showDrawCta={showDrawCta}
              showActivateDrawCta={showActivateDrawCta}
              competitionId={data.competitionId}
              structureStages={data.stages}
              materializePresentation={materializePresentation}
              stageHasAppliedDraw={stageHasAppliedDraw}
              showOutRail={showOutRail}
              showSortiesRail={showSortiesRail}
              showAttributionRail={showAttributionRail}
              sortiesEditControl={sortiesEditControl}
              exitsBanners={railIssueBanner(exitsBanners)}
              outboundGroups={outboundGroups}
              onSelectStage={onSelectStage}
              attributionEditControl={attributionEditControl}
              attributionBanners={railIssueBanner(attributionBanners)}
              hasAttribution={hasAttribution}
              finalRankings={finalRankings}
            />

            <StructurePhaseRegulationStrip
              stage={stage}
              regulationHref={regulationHref}
              matchBound={matchBound}
              standingBound={standingBound}
              showStanding={standingBound !== null}
              showConfrontation={showConfrontation}
              canEditMatch={canEditMatch}
              canRebind={canRebind}
              canEditStanding={canEditStanding}
              canEditTie={canEditTie}
              onEditMatch={() =>
                setEdit(canEditMatch ? 'matchs' : 'rebind-match')
              }
              onEditStanding={() =>
                setEdit(canEditStanding ? 'classement' : 'rebind-standing')
              }
              onEditConfrontation={() => setEdit('confrontation')}
              standingIssues={
                standingBanners.length > 0
                  ? railIssueBanner(standingBanners)
                  : undefined
              }
              confrontationIssues={
                confrontationBanners.length > 0
                  ? railIssueBanner(confrontationBanners)
                  : undefined
              }
            />

            <EditSkeletonDialog
              data={data}
              stage={stage}
              open={skeletonOpen}
              onClose={() => setSkeletonOpen(false)}
            />
            <StructurePhaseRulesDialogs
              data={data}
              stage={stage}
              rulesEditStage={rulesEditStage}
              edit={edit}
              setEdit={setEdit}
              closeRulesEdit={closeRulesEdit}
              canAuthorDrawRulesP1={canAuthorDrawRulesP1}
              drawRulesLocked={drawRulesLocked}
            />
            <ConfirmDialog
              open={deactivateDrawOpen}
              title={t('regulation.deactivateDrawConfirmTitle')}
              message={t('regulation.deactivateDrawConfirmBody')}
              confirmLabel={t('fiche.deactivateDraw')}
              cancelLabel={tCommon('cancel')}
              closeLabel={tCommon('close')}
              danger
              confirmPending={deactivateDrawMutation.isPending}
              footerStatus={
                deactivateDrawMutation.isError ? (
                  <MutationError
                    error={deactivateDrawMutation.error}
                    structureStages={data.stages}
                  />
                ) : null
              }
              onConfirm={() => deactivateDrawMutation.mutate()}
              onCancel={() => setDeactivateDrawOpen(false)}
            />
            <ConfirmDialog
              open={releaseConfirmOpen}
              title={tDraw('confirmReleaseTitle')}
              message={tDraw('confirmRelease')}
              confirmLabel={releaseButtonLabel || tDraw('releasePlacements')}
              confirmIcon={<UnlockIcon size="sm" />}
              cancelLabel={tCommon('close')}
              closeLabel={tCommon('close')}
              confirmDisabled={releaseMutation.isPending}
              confirmPending={releaseMutation.isPending}
              confirmPendingLabel={tDraw('releasingPlacements')}
              footerStatus={
                releaseMutation.isError ? (
                  <MutationError
                    error={releaseMutation.error}
                    structureStages={data.stages}
                  />
                ) : null
              }
              onCancel={() => {
                if (releaseMutation.isPending) {
                  return;
                }
                setReleaseConfirmOpen(false);
              }}
              onConfirm={() => {
                if (!releasableDraw || releaseMutation.isPending) {
                  return;
                }
                releaseMutation.mutate(releasableDraw.id);
              }}
            />
            <StructureDrawDialogHost
              competitionId={data.competitionId}
              competitionStatus={data.status}
              stage={stage}
              structureStages={data.stages}
              blockDetailRoster={data.participants.entries}
              open={drawWorkflowOpen}
              onClose={() => setDrawWorkflowOpen(false)}
            />
            <StructureCompositionDialog
              open={composeOpen}
              onClose={() => {
                setComposeOpen(false);
                setComposeFocusSearch(false);
              }}
              competitionId={data.competitionId}
              stage={stage}
              stages={data.stages}
              entries={data.participants.entries}
              reservedFromFeeds={populationFeedVolume}
              focusSearch={composeFocusSearch}
            />
            {manualOpen && manualSlotKey != null ? (
              <StructureManualPlacementDialog
                open
                onClose={() => {
                  setManualOpen(false);
                  setManualSlotKey(null);
                }}
                competitionId={data.competitionId}
                stage={stage}
                structureStages={data.stages}
                entries={data.participants.entries}
                cases={schematicQuery.data?.cases ?? []}
                initialSlotKey={manualSlotKey}
              />
            ) : null}
            <StructureGroupPlacementDialog
              key={groupSession}
              open={groupOpen}
              onClose={() => {
                setGroupOpen(false);
                setGroupPlace(null);
                setFixedGroupId(null);
              }}
              competitionId={data.competitionId}
              stage={stage}
              structureStages={data.stages}
              entries={data.participants.entries}
              cases={schematicQuery.data?.cases ?? []}
              place={groupPlace}
              fixedGroupId={fixedGroupId}
            />
            <StructurePhaseRegulationDialogs
              data={data}
              stage={stage}
              edit={edit}
              setEdit={setEdit}
            />
          </StructureResolutionReleaseAction>
        </StructureCascadeReplaceAction>
      </section>
    </StructureDefinitiveReleaseOffer>
  );
}
