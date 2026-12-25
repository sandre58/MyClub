import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useRef, useState, type RefObject } from 'react';
import { useTranslation } from 'react-i18next';
import {
  dematerializePhase,
  materializeCupFromOccupiedSlots,
  materializeMatches,
} from '../../../api';
import { ConfirmDialog } from '@myclub/design-system';
import { notify } from '@myclub/design-system';
import { useClearMutationsOnOpen } from '@myclub/design-system';
import { queryKeys } from '../../../queryKeys';
import type {
  CompetitionStatus,
  StructureStageHubSummary,
} from '../../../types';
import { MutationError } from '../../../ui';
import type { StructurePlacementOperationalSectionProps } from './structurePlacementOperationalProps';
import {
  shouldConfirmCupMaterializeWithIncompleteEntryRound,
  type MaterializePresentation,
} from './structureMaterializeCopy';
import {
  scheduleQueryRefresh,
  scheduleStructureRefresh,
} from '../structureInvalidation';
import { shouldShowMatchsSection } from '../matchs/structureMatchsSectionUi';
import {
  joinCompositionPlaceAssignmentSections,
  operationalStripGridColumns,
  withStripChildKey,
} from './structureOperationalStripLayout';
import {
  matchProductionDematerializeScope,
  matchProductionDematerializeVisible,
  matchProductionMaterializeCommandCode,
} from '../matchs/structureMatchProductionPresentation';
import { SwissNextRoundPreviewDialog } from '../matchs/SwissNextRoundPreviewDialog';
import type { PlacesStripLayout } from '../composition/compositionTilePresentation';
import { StructureStripPlacesColumn } from './StructureStripPlacesColumn';
import { StructureStripDrawColumn } from './StructureStripDrawColumn';
import { StructureStripMatchesColumn } from './StructureStripMatchesColumn';

type StripSectionKind = 'places' | 'draw' | 'matches';

export type StructureOperationalStripLayoutVariant =
  'composition' | 'aside-matchs';

export function StructurePhaseOperationalStrip({
  placement,
  showPlaces,
  showDraw,
  competitionId,
  stage,
  structureStages,
  presentation,
  structureHubBackgroundRefresh = false,
  drawApplied,
  layoutVariant = 'composition',
  placesStripLayout = 'full',
  compositionDrawColumnHead = false,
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
  /** Accepted from callers; the strip renders no lifecycle CTAs — fiche header owns lifecycle. */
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
  const drawTitlePresentation = compositionDrawColumnHead
    ? 'hidden'
    : 'subtitle';

  const sectionIndex = (kind: StripSectionKind) =>
    visibleSections.indexOf(kind) + 1;

  const placesColumn =
    showPlaces && placement ? (
      <StructureStripPlacesColumn
        index={sectionIndex('places')}
        structureHubBackgroundRefresh={structureHubBackgroundRefresh}
        {...placement}
      />
    ) : null;

  const drawColumn =
    showDraw && placement ? (
      <StructureStripDrawColumn
        index={sectionIndex('draw')}
        titleChipRefreshing={structureHubBackgroundRefresh}
        titlePresentation={drawTitlePresentation}
        structureHubBackgroundRefresh={structureHubBackgroundRefresh}
        {...placement}
        formatKind={stage.formatKind}
        drawApplied={drawApplied}
      />
    ) : null;

  const matchesColumn = (
    <StructureStripMatchesColumn
      index={sectionIndex('matches')}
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
      placement={placement}
    />
  );

  const stripSections = compositionStack
    ? joinCompositionPlaceAssignmentSections(placesColumn, drawColumn, {
        showPlaces,
        showDraw,
      })
    : [withStripChildKey(matchesColumn, 'matches')];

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
