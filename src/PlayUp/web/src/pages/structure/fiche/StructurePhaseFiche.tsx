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
  type SetStateAction,
  type ReactNode,
} from 'react';
import { useSyncWhen } from '@myclub/design-system';
import { useTranslation } from 'react-i18next';
import {
  fetchStageOverview,
  fetchStageSchematic,
  renameStage,
} from '../../../api';
import { Button, ConfirmDialog, Tooltip } from '@myclub/design-system';
import {
  GroupsFormatIcon,
  LayersIcon,
  MatchdayStatIcon,
  PlusIcon,
  PencilIcon,
  RoundsStatIcon,
  UnlockIcon,
} from '../../../playup-ui/icons/contentIcons';
import { queryKeys } from '../../../queryKeys';
import { useClearMutationsOnOpen } from '@myclub/design-system';
import { ErrorState, MutationError } from '../../../ui';
import { patchStageNameOptimistic } from '../shared/structureQueryCache';
import type { StructureStageHubSummary, StructureView } from '../../../types';
import { EditSkeletonDialog } from '../schematic/StructureGraphDialogs';
import { StructureManualPlacementDialog } from '../draw/StructureManualPlacementDialog';
import { StructureGroupPlacementDialog } from '../draw/StructureGroupPlacementDialog';
import {
  canSetGroupMembership,
  resolveGroupSeatInteraction,
} from '../../../model/structure/draw/manualGroupPlacementUi';
import { StructureDrawDialogHost } from '../draw/StructureDrawDialogHost';
import { StructureCompositionDialog } from '../composition/StructureCompositionDialog';
import { useStructurePhaseDrawMutations } from './useStructurePhaseDrawMutations';
import { buildPhaseView } from '../../../model/structure/phase/buildPhaseView';
import type { PhaseDialog } from './phaseDialog';
import { StructurePhaseFicheHeader } from './StructurePhaseFicheHeader';
import { StructureReadinessAttributedBlockerBanner } from '../issues/StructureReadinessAttributedBlockerBanner';
import { blockerDetailsForStage } from '../../../model/structure/issues/structureReadinessBlockerDetails';
import { StructurePhaseSchematicAndAside } from './StructurePhaseSchematicAndAside';
import { StructurePhaseRailIssueBanner } from '../schematic/structurePhaseRailIssueBanner';
import { StructureOperationalIssueBanner } from '../issues/StructureOperationalIssueBanner';
import { releaseFooterMode } from '../../../model/structure/draw/drawActions';
import { StructureCascadeReplaceAction } from '../resolution/StructureCascadeReplaceAction';
import { StructureDefinitiveReleaseBanner } from '../resolution/StructureDefinitiveReleaseBanner';
import { StructureDefinitiveReleaseOffer } from '../resolution/StructureDefinitiveReleaseOffer';
import { StructureResolutionReleaseAction } from '../resolution/StructureResolutionReleaseAction';
import { StructureStaleDrawResolutionActions } from '../resolution/StructureStaleDrawResolutionActions';
import { type StructureSectionId } from '../../../model/structure/structureHubSections';
import { resolveStructurePhaseHeroFacts } from '../../../model/structure/fiche/structurePhaseHeroFacts';
import type { StructureFocusId } from '../../../model/structure/structureNavigation';
import '../../regulation/regulation-shared.css';

