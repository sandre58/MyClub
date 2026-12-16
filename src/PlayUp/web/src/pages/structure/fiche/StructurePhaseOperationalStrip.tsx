import {
  useMutation,
  useQueryClient,
  type UseMutationResult,
} from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { useId, useRef, useState, type RefObject } from 'react';
import { useTranslation } from 'react-i18next';
import type { TFunction } from 'i18next';
import {
  dematerializePhase,
  materializeCupFromOccupiedSlots,
  materializeMatches,
} from '../../../api';
import { ConfirmDialog } from '../../../design-system/components/ConfirmDialog';
import { DropDownButton } from '../../../design-system/components/DropDownButton';
import { RatioMessageGauge } from '../../../design-system/components/RatioMessageGauge';
import { TextLink } from '../../../design-system/components/TextLink';
import { Tooltip } from '../../../design-system/components/Tooltip';
import {
  CreateMatchesIcon,
  DrawPendingIcon,
  EmptySelectionIcon,
  PersonIcon,
  TrashIcon,
  UnlockIcon,
  ViewIcon,
} from '../../../design-system/icons/contentIcons';
import { SettingsNavIcon } from '../../../design-system/icons/shellIcons';
import { notify } from '../../../design-system/toastStore';
import { useClearMutationsOnOpen } from '../../../design-system/useClearMutationsOnOpen';
import { queryKeys } from '../../../queryKeys';
import type {
  CompetitionStatus,
  StructureMatchProductionGauge,
  StructureStageHubSummary,
} from '../../../types';
import {
  EmptyState,
  LoadingState,
  MutationError,
  PendingLabel,
} from '../../../ui';
import { StructureDrawReadinessChecklist } from '../draw/StructureDrawReadinessChecklist';
import { StructureOperationalRatioGauge } from './StructureOperationalGauge';
import type { DrawCtaPoolTone } from '../draw/structureDrawCtaPool';
import type { StructurePlacementOperationalSectionProps } from './structurePlacementOperationalProps';
import {
  materializeDisabledCaption,
  shouldConfirmCupMaterializeWithIncompleteEntryRound,
  type MaterializePresentation,
} from './structureMaterializeCopy';
import {
  drawPoolToneToRatioGaugeTone,
  operationalStripPoolTone,
  resolvePlaceOccupancyTone,
  resolveResolvedPoolTone,
} from './structureOperationalCopy';
import {
  isCompletedStageStatus,
  isDraftLikeStageStatus,
  isSuspendedStageStatus,
} from './structureOperationalMeterPresentation';
import { resolveDrawCtaPoolTone } from '../draw/structureDrawCtaPool';
import {
  scheduleQueryRefresh,
  scheduleStructureRefresh,
} from '../structureInvalidation';
import { CupMatchProductionFoldableSection } from '../matchs/CupMatchProductionFoldableSection';
import { cupMatchProductionShowsPerRoundBreakdown } from '../matchs/cupMatchProductionPresentation';
import { shouldShowCupEntryMaterializedMatchesStartAlert } from '../matchs/cupMatchProductionPresentation';
import { StructureMatchPhaseProgressGauge } from '../matchs/StructureMatchPhaseProgressGauge';
import {
  StructurePhaseDraftMatchsPrepare,
  StructurePhaseMatchsLifecycleBlock,
} from '../matchs/StructurePhaseMatchsLifecycleBlock';
import {
  resolveAsideMatchsStripContent,
  shouldShowMatchsSection,
  shouldShowProductionInMatchsSection,
} from '../matchs/structureMatchsSectionUi';
import {
  joinCompositionPlaceAssignmentSections,
  operationalStripGridColumns,
  withStripChildKey,
} from './structureOperationalStripLayout';
import { CupEntryRoundPlacementGauge } from './CupEntryRoundPlacementGauge';
import { CompositionInboundResolvedGauge } from '../composition/CompositionInboundResolvedGauge';
import type { CompositionTileMode } from '../composition/compositionTilePresentation';
import {
  mapMessageKind,
  matchProductionDematerializeEnabled,
  matchProductionDematerializeScope,
  matchProductionDematerializeVisible,
  matchProductionDematerializeDisabledCaption,
  matchProductionCupMaterializeButtonCopy,
  matchProductionMaterializeActionLabel,
  matchProductionMaterializeCommandCode,
  matchProductionMaterializeDisabledCaption,
  matchProductionMaterializeEnabled,
  matchProductionMaterializeVisible,
  resolveMatchProductionFollowUpText,
  resolveMatchProductionFrozenPartialText,
  resolveMatchProductionGaugeView,
  resolveMatchProductionMeterText,
  resolveMatchProductionPoolTone,
  toRatioMessageGaugeKind,
} from '../matchs/structureMatchProductionPresentation';
import {
  formatSwissMatchProgressCaption,
  resolveSwissMatchsGuidance,
} from '../matchs/swissMatchsGuidance';
import { StructureSwissGenerateNextRoundBlock } from '../matchs/StructureSwissGenerateNextRoundBlock';
import {
  swissGenerateDisplayedBlockers,
  swissReadyGenerateGuidanceBlockers,
  swissShowsGenerateButtonInCluster,
} from '../matchs/swissGenerateNextRoundStructure';
import { SwissNextRoundPreviewDialog } from '../matchs/SwissNextRoundPreviewDialog';
import { swissServerBlockersDisplayedInMatchs } from '../matchs/swissGenerateNextRoundStructure';
import { resolveMatchExploitationProgress } from '../matchs/structureMatchsSectionUi';
import {
  resolveDrawPoolMeterCopy,
  resolveGroupsPlacementMeterCopy,
  resolvePlaceOccupancyMeterCopy,
} from './structureOperationalStripMessages';
import { StripSection } from './structureOperationalStripSection';
import {
  StripDrawAppliedPanel,
  StripOperationalMessage,
  type StripOperationalMessageKind,
} from './structureOperationalStripUi';
import { Link } from 'react-router-dom';
import type { PlacesStripLayout } from '../composition/compositionTilePresentation';
import { shouldShowCompositionPrepActions } from '../composition/compositionTilePresentation';

const primaryBtn = 'ds-btn ds-btn--primary ds-btn--sm';
const secondaryBtn = 'ds-btn ds-btn--secondary ds-btn--sm';

type MaterializeMutationResult = UseMutationResult<
  {
    createdCount: number;
    attachedMatchIds: string[];
    alreadyComplete: boolean;
  },
  Error,
  void
>;

type DematerializeMutationResult = UseMutationResult<
  {
    removedMatchCount: number;
    removedRoundNumber: number | null;
  },
  Error,
  void
>;

type StripSectionKind = 'places' | 'draw' | 'matches';

export type StructureOperationalStripLayoutVariant =
  'composition' | 'aside-matchs';

function RatioAside({
  current,
  capacity,
  label,
  poolTone,
  loading,
  as: Root = 'div',
}: {
  current: number | null;
  capacity: number | null;
  label: string;
  poolTone: DrawCtaPoolTone;
  loading?: boolean;
  as?: 'div' | 'span';
}) {
  if (loading) {
    return (
      <Root className="structure-operational-strip__aside">
        <PendingLabel>{label}</PendingLabel>
      </Root>
    );
  }

  const unknown = capacity == null || capacity <= 0 || current == null;

  return (
    <Root
      className="structure-operational-strip__aside"
      data-pool-tone={poolTone}
    >
      {unknown ? (
        <span className="structure-operational-strip__ratio structure-operational-strip__ratio--unknown">
          —
        </span>
      ) : (
        <span className="structure-operational-strip__ratio">
          <span className="structure-operational-strip__ratio-filled">
            {current}
          </span>
          <span className="structure-operational-strip__ratio-sep">/</span>
          <span className="structure-operational-strip__ratio-cap">
            {capacity}
          </span>
        </span>
      )}
      <span className="structure-operational-strip__ratio-label">{label}</span>
    </Root>
  );
}

function MetricRow({
  aside,
  meter,
  as: Root = 'div',
}: {
  aside: ReactNode;
  meter: ReactNode;
  as?: 'div' | 'span';
}) {
  return (
    <Root className="structure-operational-strip__metric-row">
      {aside}
      <Root className="structure-operational-strip__metric-main">{meter}</Root>
    </Root>
  );
}

function MetricGaugeBlock({
  message,
  messageKind = 'info',
  gauge,
  footer,
  phrasingRoot = 'div',
}: {
  message: ReactNode;
  messageKind?: StripOperationalMessageKind;
  gauge?: ReactNode;
  footer?: ReactNode;
  phrasingRoot?: 'div' | 'span';
}) {
  const messageNode =
    typeof message === 'string' ? (
      <StripOperationalMessage kind={messageKind} as={phrasingRoot}>
        {message}
      </StripOperationalMessage>
    ) : (
      message
    );

  return (
    <>
      {messageNode}
      {gauge}
      {footer}
    </>
  );
}

function SectionUpdatingBody({
  updating,
  label,
  children,
}: {
  updating: boolean;
  label: string;
  children: ReactNode;
}) {
  if (updating) {
    return (
      <div className="structure-operational-strip__section-sync">
        <LoadingState size="region" label={label} />
      </div>
    );
  }
  return children;
}

export function StructurePhaseOperationalStrip({
  placement,
  showPlaces,
  showDraw,
  competitionId,
  competitionStatus,
  stage,
  structureStages,
  presentation,
  structureHubBackgroundRefresh = false,
  drawApplied,
  layoutVariant = 'composition',
  placesStripLayout = 'full',
  compositionDrawColumnHead = false,
  omitLifecycle = false,
}: {
  placement: StructurePlacementOperationalSectionProps | null;
  showPlaces: boolean;
  showDraw: boolean;
  competitionId: string;
  competitionStatus: CompetitionStatus;
  stage: StructureStageHubSummary;
  /** Hub phases for structure-aware mutation copy (downstream consumer names). */
  structureStages: readonly StructureStageHubSummary[];
  presentation: MaterializePresentation | null;
  structureHubBackgroundRefresh?: boolean;
  drawApplied: boolean;
  layoutVariant?: StructureOperationalStripLayoutVariant;
  placesStripLayout?: PlacesStripLayout;
  /** Composition band: PanelHead owns the draw title in the standalone draw column. */
  compositionDrawColumnHead?: boolean;
  /** When true, MatchesColumn (if rendered) omits lifecycle CTAs — fiche header owns lifecycle. */
  omitLifecycle?: boolean;
}) {
  const { t } = useTranslation('structure');
  const { t: tActions } = useTranslation('actions');
  const { t: tCommon } = useTranslation('common');
  const queryClient = useQueryClient();
  const [dematerializeConfirmOpen, setDematerializeConfirmOpen] =
    useState(false);
  const [materializeConfirmOpen, setMaterializeConfirmOpen] = useState(false);
  const [swissPreviewOpen, setSwissPreviewOpen] = useState(false);
  const swissPreviewReturnRef = useRef<HTMLElement | null>(null);

  const openSwissPreview = (returnFocusRef: RefObject<HTMLElement | null>) => {
    if ((stage.swissGenerateNextRound?.generatedRoundCount ?? 0) < 1) {
      return;
    }
    swissPreviewReturnRef.current = returnFocusRef.current;
    setSwissPreviewOpen(true);
  };

  const closeSwissPreview = () => {
    setSwissPreviewOpen(false);
  };

  const materialize = stage.materialize;
  const dematerializeScope = matchProductionDematerializeScope(stage);
  const showDematerializeDialog = matchProductionDematerializeVisible(stage);

  const materializeMutation = useMutation({
    mutationFn: () => {
      const commandCode = matchProductionMaterializeCommandCode(stage);
      return commandCode === 'MaterializeFromOccupiedSlots'
        ? materializeCupFromOccupiedSlots(stage.stageId, {
            planEntireRound: true,
          })
        : materializeMatches(stage.stageId);
    },
    onSuccess: (result) => {
      setMaterializeConfirmOpen(false);
      // Created matches show up on the strip. Toast only when nothing changed.
      if (result.alreadyComplete) {
        notify.success(t('fiche.materialize.successAlreadyComplete'));
      }
      scheduleStructureRefresh(queryClient, competitionId, ['hubStageShell'], {
        stageId: stage.stageId,
      });
      scheduleQueryRefresh(
        queryClient,
        queryKeys.matches.byStage(stage.stageId),
      );
      scheduleQueryRefresh(
        queryClient,
        queryKeys.competitions.matchHub(competitionId),
      );
    },
  });

  const dematerializeMutation = useMutation({
    mutationFn: () => dematerializePhase(stage.stageId),
    onSuccess: (result) => {
      // Removed matches leave the strip. Toast only when nothing was removed.
      if (result.removedMatchCount === 0) {
        notify.success(t('fiche.dematerialize.successNoOp'));
      }
      setDematerializeConfirmOpen(false);
      scheduleStructureRefresh(queryClient, competitionId, ['hubStageShell'], {
        stageId: stage.stageId,
      });
      scheduleQueryRefresh(
        queryClient,
        queryKeys.matches.byStage(stage.stageId),
      );
      scheduleQueryRefresh(
        queryClient,
        queryKeys.competitions.matchHub(competitionId),
      );
    },
  });

  useClearMutationsOnOpen(dematerializeConfirmOpen, dematerializeMutation);
  useClearMutationsOnOpen(materializeConfirmOpen, materializeMutation);

  const visibleSections: StripSectionKind[] =
    layoutVariant === 'composition'
      ? [
          ...(showPlaces ? (['places'] as const) : []),
          ...(showDraw ? (['draw'] as const) : []),
        ]
      : shouldShowMatchsSection(stage)
        ? (['matches'] as const)
        : [];

  if (visibleSections.length === 0) {
    return null;
  }

  const compositionStack = layoutVariant === 'composition';
  const stripSectionTitlePresentation = compositionStack ? 'subtitle' : 'chip';
  const placesTitlePresentation = compositionStack ? 'hidden' : 'chip';
  const drawTitlePresentation =
    compositionStack && compositionDrawColumnHead
      ? 'hidden'
      : compositionStack
        ? 'subtitle'
        : stripSectionTitlePresentation;

  const sectionIndex = (kind: StripSectionKind) =>
    visibleSections.indexOf(kind) + 1;

  const placesColumn =
    showPlaces && placement ? (
      <PlacesColumn
        index={sectionIndex('places')}
        titleChipRefreshing={structureHubBackgroundRefresh}
        titlePresentation={placesTitlePresentation}
        structureHubBackgroundRefresh={structureHubBackgroundRefresh}
        {...placement}
      />
    ) : null;

  const drawColumn =
    showDraw && placement ? (
      <DrawColumn
        index={sectionIndex('draw')}
        titleChipRefreshing={structureHubBackgroundRefresh}
        titlePresentation={drawTitlePresentation}
        compositionLayout={compositionStack}
        structureHubBackgroundRefresh={structureHubBackgroundRefresh}
        {...placement}
        formatKind={stage.formatKind}
        drawApplied={drawApplied}
      />
    ) : null;

  const asideMatchsLayout = layoutVariant === 'aside-matchs';

  const matchesColumn = (
    <MatchesColumn
      index={sectionIndex('matches')}
      titleChipRefreshing={structureHubBackgroundRefresh}
      competitionId={competitionId}
      competitionStatus={competitionStatus}
      stage={stage}
      structureStages={structureStages}
      presentation={presentation}
      materializeMutation={materializeMutation}
      dematerializeMutation={dematerializeMutation}
      dematerializeConfirmOpen={dematerializeConfirmOpen}
      setDematerializeConfirmOpen={setDematerializeConfirmOpen}
      materializeConfirmOpen={materializeConfirmOpen}
      setMaterializeConfirmOpen={setMaterializeConfirmOpen}
      onOpenSwissPreview={openSwissPreview}
      omitLifecycle={asideMatchsLayout || omitLifecycle}
      hideSectionHead={asideMatchsLayout}
      placement={placement}
    />
  );

  const stripSections =
    layoutVariant === 'aside-matchs'
      ? [withStripChildKey(matchesColumn, 'matches')]
      : compositionStack
        ? joinCompositionPlaceAssignmentSections(placesColumn, drawColumn, {
            showPlaces,
            showDraw,
          })
        : [];

  return (
    <>
      {structureHubBackgroundRefresh ? (
        <span className="ds-visually-hidden" role="status">
          {t('fiche.operational.syncing')}
        </span>
      ) : null}
      <div
        className="structure-operational-strip"
        data-structure-phase-operational=""
        data-layout-variant={layoutVariant}
        data-places-strip-layout={
          compositionStack ? placesStripLayout : undefined
        }
        data-section-count={visibleSections.length}
        aria-busy={structureHubBackgroundRefresh || undefined}
        style={
          compositionStack
            ? undefined
            : {
                gridTemplateColumns: operationalStripGridColumns(
                  visibleSections.length,
                ),
              }
        }
      >
        {stripSections}
      </div>
      {materialize &&
      shouldConfirmCupMaterializeWithIncompleteEntryRound(materialize) ? (
        <ConfirmDialog
          open={materializeConfirmOpen}
          title={t('fiche.materialize.confirmIncompleteEntryRound.title')}
          message={t('fiche.materialize.confirmIncompleteEntryRound.message')}
          confirmLabel={t(
            'fiche.materialize.confirmIncompleteEntryRound.confirm',
          )}
          cancelLabel={tCommon('cancel')}
          closeLabel={tCommon('close')}
          confirmPending={materializeMutation.isPending}
          confirmPendingLabel={t('fiche.materialize.submitting')}
          footerStatus={
            materializeMutation.isError ? (
              <MutationError
                error={materializeMutation.error}
                structureStages={structureStages}
              />
            ) : null
          }
          onConfirm={() => materializeMutation.mutate(undefined)}
          onCancel={() => {
            if (!materializeMutation.isPending) {
              setMaterializeConfirmOpen(false);
            }
          }}
        />
      ) : null}
      {showDematerializeDialog ? (
        <ConfirmDialog
          open={dematerializeConfirmOpen}
          title={
            dematerializeScope === 'LastSwissRound'
              ? tActions('DematerializeLastSwissRound')
              : tActions('DematerializePhase')
          }
          message={
            dematerializeScope === 'LastSwissRound'
              ? `${t('fiche.dematerialize.hintLastSwissRound')} ${t('fiche.dematerialize.scheduleClearedWarning')}`
              : t('fiche.dematerialize.hintFullPhase')
          }
          confirmLabel={
            dematerializeScope === 'LastSwissRound'
              ? tActions('DematerializeLastSwissRound')
              : tActions('DematerializePhase')
          }
          cancelLabel={tCommon('cancel')}
          closeLabel={tCommon('close')}
          danger
          confirmPending={dematerializeMutation.isPending}
          confirmPendingLabel={t('fiche.dematerialize.submitting')}
          footerStatus={
            dematerializeMutation.isError ? (
              <MutationError
                error={dematerializeMutation.error}
                structureStages={structureStages}
              />
            ) : null
          }
          onConfirm={() => dematerializeMutation.mutate()}
          onCancel={() => {
            if (!dematerializeMutation.isPending) {
              setDematerializeConfirmOpen(false);
            }
          }}
        />
      ) : null}
      {swissPreviewOpen ? (
        <SwissNextRoundPreviewDialog
          open
          competitionId={competitionId}
          stageId={stage.stageId}
          onClose={closeSwissPreview}
          returnFocusRef={swissPreviewReturnRef}
        />
      ) : null}
    </>
  );
}