import {
  exitKindsPresent,
  type ExitKind,
  type FeedGroup,
} from '../../../model/structure/composition/structurePhaseFeeds';
import { CompositionPopulationGauge } from '../composition/CompositionPopulationGauge';
import { CompositionInboundResolvedGauge } from '../shared/CompositionInboundResolvedGauge';
import { StructurePhaseCompositionBand } from './StructurePhaseCompositionBand';
import { InboundQualificationActions } from '../composition/InboundQualificationActions';
import { InboundProgressionAction } from '../composition/InboundProgressionAction';
import { CompositionQualifiersResolvedMeta } from '../composition/CompositionQualifiersResolvedMeta';
import { ExitKindMenu } from '../schematic/StructurePhaseRails';
import { StructurePhaseRegulationStrip } from '../regulation/StructurePhaseRegulationStrip';
import { useStructureStageLifecycleMutation } from '../shared/useStructureStageLifecycleMutation';
import {
  useStructurePhaseDeepLink,
  type EditTarget,
} from './useStructurePhaseDeepLink';
import { useStructureManualPlacementMenu } from './useStructureManualPlacementMenu';
import {
  StructurePhaseRegulationDialogs,
  StructurePhaseRulesDialogs,
} from './StructurePhaseRulesDialogs';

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
  const [dialog, setDialog] = useState<PhaseDialog | null>(null);
  const [editingName, setEditingName] = useState(false);
  const [nameDraft, setNameDraft] = useState('');
  const pendingViewDrawFocusRef = useRef(false);
  const [manualPlacementMenuOpen, setManualPlacementMenuOpen] = useState(false);
  /** Remounts the group dialog for each new placement, keeping it mounted while it closes. */
  const [groupSession, setGroupSession] = useState(0);
  const closeDialogOfKind = (...kinds: PhaseDialog['kind'][]) =>
    setDialog((current) =>
      current && kinds.includes(current.kind) ? null : current,
    );

  useSyncWhen(true, stage?.stageId ?? '', () => {
    setDialog(null);
    setEditingName(false);
    setNameDraft('');
    setManualPlacementMenuOpen(false);
  });

  const { deactivateDrawMutation, releaseMutation, staleRedoMutation } =
    useStructurePhaseDrawMutations({
      competitionId: data.competitionId,
      stageId: stage?.stageId ?? '',
      onDeactivated: () => closeDialogOfKind('deactivate-draw'),
      onReleased: () => {
        closeDialogOfKind('release', 'stale-release');
        pendingViewDrawFocusRef.current = true;
      },
      onRedone: () => closeDialogOfKind('stale-redo'),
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

  useClearMutationsOnOpen(
    dialog?.kind === 'deactivate-draw',
    deactivateDrawMutation,
  );
  useClearMutationsOnOpen(dialog?.kind === 'release', releaseMutation);
  useClearMutationsOnOpen(dialog?.kind === 'stale-redo', staleRedoMutation);
  useClearMutationsOnOpen(dialog?.kind === 'stale-release', releaseMutation);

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
    openDialog: setDialog,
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

  const schematic = schematicQuery.isSuccess ? schematicQuery.data : undefined;
  const overview = drawOverviewQuery.data;
  const view = useMemo(
    () =>
      stage
        ? buildPhaseView({
            data,
            stage,
            schematic,
            overview,
            language: i18n.language,
            t,
            tDraw,
          })
        : null,
    [data, stage, schematic, overview, i18n.language, t, tDraw],
  );

  const {
    canShowManualPlacementMenu,
    manualPlacementMenuItems,
    onManualPlacementTargetSelect,
  } = useStructureManualPlacementMenu({
    data,
    stage,
    schematicQuery,
    t,
    openDialog: setDialog,
    setGroupSession,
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

  if (!stage || !view) {
    return (
      <section className="structure-fiche" aria-labelledby="fiche-empty">
        <h2 id="fiche-empty" className="structure-fiche__title">
          {t('hub.phaseFiche')}
        </h2>
        <p className="structure-panel__muted">{t('hub.noPhaseSelectedBody')}</p>
      </section>
    );
  }

  const {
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
  } = view;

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

  const openCompose = (focusSearch = false) =>
    setDialog({ kind: 'compose', focusSearch });

  /** Open Qualif/Prog editor for a source stage without changing the selected stage card. */
  const openExitEdit = (
    kind: ExitKind,
    sourceStage: StructureStageHubSummary = stage,
  ) => setDialog({ kind: 'edit', target: kind, sourceStage });

  const edit: EditTarget = dialog?.kind === 'edit' ? dialog.target : null;
  /** Editors opened from the fiche itself keep the source stage of the current editor. */
  const setEdit = (next: SetStateAction<EditTarget>) =>
    setDialog((current) => {
      const previous = current?.kind === 'edit' ? current : null;
      const target =
        typeof next === 'function' ? next(previous?.target ?? null) : next;
      if (!target) {
        return previous ? null : current;
      }
      return {
        kind: 'edit',
        target,
        sourceStage: previous?.sourceStage ?? null,
      };
    });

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

    const applicable = (stage.applicableQualificationSources ?? []).find(
      (source) => source.stageId === group.peerId,
    );
    const applicableProgression = (
      stage.applicableProgressionSources ?? []
    ).find((source) => source.stageId === group.peerId);
    if (!applicable && !applicableProgression && options.length === 0) {
      return null;
    }

    return (
      <div className="structure-feed-group__phase-actions-row">
        {applicable ? (
          <InboundQualificationActions
            competitionId={data.competitionId}
            destinationStageId={stage.stageId}
            applicable={[applicable]}
            blocked={[]}
          />
        ) : null}
        {applicableProgression ? (
          <InboundProgressionAction
            competitionId={data.competitionId}
            source={applicableProgression}
          />
        ) : null}
        {options.length > 0 ? (
          <ExitKindMenu label={t('fiche.editExits')} options={options} />
        ) : null}
      </div>
    );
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
  const qualifiersResolvedEyebrow = (
    <CompositionQualifiersResolvedMeta
      resolved={qualifiersResolvedCount}
      configured={qualifiersConfiguredVolume}
      ready={qualifiersInboundReady}
    />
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
      structureIssues={
        compositionTileMode === 'prep'
          ? (stage.structureIssues ?? [])
          : undefined
      }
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
  const staleDrawResolutionPanel = showStaleDrawResolution ? (
    <StructureStaleDrawResolutionActions
      activeDraw={activeDraw}
      releaseCta={releaseCta}
      stageDraws={overviewDraws}
      redoPending={staleRedoMutation.isPending}
      releasePending={releaseMutation.isPending}
      redoError={staleRedoMutation.error}
      releaseError={releaseMutation.error}
      confirmRedoOpen={dialog?.kind === 'stale-redo'}
      confirmReleaseOpen={dialog?.kind === 'stale-release'}
      structureStages={data.stages}
      onOpenConfirmRedo={() => setDialog({ kind: 'stale-redo' })}
      onOpenConfirmRelease={() => setDialog({ kind: 'stale-release' })}
      onCancelConfirmRedo={() => closeDialogOfKind('stale-redo')}
      onCancelConfirmRelease={() => closeDialogOfKind('stale-release')}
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
        onOpenDrawWorkflow: () => setDialog({ kind: 'draw' }),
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
        onReleasePlacements: () => setDialog({ kind: 'release' }),
        onDeactivateDraw: () => setDialog({ kind: 'deactivate-draw' }),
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
  const compositionEmptyAction = canComposeTeams ? (
    <Button
      variant="primary"
      onClick={() => openCompose(false)}
      icon={<PlusIcon size="sm" aria-hidden="true" />}
    >
      {t('entries.addAffectation')}
    </Button>
  ) : null;

  const compositionComposeToolbar = canComposeTeams ? (
    <Tooltip content={teamsComposeActionLabel}>
      <Button
        variant="ghost"
        iconOnly
        iconDensity="compact"
        aria-label={teamsComposeActionLabel}
        onClick={() => openCompose(false)}
        icon={
          teamsHasListContent ? (
            <PencilIcon size="sm" />
          ) : (
            <PlusIcon size="sm" />
          )
        }
      />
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
        <Button
          variant="ghost"
          iconOnly
          iconDensity="compact"
          aria-label={t('fiche.addExit')}
          onClick={() => openExitEdit(kind)}
          icon={<PlusIcon size="sm" />}
        />
      </Tooltip>
    );
  })();

  const attributionEditControl = (() => {
    if (hasAttribution) {
      if (!canEditPlacement) return undefined;
      return (
        <Tooltip content={t('fiche.edit')}>
          <Button
            variant="ghost"
            iconOnly
            iconDensity="compact"
            aria-label={t('fiche.edit')}
            onClick={() => setEdit('placement')}
            icon={<PencilIcon size="sm" />}
          />
        </Tooltip>
      );
    }
    if (!canCreateAttribution) return undefined;
    return (
      <Tooltip content={t('fiche.addAttribution')}>
        <Button
          variant="ghost"
          iconOnly
          iconDensity="compact"
          aria-label={t('fiche.addAttribution')}
          onClick={() => setEdit('placement')}
          icon={<PlusIcon size="sm" />}
        />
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
          onNameDraftChange={setNameDraft}
          onBeginRename={beginRename}
          onCancelRename={cancelRename}
          onCommitRename={commitRename}
        />

        {drawOverviewFailed ? (
          <>
            <ErrorState error={drawOverviewQuery.error} />
            <Button
              variant="secondary"
              size="sm"
              onClick={() => void drawOverviewQuery.refetch()}
            >
              {tCommon('unexpectedError.retry')}
            </Button>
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
                stage={stage}
                competitionId={data.competitionId}
                structureStages={data.stages}
                entries={data.participants.entries}
                schematic={
                  schematicQuery.isSuccess ? schematicQuery.data : undefined
                }
                schematicReady={schematicQuery.isSuccess}
                backgroundRefresh={structureHubBackgroundRefresh}
                layout={{
                  bandEmpty: showCompositionBandEmpty,
                  gridClass: compositionGridClass,
                  tileMode: compositionTileMode,
                  placesStripLayout,
                  showQualifiers: showQualifiersSection,
                  showTeams: showTeamsSection,
                  showContentEmpty: showCompositionContentEmpty,
                  showPopulationColumn,
                  showPlaceAssignment: showPlaceAssignmentSection,
                  showDrawColumn: showCompositionDrawSection,
                  sharedPopulationGauge: sharedCompositionPopulationGauge,
                }}
                slots={{
                  emptyAction: compositionEmptyAction,
                  qualifiersEyebrow: qualifiersResolvedEyebrow,
                  composeToolbar: compositionComposeToolbar,
                  populationGauge: compositionTeamsGaugeFooter,
                  capacityBanner: railIssueBanner(capacityBanners),
                }}
                qualifiers={{ feedGroups: qualifiersPanelGroups }}
                teams={{
                  rows: compositionTeamRows,
                  provenanceByEntryId: entryProvenanceByEntryId,
                  placedEntryIds,
                  placeProjections: entryPlaceProjections,
                  hasListContent: teamsHasListContent,
                  presentation: teamsRuntimePresentation,
                  canCompose: canComposeTeams,
                  composeActionLabel: teamsComposeActionLabel,
                }}
                operations={{
                  placement: placementOperationalProps,
                  materialize: materializePresentation,
                  showPlacement: showPlacementBlock,
                  showDrawCta,
                  showActivateDrawCta,
                  drawApplied: stageHasAppliedDraw,
                }}
                actions={{
                  openCompose,
                  onViewPhase: onSelectStage,
                  renderSourceAction: renderAvalSourceAction,
                }}
              />
            </div>

            <StructurePhaseSchematicAndAside
              showHeroStats={showHeroStats}
              heroFacts={heroFacts}
              canRebuild={canRebuild}
              onOpenSkeleton={() => setDialog({ kind: 'skeleton' })}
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
                setDialog({ kind: 'manual', slotKey: key });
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
                const membership = canSetGroupMembership(stage.actions ?? []);
                setGroupSession((value) => value + 1);
                setDialog({
                  kind: 'group',
                  place: membership ? null : place,
                  fixedGroupId: membership ? seatGroupId : null,
                });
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
              open={dialog?.kind === 'skeleton'}
              onClose={() => closeDialogOfKind('skeleton')}
            />
            <StructurePhaseRulesDialogs
              data={data}
              stage={stage}
              rulesEditStage={
                dialog?.kind === 'edit' ? dialog.sourceStage : null
              }
              edit={edit}
              setEdit={setEdit}
              closeRulesEdit={() => closeDialogOfKind('edit')}
              canAuthorDrawRulesP1={canAuthorDrawRulesP1}
              drawRulesLocked={drawRulesLocked}
            />
            <ConfirmDialog
              open={dialog?.kind === 'deactivate-draw'}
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
              onCancel={() => closeDialogOfKind('deactivate-draw')}
            />
            <ConfirmDialog
              open={dialog?.kind === 'release'}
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
                closeDialogOfKind('release');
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
              open={dialog?.kind === 'draw'}
              onClose={() => closeDialogOfKind('draw')}
            />
            <StructureCompositionDialog
              open={dialog?.kind === 'compose'}
              onClose={() => closeDialogOfKind('compose')}
              competitionId={data.competitionId}
              stage={stage}
              stages={data.stages}
              entries={data.participants.entries}
              reservedFromFeeds={populationFeedVolume}
              focusSearch={dialog?.kind === 'compose' && dialog.focusSearch}
              manualEntriesAddAllowed={
                overview?.manualEntriesAddAllowed === true
              }
              manualEntriesRemovableIds={overview?.manualEntriesRemovableIds}
            />
            {dialog?.kind === 'manual' ? (
              <StructureManualPlacementDialog
                open
                onClose={() => closeDialogOfKind('manual')}
                competitionId={data.competitionId}
                stage={stage}
                structureStages={data.stages}
                entries={data.participants.entries}
                cases={schematicQuery.data?.cases ?? []}
                initialSlotKey={dialog.slotKey}
              />
            ) : null}
            <StructureGroupPlacementDialog
              key={groupSession}
              open={dialog?.kind === 'group'}
              onClose={() => closeDialogOfKind('group')}
              competitionId={data.competitionId}
              stage={stage}
              structureStages={data.stages}
              entries={data.participants.entries}
              cases={schematicQuery.data?.cases ?? []}
              place={dialog?.kind === 'group' ? dialog.place : null}
              fixedGroupId={
                dialog?.kind === 'group' ? dialog.fixedGroupId : null
              }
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