function PlacesColumn(
  props: StructurePlacementOperationalSectionProps & {
    index: number;
    titleChipRefreshing?: boolean;
    titlePresentation?: 'chip' | 'subtitle' | 'hidden';
    structureHubBackgroundRefresh?: boolean;
  },
) {
  const { t } = useTranslation('structure');
  const capacity = props.placesN;
  const unknownCapacity = capacity == null || capacity <= 0;
  const drawRulesEngaged = props.showDrawCta;
  const drawLaunchable = props.drawLaunchable ?? false;
  const drawLaunchSignal =
    drawRulesEngaged &&
    props.occupiedPlacesCount === 0 &&
    (drawLaunchable || props.drawExecutionBadge === 'ToLaunch');
  const occupancyTone =
    !unknownCapacity && capacity != null && props.occupiedPlacesCount != null
      ? resolvePlaceOccupancyTone(props.occupiedPlacesCount, capacity, {
          drawRulesEngaged,
          drawLaunchable,
          drawLaunchSignal,
        })
      : 'neutral';

  const ratioLabel = t('fiche.operational.placement.ratioLabel', {
    count: props.occupiedPlacesCount ?? 0,
  });

  const placeMeter = resolvePlaceOccupancyMeterCopy({
    t,
    occupancyReady: props.occupancyReady,
    unknownCapacity,
    capacity,
    occupiedPlacesCount: props.occupiedPlacesCount,
    slotFeedMissingActive: props.slotFeedMissingActive ?? false,
    drawRulesEngaged,
    drawLaunchable,
    drawExecutionBadge: props.drawExecutionBadge,
    stageStatus: props.stageStatus,
    slotFeedPresentationContext: props.slotFeedPresentationContext,
  });

  const softenPlacePoolTone =
    !drawLaunchSignal &&
    placeMeter.kind !== 'danger' &&
    (isDraftLikeStageStatus(props.stageStatus) ||
      isSuspendedStageStatus(props.stageStatus) ||
      isCompletedStageStatus(props.stageStatus));
  const occupancyToneForPool = drawLaunchSignal
    ? 'brand'
    : softenPlacePoolTone
      ? operationalStripPoolTone(
          placeMeter.kind,
          placeMeter.kind === 'attention' ? 'attention' : 'neutral',
        )
      : operationalStripPoolTone(placeMeter.kind, occupancyTone);

  const placesPoolTone = drawLaunchSignal
    ? 'brand'
    : operationalStripPoolTone(placeMeter.kind, occupancyToneForPool);

  const placementRatioTone = drawLaunchSignal
    ? 'brand'
    : drawPoolToneToRatioGaugeTone(placesPoolTone);

  const placesInitialLoading = !props.occupancyReady;
  const placesUpdatingLabel = t(
    'fiche.operational.placement.stateMessage.loading',
  );
  const showOccupancyRatio =
    !unknownCapacity &&
    props.occupancyReady &&
    props.occupiedPlacesCount != null;

  return (
    <StripSection
      index={props.index}
      title={t('fiche.operational.cluster.places')}
      titlePresentation={props.titlePresentation}
      titleChipRefreshing={props.titleChipRefreshing}
    >
      <SectionUpdatingBody
        updating={
          placesInitialLoading &&
          !(props.structureHubBackgroundRefresh && props.occupancyReady)
        }
        label={placesUpdatingLabel}
      >
        <>
          {props.placesDiagnostics ? (
            <div className="structure-operational-strip__message-stack">
              {props.placesDiagnostics}
            </div>
          ) : null}
          <RatioMessageGauge
            size="default"
            current={showOccupancyRatio ? props.occupiedPlacesCount : null}
            capacity={showOccupancyRatio ? capacity : null}
            ratioCaption={ratioLabel}
            message={placeMeter.text}
            messageKind={placeMeter.kind}
            ratioTone={placementRatioTone}
            ariaLabel={t('fiche.operational.placement.meterAria')}
            loading={placesInitialLoading && !unknownCapacity}
            loadingMessage={placesUpdatingLabel}
            className="structure-operational-strip__ratio-gauge"
          />
          {props.canManualPlace ? (
            <div className="structure-operational-strip__section-actions">
              {props.manualPlacementMenuItems &&
              props.onManualPlacementTargetSelect ? (
                <DropDownButton
                  size="sm"
                  variant="secondary"
                  label={t('fiche.manualPlacementCta')}
                  aria-label={t('fiche.manualPlacementCta')}
                  leadingIcon={<PersonIcon size="sm" />}
                  items={[...props.manualPlacementMenuItems]}
                  onSelect={props.onManualPlacementTargetSelect}
                  open={props.manualPlacementMenuOpen}
                  onOpenChange={props.onManualPlacementMenuOpenChange}
                  emptyLabel={t('fiche.manualPlacementMenuEmpty')}
                />
              ) : (
                <button
                  type="button"
                  className={secondaryBtn}
                  onClick={props.onManualPlace}
                >
                  <PersonIcon size="sm" />
                  {t('fiche.manualPlacementCta')}
                </button>
              )}
            </div>
          ) : null}
        </>
      </SectionUpdatingBody>
    </StripSection>
  );
}

function DrawColumn(
  props: StructurePlacementOperationalSectionProps & {
    index: number;
    drawApplied: boolean;
    titleChipRefreshing?: boolean;
    titlePresentation?: 'chip' | 'subtitle' | 'hidden';
    /** Composition band: resolved pool meter lives on Qualifiés. */
    compositionLayout?: boolean;
    structureHubBackgroundRefresh?: boolean;
    formatKind?: StructureStageHubSummary['formatKind'];
  },
) {
  const compactIcon =
    'ds-btn ds-btn--ghost ds-icon-button ds-icon-button--compact';
  const compactDangerIcon =
    'ds-btn ds-btn--destructive ds-icon-button ds-icon-button--compact';

  const { t } = useTranslation('structure');
  const { t: tDraw } = useTranslation('draw');

  const capacity = props.placesN;
  const unknownCapacity = capacity == null || capacity <= 0;
  const poolTone =
    !unknownCapacity && capacity != null
      ? resolveResolvedPoolTone(props.poolFilled, capacity)
      : 'neutral';

  const showActivate = props.showActivateDrawCta;
  const drawEngaged = props.showDrawCta;
  const deactivateBlocked =
    props.hasNonCancelledDraw || props.deactivateDrawPending;

  const toolbar =
    drawEngaged && props.canEditDraw ? (
      <>
        <Tooltip content={t('fiche.drawParamsAction')}>
          <button
            type="button"
            className={compactIcon}
            aria-label={t('fiche.drawParamsAction')}
            onClick={props.onEditDrawParams}
          >
            <SettingsNavIcon size="sm" />
          </button>
        </Tooltip>
        <Tooltip
          content={
            props.hasNonCancelledDraw
              ? t('regulation.deactivateDrawBlockedHint')
              : t('fiche.deactivateDraw')
          }
        >
          <span className="structure-operational-tile__action-wrap">
            <button
              type="button"
              className={compactDangerIcon}
              disabled={deactivateBlocked}
              aria-label={t('fiche.deactivateDraw')}
              onClick={props.onDeactivateDraw}
            >
              {props.deactivateDrawPending ? (
                <span
                  className="ds-spinner ds-spinner--sm"
                  aria-hidden="true"
                />
              ) : (
                <TrashIcon size="sm" />
              )}
            </button>
          </span>
        </Tooltip>
      </>
    ) : null;

  const drawBlockedNote =
    props.showCreateBlockedCaption && props.createBlockedShort ? (
      <StripOperationalMessage kind="attention">
        {props.createBlockedShort}
        {(props.createBlockedNamedLines ?? []).map((line, index) => (
          <span key={index} className="ds-body">
            <br />
            {line}
          </span>
        ))}
        {props.createBlockedReason === 'belowMinimumTeams' ? (
          <>
            {' '}
            <Link
              className="ds-text-link"
              to={`/competitions/${props.competitionId}/teams`}
            >
              {t('fiche.drawWorkflow.createBlocked.echoTeams')}
            </Link>
          </>
        ) : null}
      </StripOperationalMessage>
    ) : null;

  const drawInitialLoading =
    props.showDrawCta && props.drawOperationalReady === false;
  const drawUpdatingLabel = t('fiche.operational.draw.loading');

  const compositionDrawDeactivate = (
    <Tooltip
      content={
        props.hasNonCancelledDraw
          ? t('regulation.deactivateDrawBlockedHint')
          : t('fiche.deactivateDraw')
      }
    >
      <span className="structure-operational-tile__action-wrap">
        <button
          type="button"
          className={[
            compactDangerIcon,
            props.compositionLayout
              ? 'structure-operational-strip__composition-draw-deactivate'
              : null,
          ]
            .filter(Boolean)
            .join(' ')}
          disabled={deactivateBlocked}
          aria-label={t('fiche.deactivateDraw')}
          onClick={props.onDeactivateDraw}
        >
          {props.deactivateDrawPending ? (
            <span className="ds-spinner ds-spinner--sm" aria-hidden="true" />
          ) : (
            <TrashIcon size="sm" />
          )}
        </button>
      </span>
    </Tooltip>
  );

  const compositionLaunchButton = (
    label: string,
    onClick: () => void,
    options?: {
      disabled?: boolean;
      disabledTitle?: string;
      variant?: 'primary' | 'secondary';
      viewDrawWorkflow?: boolean;
    },
  ) => {
    const btnClass =
      options?.variant === 'secondary' ? secondaryBtn : primaryBtn;
    const disabled = options?.disabled ?? false;
    const disabledTitle = options?.disabledTitle;
    const viewDrawAttrs = options?.viewDrawWorkflow
      ? { 'data-action': 'view-draw-workflow' as const }
      : {};
    return disabled ? (
      <Tooltip content={disabledTitle ?? label}>
        <span className="structure-operational-tile__action-wrap structure-operational-strip__composition-draw-cta-wrap">
          <button
            type="button"
            className={btnClass}
            disabled
            {...viewDrawAttrs}
          >
            <DrawPendingIcon size="sm" />
            {label}
          </button>
        </span>
      </Tooltip>
    ) : (
      <button
        type="button"
        className={btnClass}
        onClick={onClick}
        {...viewDrawAttrs}
      >
        <DrawPendingIcon size="sm" />
        {label}
      </button>
    );
  };

  let body: ReactNode;

  const readOnlyCompletedFinal = props.stageStatus === 'Completed';
  const compositionExploitation =
    props.compositionLayout &&
    !shouldShowCompositionPrepActions(props.compositionTileMode ?? 'prep');

  const showDrawReadinessChecklist =
    props.compositionLayout &&
    shouldShowCompositionPrepActions(props.compositionTileMode ?? 'prep') &&
    drawEngaged &&
    !props.drawApplied &&
    (props.stageStatus === 'Ready' || props.canEditDraw) &&
    props.drawReadinessChecklist != null &&
    props.drawReadinessChecklist.length > 0;

  const drawReadinessList = showDrawReadinessChecklist ? (
    <StructureDrawReadinessChecklist items={props.drawReadinessChecklist!} />
  ) : null;

  if (compositionExploitation && drawEngaged) {
    body = (
      <div className="structure-operational-strip__composition-draw">
        {props.staleDrawResolutionPanel}
        {!props.staleDrawResolutionPanel && props.drawApplied ? (
          <StripOperationalMessage kind="success">
            {t('fiche.operational.draw.appliedMessage')}
          </StripOperationalMessage>
        ) : null}
        {compositionLaunchButton(
          t('fiche.viewDrawWorkflow'),
          props.onOpenDrawWorkflow,
          { variant: 'secondary', viewDrawWorkflow: true },
        )}
      </div>
    );
  } else if (readOnlyCompletedFinal && drawEngaged) {
    if (props.drawApplied) {
      body = props.compositionLayout ? (
        <div className="structure-operational-strip__composition-draw">
          <StripOperationalMessage kind="success">
            {t('fiche.operational.draw.appliedMessage')}
          </StripOperationalMessage>
          {compositionLaunchButton(
            t('fiche.viewDrawWorkflow'),
            props.onOpenDrawWorkflow,
            { variant: 'secondary', viewDrawWorkflow: true },
          )}
        </div>
      ) : (
        <StripDrawAppliedPanel
          message={t('fiche.operational.draw.appliedMessage')}
          action={
            <button
              type="button"
              className={secondaryBtn}
              data-action="view-draw-workflow"
              onClick={props.onOpenDrawWorkflow}
            >
              <ViewIcon size="sm" />
              {t('fiche.viewDrawWorkflow')}
            </button>
          }
        />
      );
    } else {
      body = (
        <StripOperationalMessage kind="info">
          {t('fiche.operational.draw.unavailable')}
        </StripOperationalMessage>
      );
    }
  } else if (props.compositionLayout && showActivate) {
    body = (
      <div className="structure-operational-strip__composition-draw">
        {compositionLaunchButton(t('fiche.activateDraw'), props.onActivateDraw)}
      </div>
    );
  } else if (props.compositionLayout && drawEngaged) {
    const launchLabel = props.drawApplied
      ? t('fiche.viewDrawWorkflow')
      : t('fiche.performDraw');
    const drawSetupEditable = props.canEditDraw && !props.drawApplied;
    const showNamedGroupsNote =
      props.formatKind === 'Groups' &&
      (props.createBlockedNamedLines?.length ?? 0) > 0;
    body = (
      <div className="structure-operational-strip__composition-draw">
        {(!showDrawReadinessChecklist || showNamedGroupsNote) &&
        drawBlockedNote ? (
          <div className="structure-operational-strip__message-stack">
            {drawBlockedNote}
          </div>
        ) : null}
        {props.staleDrawResolutionPanel}
        {!props.staleDrawResolutionPanel && props.drawApplied ? (
          <StripOperationalMessage kind="success">
            {t('fiche.operational.draw.appliedMessage')}
          </StripOperationalMessage>
        ) : null}
        <div className="structure-operational-strip__composition-draw-stack">
          {props.showDrawCta
            ? compositionLaunchButton(launchLabel, props.onOpenDrawWorkflow, {
                disabled: props.blockPerformDrawCta,
                disabledTitle: props.createBlockedShort ?? launchLabel,
                variant: props.drawApplied ? 'secondary' : 'primary',
                viewDrawWorkflow: props.drawApplied,
              })
            : null}
          {drawSetupEditable ? (
            <div className="structure-operational-strip__composition-draw-toolbar">
              <button
                type="button"
                className={`${secondaryBtn} structure-operational-strip__composition-draw-params`}
                onClick={props.onEditDrawParams}
              >
                <SettingsNavIcon size="sm" />
                {t('fiche.drawParamsAction')}
              </button>
              {compositionDrawDeactivate}
            </div>
          ) : null}
          {props.showReleaseCta ? (
            <button
              type="button"
              className={secondaryBtn}
              disabled={props.releasePending || props.releaseDisabled}
              title={props.releaseDisabledReason ?? undefined}
              onClick={props.onReleasePlacements}
            >
              {props.releasePending ? (
                <PendingLabel>{tDraw('releasingPlacements')}</PendingLabel>
              ) : (
                <>
                  <UnlockIcon size="sm" />
                  {props.releaseButtonLabel}
                </>
              )}
            </button>
          ) : null}
        </div>
        {drawReadinessList}
      </div>
    );
  } else if (showActivate) {
    body = (
      <div className="structure-operational-strip__empty">
        <EmptyState
          variant="idle"
          action={
            <button
              type="button"
              className={primaryBtn}
              onClick={props.onActivateDraw}
            >
              <DrawPendingIcon size="sm" />
              {t('fiche.activateDraw')}
            </button>
          }
        >
          {t('fiche.operational.draw.activateHint')}
        </EmptyState>
      </div>
    );
  } else if (drawEngaged && props.drawApplied) {
    body = (
      <>
        {props.staleDrawResolutionPanel}
        <StripDrawAppliedPanel
          message={t('fiche.operational.draw.appliedMessage')}
          action={
            <button
              type="button"
              className={secondaryBtn}
              data-action="view-draw-workflow"
              onClick={props.onOpenDrawWorkflow}
            >
              <ViewIcon size="sm" />
              {t('fiche.viewDrawWorkflow')}
            </button>
          }
        />
      </>
    );
  } else if (drawEngaged) {
    const drawLabel = props.activeDraw
      ? t('fiche.openDrawWorkflow')
      : t('fiche.performDraw');
    const poolMeter = resolveDrawPoolMeterCopy({
      t,
      filled: props.poolFilled,
      capacity,
      unknownCapacity,
    });
    const showDrawPoolGauge =
      props.showResolvedPoolGauge &&
      !unknownCapacity &&
      !props.compositionLayout;

    body = (
      <>
        {showDrawPoolGauge ? (
          <MetricRow
            aside={
              <RatioAside
                current={props.poolFilled}
                capacity={capacity}
                label={t('fiche.drawCtaTeamsCaption')}
                poolTone={poolTone}
              />
            }
            meter={
              <>
                {drawBlockedNote ? (
                  <div className="structure-operational-strip__message-stack">
                    {drawBlockedNote}
                  </div>
                ) : null}
                <MetricGaugeBlock
                  message={poolMeter.text}
                  messageKind={poolMeter.kind}
                  gauge={
                    <StructureOperationalRatioGauge
                      current={props.poolFilled}
                      capacity={capacity}
                      caption={t('fiche.drawCtaTeamsCaption')}
                      ariaLabel={t('fiche.operational.placement.poolMeterAria')}
                      poolTone={poolTone}
                      layout="trackOnly"
                    />
                  }
                />
              </>
            }
          />
        ) : (
          <>
            {drawBlockedNote ? (
              <div className="structure-operational-strip__message-stack">
                {drawBlockedNote}
              </div>
            ) : null}
            {!props.compositionLayout ? (
              <StripOperationalMessage kind={poolMeter.kind}>
                {poolMeter.text}
              </StripOperationalMessage>
            ) : null}
          </>
        )}
        <div className="structure-operational-strip__section-actions">
          {props.showDrawCta ? (
            props.blockPerformDrawCta ? (
              <Tooltip content={props.createBlockedShort ?? drawLabel}>
                <span className="structure-operational-tile__action-wrap">
                  <button type="button" className={primaryBtn} disabled>
                    <DrawPendingIcon size="sm" />
                    {drawLabel}
                  </button>
                </span>
              </Tooltip>
            ) : (
              <button
                type="button"
                className={primaryBtn}
                onClick={
                  props.activeDraw
                    ? props.onOpenDrawWorkflow
                    : props.onOpenDrawWorkflow
                }
              >
                <DrawPendingIcon size="sm" />
                {drawLabel}
              </button>
            )
          ) : null}
          {props.showReleaseCta ? (
            <button
              type="button"
              className={secondaryBtn}
              disabled={props.releasePending || props.releaseDisabled}
              title={props.releaseDisabledReason ?? undefined}
              onClick={props.onReleasePlacements}
            >
              {props.releasePending ? (
                <PendingLabel>{tDraw('releasingPlacements')}</PendingLabel>
              ) : (
                <>
                  <UnlockIcon size="sm" />
                  {props.releaseButtonLabel}
                </>
              )}
            </button>
          ) : null}
        </div>
      </>
    );
  } else {
    body = (
      <StripOperationalMessage kind="info">
        {t('fiche.operational.draw.unavailable')}
      </StripOperationalMessage>
    );
  }

  return (
    <StripSection
      index={props.index}
      title={t('fiche.operational.cluster.draw')}
      titlePresentation={props.titlePresentation}
      titleIcon={
        props.titlePresentation === 'subtitle' ? (
          <DrawPendingIcon size="sm" />
        ) : undefined
      }
      titleChipRefreshing={props.titleChipRefreshing}
      toolbar={props.compositionLayout ? null : toolbar}
    >
      <SectionUpdatingBody
        updating={
          drawInitialLoading &&
          !(
            props.structureHubBackgroundRefresh &&
            props.drawOperationalReady === true
          )
        }
        label={drawUpdatingLabel}
      >
        {body}
      </SectionUpdatingBody>
    </StripSection>
  );
}

function renderMatchProductionPrerequisiteGauge(
  t: TFunction<'structure'>,
  gauge: StructureMatchProductionGauge,
  compositionMode: CompositionTileMode,
  asideMatchsTile: boolean,
): ReactNode {
  switch (gauge.messageCode) {
    case 'PrerequisiteComposition':
    case 'PrerequisiteInboundFeed':
      return (
        <CompositionInboundResolvedGauge
          resolved={gauge.current}
          total={gauge.capacity}
          mode={compositionMode}
          className={
            asideMatchsTile
              ? 'structure-phase-match-tile__roster-resolution-gauge'
              : undefined
          }
        />
      );
    case 'PrerequisiteCupEntryRound':
      return (
        <CupEntryRoundPlacementGauge
          filled={gauge.current}
          capacity={gauge.capacity}
          blocksPhaseStart={gauge.blocksPhaseStart === true}
          presentationKind={mapMessageKind(gauge.messageKind)}
        />
      );
    case 'PrerequisiteGroupsPlacement': {
      const messageKind = mapMessageKind(gauge.messageKind);
      const placementMeter = resolveGroupsPlacementMeterCopy({
        t,
        gaugeRatio: { filled: gauge.current, capacity: gauge.capacity },
        presentationKind: messageKind,
      });
      const poolTone = operationalStripPoolTone(
        placementMeter.kind,
        resolveDrawCtaPoolTone(gauge.current, gauge.capacity),
      );
      return (
        <RatioMessageGauge
          size="compact"
          current={gauge.current}
          capacity={gauge.capacity}
          messageKind={toRatioMessageGaugeKind(placementMeter.kind)}
          ratioTone={drawPoolToneToRatioGaugeTone(poolTone)}
          ratioCaption={t(
            'fiche.operational.production.groupsPlacementRatioCaption',
          )}
          message={placementMeter.text}
          ariaLabel={t('fiche.operational.production.meterAriaGroupsPlacement')}
        />
      );
    }
    default:
      return null;
  }
}

function MatchesColumn({
  index,
  titleChipRefreshing,
  competitionId,
  competitionStatus,
  stage,
  structureStages,
  presentation,
  materializeMutation,
  dematerializeMutation,
  dematerializeConfirmOpen: _dematerializeConfirmOpen,
  setDematerializeConfirmOpen,
  materializeConfirmOpen: _materializeConfirmOpen,
  setMaterializeConfirmOpen,
  onOpenSwissPreview,
  omitLifecycle = false,
  hideSectionHead = false,
  placement: _placement = null,
}: {
  index: number;
  titleChipRefreshing?: boolean;
  competitionId: string;
  competitionStatus: CompetitionStatus;
  stage: StructureStageHubSummary;
  structureStages: readonly StructureStageHubSummary[];
  presentation: MaterializePresentation | null;
  materializeMutation: MaterializeMutationResult;
  dematerializeMutation: DematerializeMutationResult;
  dematerializeConfirmOpen: boolean;
  setDematerializeConfirmOpen: (open: boolean) => void;
  materializeConfirmOpen: boolean;
  setMaterializeConfirmOpen: (open: boolean) => void;
  onOpenSwissPreview: (returnFocusRef: RefObject<HTMLElement | null>) => void;
  omitLifecycle?: boolean;
  hideSectionHead?: boolean;
  placement?: StructurePlacementOperationalSectionProps | null;
}) {
  const { t } = useTranslation('structure');
  const { t: tActions } = useTranslation('actions');
  const { t: tEnums } = useTranslation('enums');
  const swissGaugeLegendId = useId();

  const materialize = stage.materialize;
  const asideMatchsTile = hideSectionHead;
  const hubProduction = stage.matchProductionPresentation;
  const gaugeView = resolveMatchProductionGaugeView(stage);
  const gaugeRatio = gaugeView?.ratio ?? null;
  const productionGaugeMode = gaugeView?.mode ?? null;
  const productionPoolTone = resolveMatchProductionPoolTone(gaugeView);
  const showMaterializeCta = matchProductionMaterializeVisible(stage);
  const showDematerializeCta = matchProductionDematerializeVisible(stage);
  const asideStripContent = resolveAsideMatchsStripContent(stage, presentation);
  const showViewMatchesLink = asideStripContent.showViewMatchesLink;

  const showProduction = shouldShowProductionInMatchsSection(stage);

  const prerequisiteGauge = hubProduction?.prerequisiteGauge ?? null;
  const frozenPartial = hubProduction?.frozenPartial ?? null;

  const dematerializeScope = matchProductionDematerializeScope(stage);
  const dematerializeTitle =
    dematerializeScope === 'LastSwissRound'
      ? tActions('DematerializeLastSwissRound')
      : tActions('DematerializePhase');

  const matchMeter =
    hubProduction && gaugeView
      ? {
          text: resolveMatchProductionMeterText(
            t,
            hubProduction.primaryGauge,
            gaugeView.mode,
            stage,
          ),
          kind: gaugeView.messageKind,
        }
      : { text: '', kind: 'info' as StripOperationalMessageKind };

  const productionBusy =
    materializeMutation.isPending || dematerializeMutation.isPending;

  const ratioLabel =
    productionGaugeMode === 'determined'
      ? t('fiche.operational.production.determinedRatioLabel')
      : t('fiche.operational.production.ratioLabel', {
          count: gaugeRatio?.filled ?? 0,
        });

  const meterCaption =
    productionGaugeMode === 'determined'
      ? t('fiche.operational.production.meterCaptionDetermined')
      : t('fiche.operational.production.meterCaptionMatches');

  const toolbar = showViewMatchesLink ? (
    <TextLink to={`/stages/${stage.stageId}/matches`}>
      {t('fiche.materialize.viewPhaseMatches')}
    </TextLink>
  ) : null;

  const canShowMetric =
    showProduction && gaugeRatio != null && hubProduction != null;
  const frozenPartialPoolTone = frozenPartial
    ? resolveMatchProductionPoolTone({
        ratio: {
          filled: frozenPartial.current,
          capacity: frozenPartial.capacity,
        },
        messageKind: mapMessageKind(frozenPartial.messageKind),
        messageCode: frozenPartial.messageCode,
        mode: 'materialized',
      })
    : 'neutral';

  const materializeBtnClass = primaryBtn;
  const materializeNeedsConfirm =
    materialize != null &&
    shouldConfirmCupMaterializeWithIncompleteEntryRound(materialize);

  const materializeDisabledTitle = matchProductionMaterializeDisabledCaption(
    stage,
    t,
  );
  const dematerializeDisabledTitle =
    matchProductionDematerializeDisabledCaption(stage, t);

  const requestMaterialize = () => {
    if (materializeNeedsConfirm) {
      setMaterializeConfirmOpen(true);
      return;
    }

    materializeMutation.mutate(undefined);
  };

  const asideCompositionMode: CompositionTileMode =
    stage.status === 'Completed'
      ? 'historical'
      : stage.status === 'Draft'
        ? 'prep'
        : 'exploitation';

  const showAsideProductionBody = asideStripContent.showProductionBody;

  let productionGauge: ReactNode = null;

  const swissGuidanceOnly = asideStripContent.showSwissGuidanceOnly
    ? resolveSwissMatchsGuidance(stage)
    : null;

  const productionGaugePhrasingRoot: 'div' | 'span' =
    showProduction &&
    frozenPartial == null &&
    swissGuidanceOnly == null &&
    gaugeRatio != null &&
    cupMatchProductionShowsPerRoundBreakdown(stage)
      ? 'span'
      : 'div';

  if (showAsideProductionBody) {
    if (frozenPartial != null) {
      productionGauge = (
        <MetricRow
          aside={
            <RatioAside
              current={frozenPartial.current}
              capacity={frozenPartial.capacity}
              label={t('fiche.operational.production.ratioLabel', {
                count: frozenPartial.current,
              })}
              poolTone={frozenPartialPoolTone}
            />
          }
          meter={
            <MetricGaugeBlock
              message={resolveMatchProductionFrozenPartialText(
                t,
                frozenPartial.messageCode,
                frozenPartial.current,
                frozenPartial.capacity,
              )}
              messageKind={mapMessageKind(frozenPartial.messageKind)}
              gauge={
                <StructureOperationalRatioGauge
                  current={frozenPartial.current}
                  capacity={frozenPartial.capacity}
                  caption={t(
                    'fiche.operational.production.meterCaptionMatches',
                  )}
                  ariaLabel={t('fiche.operational.production.meterAria')}
                  poolTone={frozenPartialPoolTone}
                  layout="trackOnly"
                />
              }
            />
          }
        />
      );
    } else if (swissGuidanceOnly != null) {
      productionGauge = (
        <StripOperationalMessage kind="info">
          {formatSwissMatchProgressCaption(t, swissGuidanceOnly)}
        </StripOperationalMessage>
      );
    } else if (canShowMetric && gaugeRatio != null) {
      productionGauge = (
        <MetricRow
          as={productionGaugePhrasingRoot}
          aside={
            <RatioAside
              as={productionGaugePhrasingRoot}
              current={gaugeRatio.filled}
              capacity={gaugeRatio.capacity}
              label={ratioLabel}
              poolTone={productionPoolTone}
            />
          }
          meter={
            <MetricGaugeBlock
              phrasingRoot={productionGaugePhrasingRoot}
              message={matchMeter.text}
              messageKind={matchMeter.kind}
              gauge={
                <StructureOperationalRatioGauge
                  current={gaugeRatio.filled}
                  capacity={gaugeRatio.capacity}
                  caption={meterCaption}
                  ariaLabel={t('fiche.operational.production.meterAria')}
                  poolTone={productionPoolTone}
                  layout="trackOnly"
                  rootAs={productionGaugePhrasingRoot}
                />
              }
            />
          }
        />
      );
    } else if (
      showProduction &&
      materialize &&
      !asideMatchsTile &&
      gaugeRatio == null &&
      prerequisiteGauge == null
    ) {
      productionGauge = (
        <div className="structure-operational-strip__empty">
          <EmptyState
            variant="idle"
            icon={<EmptySelectionIcon size="lg" />}
            title={
              presentation === 'blocked'
                ? materializeDisabledCaption(materialize, t, stage)
                : t('fiche.operational.production.emptyStructuralTitle')
            }
          />
        </div>
      );
    }
  }

  const followUpMessage =
    hubProduction?.followUp != null ? (
      <div className="structure-operational-strip__production-follow-up">
        <StripOperationalMessage
          kind={mapMessageKind(hubProduction.followUp.messageKind)}
        >
          {resolveMatchProductionFollowUpText(
            t,
            hubProduction.followUp.messageCode,
          )}
        </StripOperationalMessage>
      </div>
    ) : null;

  const prerequisiteGaugeSection =
    prerequisiteGauge != null
      ? renderMatchProductionPrerequisiteGauge(
          t,
          prerequisiteGauge,
          asideCompositionMode,
          asideMatchsTile,
        )
      : null;

  const asideBlockedCompactMessage =
    asideMatchsTile &&
    showProduction &&
    hubProduction?.showPrimaryGauge !== false &&
    frozenPartial == null &&
    materialize &&
    gaugeRatio == null &&
    prerequisiteGauge == null ? (
      <StripOperationalMessage kind="attention">
        {presentation === 'blocked'
          ? materializeDisabledCaption(materialize, t, stage)
          : t('fiche.operational.production.emptyStructuralTitle')}
      </StripOperationalMessage>
    ) : null;

  const asideCompactProblemSlot =
    asideMatchsTile && asideBlockedCompactMessage ? (
      <div className="structure-operational-strip__aside-problem">
        {asideBlockedCompactMessage}
      </div>
    ) : null;

  const asidePrerequisiteSlot =
    asideMatchsTile && prerequisiteGaugeSection ? (
      <div className="structure-operational-strip__aside-problem">
        {prerequisiteGaugeSection}
      </div>
    ) : null;

  const stripPrerequisiteSlot =
    !asideMatchsTile && prerequisiteGaugeSection != null
      ? prerequisiteGaugeSection
      : null;

  const productionLeadingActions =
    asideStripContent.showProductionLeadingActions ? (
      <>
        {showMaterializeCta
          ? (() => {
              const cupMaterializeCopy =
                matchProductionCupMaterializeButtonCopy(stage, tActions, t);
              const accessibleName = matchProductionMaterializeActionLabel(
                stage,
                tActions,
                t,
              );
              const disabled =
                !matchProductionMaterializeEnabled(stage) ||
                materializeMutation.isPending;
              const materializeLabelContent = cupMaterializeCopy?.hint ? (
                <span className="structure-operational-strip__materialize-btn-copy">
                  <span className="structure-operational-strip__materialize-btn-label">
                    {cupMaterializeCopy.label}
                  </span>
                  <span className="structure-operational-strip__materialize-btn-hint">
                    {cupMaterializeCopy.hint}
                  </span>
                </span>
              ) : (
                (cupMaterializeCopy?.label ?? accessibleName)
              );
              const button = (
                <button
                  type="button"
                  className={materializeBtnClass}
                  disabled={disabled}
                  aria-label={accessibleName}
                  onClick={requestMaterialize}
                >
                  {materializeMutation.isPending ? (
                    <PendingLabel>{materializeLabelContent}</PendingLabel>
                  ) : (
                    <>
                      <CreateMatchesIcon size="sm" aria-hidden="true" />
                      {materializeLabelContent}
                    </>
                  )}
                </button>
              );
              const wrapClass =
                'structure-operational-tile__action-wrap structure-operational-strip__materialize-action-wrap';
              return disabled && materializeDisabledTitle ? (
                <Tooltip content={materializeDisabledTitle}>
                  <span className={wrapClass}>{button}</span>
                </Tooltip>
              ) : (
                <span className={wrapClass}>{button}</span>
              );
            })()
          : null}
        {showDematerializeCta
          ? (() => {
              const disabled =
                !matchProductionDematerializeEnabled(stage) ||
                dematerializeMutation.isPending;
              const swissGenerateInCluster =
                swissShowsGenerateButtonInCluster(stage);
              const iconOnly =
                showMaterializeCta ||
                (stage.formatKind === 'Swiss' &&
                  swissGenerateInCluster &&
                  showDematerializeCta);
              const button = (
                <button
                  type="button"
                  className={
                    iconOnly
                      ? 'ds-btn ds-btn--destructive ds-btn--sm structure-operational-strip__dematerialize-btn structure-operational-strip__dematerialize-btn--icon'
                      : 'ds-btn ds-btn--destructive ds-btn--sm structure-operational-strip__dematerialize-btn structure-operational-strip__dematerialize-btn--full'
                  }
                  disabled={disabled}
                  aria-label={dematerializeTitle}
                  onClick={() => setDematerializeConfirmOpen(true)}
                >
                  {dematerializeMutation.isPending ? (
                    <PendingLabel>{dematerializeTitle}</PendingLabel>
                  ) : iconOnly ? (
                    <TrashIcon size="sm" aria-hidden="true" />
                  ) : (
                    <>
                      <TrashIcon size="sm" aria-hidden="true" />
                      {dematerializeTitle}
                    </>
                  )}
                </button>
              );
              const tooltipContent =
                disabled && dematerializeDisabledTitle
                  ? dematerializeDisabledTitle
                  : iconOnly
                    ? dematerializeTitle
                    : dematerializeDisabledTitle;
              if (tooltipContent && (iconOnly || disabled)) {
                return (
                  <Tooltip content={tooltipContent}>
                    <span
                      className={
                        iconOnly
                          ? 'structure-operational-tile__action-wrap structure-operational-strip__dematerialize-icon-wrap'
                          : 'structure-operational-tile__action-wrap structure-operational-strip__dematerialize-full-wrap'
                      }
                    >
                      {button}
                    </span>
                  </Tooltip>
                );
              }
              return button;
            })()
          : null}
      </>
    ) : null;

  const cupProductionFoldable =
    showProduction &&
    productionGauge != null &&
    frozenPartial == null &&
    swissGuidanceOnly == null &&
    gaugeRatio != null &&
    cupMatchProductionShowsPerRoundBreakdown(stage);

  const productionGaugeBlock = cupProductionFoldable ? (
    <CupMatchProductionFoldableSection stage={stage} gauge={productionGauge} />
  ) : (
    productionGauge
  );

  const entryMaterializedMatchesStartAlert =
    shouldShowCupEntryMaterializedMatchesStartAlert(stage) ? (
      <div className="structure-operational-strip__message-stack">
        <StripOperationalMessage kind="danger">
          {t(
            'fiche.operational.production.entryMaterializedMatchesIncompleteBeforeStart',
          )}
        </StripOperationalMessage>
      </div>
    ) : null;

  const productionErrors =
    showProduction &&
    (materializeMutation.isError || dematerializeMutation.isError) ? (
      <>
        {materializeMutation.isError ? (
          <MutationError
            error={materializeMutation.error}
            structureStages={structureStages}
          />
        ) : null}
        {dematerializeMutation.isError ? (
          <MutationError
            error={dematerializeMutation.error}
            structureStages={structureStages}
          />
        ) : null}
      </>
    ) : null;

  let matchesContent: ReactNode;

  if (stage.status === 'Draft') {
    matchesContent = omitLifecycle ? null : (
      <StructurePhaseDraftMatchsPrepare
        competitionId={competitionId}
        stage={stage}
        competitionStatus={competitionStatus}
      />
    );
  } else if (stage.status === 'Completed') {
    const progress = stage.lifecycle?.matchProgress;
    matchesContent =
      asideStripContent.showExploitationProgress && progress ? (
        <StructureMatchPhaseProgressGauge
          finished={progress.finished}
          total={progress.total}
          open={progress.open}
          cancelled={progress.cancelled}
          layout="finishedTotal"
          phaseStatus={stage.status}
        />
      ) : null;
  } else {
    const progress = resolveMatchExploitationProgress(stage);
    const swissGaugeBlockerCodes =
      stage.formatKind === 'Swiss' &&
      asideStripContent.showSwissNextRoundCluster &&
      stage.swissGenerateNextRound != null &&
      !stage.swissGenerateNextRound.ready
        ? swissGenerateDisplayedBlockers(stage)
        : [];
    const swissBlockersOnGauge = swissGaugeBlockerCodes.length > 0;
    const swissProgressCaption =
      stage.formatKind === 'Swiss' &&
      !swissServerBlockersDisplayedInMatchs(stage) &&
      !swissBlockersOnGauge
        ? resolveSwissMatchsGuidance(stage)
        : null;
    const swissGenerateInCluster = swissShowsGenerateButtonInCluster(stage);
    const swissReadyGenerateGuidance =
      swissReadyGenerateGuidanceBlockers(stage);
    const swissDualRow =
      stage.formatKind === 'Swiss' &&
      showDematerializeCta &&
      asideStripContent.showSwissNextRoundCluster &&
      swissGenerateInCluster;
    const swissNextRoundBlock =
      asideStripContent.showSwissNextRoundCluster && swissGenerateInCluster ? (
        <StructureSwissGenerateNextRoundBlock
          stage={stage}
          onOpenPreview={onOpenSwissPreview}
          dualRowEmbed={swissDualRow}
          disabledButtonDescribedBy={
            swissBlockersOnGauge ? swissGaugeLegendId : null
          }
        />
      ) : null;
    const swissReadyGenerateGuidanceBlock =
      swissReadyGenerateGuidance.length > 0 ? (
        <div className="structure-operational-strip__message-stack">
          {swissReadyGenerateGuidance.map((code) => (
            <StripOperationalMessage key={code} kind="info">
              {tEnums(`attentionSource.${code}`)}
            </StripOperationalMessage>
          ))}
        </div>
      ) : null;
    const exploitationGauge =
      asideStripContent.showExploitationProgress && progress ? (
        <StructureMatchPhaseProgressGauge
          finished={progress.finished}
          total={progress.total}
          open={progress.open}
          cancelled={progress.cancelled}
          layout="finishedTotal"
          phaseStatus={stage.status}
          swissProgressCaption={swissProgressCaption}
          exploitationEnumsLegend={
            swissBlockersOnGauge
              ? {
                  id: swissGaugeLegendId,
                  codes: swissGaugeBlockerCodes,
                }
              : undefined
          }
        />
      ) : null;

    if (asideMatchsTile) {
      matchesContent = (
        <>
          {productionGaugeBlock}
          {entryMaterializedMatchesStartAlert}
          {asideCompactProblemSlot}
          {productionErrors}
          {exploitationGauge}
          {swissReadyGenerateGuidanceBlock}
          {swissDualRow ? (
            <>
              <div className="structure-operational-strip__production-actions structure-operational-strip__production-actions--tile structure-operational-strip__production-actions--tile-dual">
                {swissNextRoundBlock}
                {productionLeadingActions}
              </div>
            </>
          ) : (
            <>
              {swissNextRoundBlock}
              {productionLeadingActions ? (
                <div
                  className={
                    showMaterializeCta && showDematerializeCta
                      ? 'structure-operational-strip__production-actions structure-operational-strip__production-actions--tile structure-operational-strip__production-actions--tile-dual'
                      : 'structure-operational-strip__production-actions structure-operational-strip__production-actions--tile'
                  }
                >
                  {productionLeadingActions}
                </div>
              ) : null}
            </>
          )}
          {asidePrerequisiteSlot}
          {followUpMessage}
        </>
      );
    } else {
      matchesContent = (
        <>
          {productionGaugeBlock}
          {entryMaterializedMatchesStartAlert}
          {followUpMessage}
          {productionErrors}
          {exploitationGauge}
          {swissReadyGenerateGuidanceBlock}
          {swissNextRoundBlock}
          {omitLifecycle && productionLeadingActions ? (
            <div className="structure-operational-strip__production-actions structure-operational-strip__production-actions--tile">
              {productionLeadingActions}
            </div>
          ) : null}
          {omitLifecycle ? null : (
            <StructurePhaseMatchsLifecycleBlock
              competitionId={competitionId}
              stage={stage}
              productionBusy={productionBusy}
              leadingActions={productionLeadingActions}
            />
          )}
          {stripPrerequisiteSlot}
        </>
      );
    }
  }

  const effectiveToolbar = hideSectionHead ? null : toolbar;

  return (
    <StripSection
      index={index}
      sectionId="operational-matchs"
      title={t('fiche.operational.cluster.matches')}
      titleChipRefreshing={titleChipRefreshing}
      titlePresentation={hideSectionHead ? 'hidden' : 'chip'}
      toolbar={effectiveToolbar}
    >
      {matchesContent}
    </StripSection>
  );
}
