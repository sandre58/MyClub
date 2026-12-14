import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
  type ReactElement,
} from 'react';
import { useTranslation } from 'react-i18next';
import type { TFunction } from 'i18next';
import {
  beginSwissManualDraw,
  cancelDraw,
  createConfigureGenerateSwissDraw,
  fetchStageOverview,
  isDrawGenerateFailedError,
  isStageDrawLaunchRefusalError,
  publishDraw,
  rerunSwissDrawGeneration,
} from '../../../api';
import { ApiError } from '../../../api/http';
import { Alert } from '../../../design-system/components/Alert';
import { ConfirmDialog } from '../../../design-system/components/ConfirmDialog';
import { Dialog } from '../../../design-system/components/Dialog';
import { WaitMark } from '../../../design-system/components/WaitMark';
import { Status } from '../../../design-system/components/Status';
import {
  CheckIcon,
  PersonIcon,
  RandomIcon,
  UndoIcon,
} from '../../../design-system/icons/contentIcons';
import { CloseIcon } from '../../../design-system/icons/shellIcons';
import { notify } from '../../../design-system/toastStore';
import { useClearMutationsOnOpen } from '../../../design-system/useClearMutationsOnOpen';
import { useOpenEdge } from '../../../design-system/useRenderSync';
import { queryKeys } from '../../../queryKeys';
import type {
  CompetitionStatus,
  StructureStageHubSummary,
} from '../../../types';
import {
  drawCreateLaunchBlockCopy,
  drawExecutionNumber,
  pickActiveDraw,
} from './drawUi';
import {
  drawActionsOf,
  isDrawActionAvailable,
  redoPresentation,
} from './drawActions';
import { scheduleStructureRefresh } from '../structureInvalidation';
import { DrawSlotConfrontationGrid } from './DrawSlotConfrontationGrid';
import {
  activeSwissDrawShowsGrid,
  enumerateSwissCaseKeys,
  projectSwissDrawToGrid,
} from './swissDrawUi';
import { SwissDrawCaseGrid } from './SwissDrawCaseGrid';
import { redoAppliedDraw } from './drawRedo';
import {
  DrawStatusBadge,
  EmptyState,
  MutationError,
  PendingLabel,
} from '../../../ui';
import { StructureSwissManualPlacementDialog } from './StructureSwissManualPlacementDialog';

export type StructureSwissDrawDialogProps = {
  open: boolean;
  onClose: () => void;
  competitionId: string;
  competitionStatus: CompetitionStatus;
  stage: StructureStageHubSummary;
  structureStages: readonly StructureStageHubSummary[];
  blockDetailRoster: readonly {
    entryId: string;
    displayName?: string | null;
  }[];
};

type ConfirmKind = 'abandon' | 'redo';

function formatSwissResolutionBanner(
  t: TFunction<'draw'>,
  origin: 'Random' | 'Manual',
  generatedAt: string,
): string {
  const date = new Date(generatedAt);
  const formatted = Number.isNaN(date.getTime())
    ? generatedAt
    : date.toLocaleString();
  return origin === 'Random'
    ? t('swissDraw.bannerRandom', { date: formatted })
    : t('swissDraw.bannerManual', { date: formatted });
}

export function StructureSwissDrawDialog({
  open,
  onClose,
  competitionId,
  stage,
  structureStages,
  blockDetailRoster: _blockDetailRoster,
}: StructureSwissDrawDialogProps): ReactElement {
  const { t } = useTranslation('structure');
  const { t: tDraw } = useTranslation('draw');
  const { t: tCommon } = useTranslation('common');
  const queryClient = useQueryClient();
  const stageId = stage.stageId;
  const footerRef = useRef<HTMLDivElement>(null);
  const entryCount = stage.compositionEntryCount ?? 0;

  const [confirm, setConfirm] = useState<ConfirmKind | null>(null);
  const [manualOpen, setManualOpen] = useState(false);
  const [manualCaseKey, setManualCaseKey] = useState<string | null>(null);
  const [randomForkNotice, setRandomForkNotice] = useState(false);

  const overviewQuery = useQuery({
    queryKey: queryKeys.stages.detail(stageId),
    queryFn: () => fetchStageOverview(stageId),
    enabled: open,
  });

  const drawList = overviewQuery.data?.draws ?? [];
  const drawListSignature = drawList
    .map((draw) => `${draw.id}\0${draw.status}\0${draw.kind}`)
    .join('\n');
  const activeDraw = useMemo(
    () => pickActiveDraw(drawList),
    // eslint-disable-next-line react-hooks/exhaustive-deps -- drawListSignature tracks draws payload
    [drawListSignature],
  );
  const swissDraws = useMemo(
    () => drawList.filter((draw) => draw.kind === 'Swiss'),
    // eslint-disable-next-line react-hooks/exhaustive-deps -- drawListSignature tracks draws payload
    [drawListSignature],
  );

  useOpenEdge(open, {
    onClose: () => {
      setConfirm(null);
      setManualOpen(false);
      setManualCaseKey(null);
      setRandomForkNotice(false);
    },
  });

  function refreshOverview() {
    scheduleStructureRefresh(queryClient, competitionId, ['stageOverview'], {
      stageId,
    });
  }

  function refreshHub() {
    scheduleStructureRefresh(queryClient, competitionId, ['hubStageShell'], {
      stageId,
    });
  }

  const showLaunch =
    !overviewQuery.isLoading && activeDraw == null && swissDraws.length === 0;
  const launchAllowed = stage.drawCreateLaunch?.allowed === true;
  const canLaunch = showLaunch && launchAllowed;
  const launchBlock =
    showLaunch && !launchAllowed
      ? drawCreateLaunchBlockCopy(stage.drawCreateLaunch?.blockReasonCode)
      : null;
  const createBlockedShort = launchBlock?.shortKey ? t(launchBlock.shortKey) : null;

  const gridLabels = useMemo(
    () => ({
      t: tDraw,
      unknownEntry: tCommon('unknownEntry'),
      emptyCase: tDraw('swissDraw.emptyCase'),
    }),
    [tDraw, tCommon],
  );

  const gridProjection = useMemo(() => {
    if (!activeSwissDrawShowsGrid(activeDraw)) {
      return { rows: [], unpaired: [] };
    }
    return projectSwissDrawToGrid(
      entryCount,
      activeDraw?.swissCasePlacements ?? [],
      gridLabels,
    );
  }, [activeDraw, entryCount, gridLabels]);

  const randomMutation = useMutation({
    mutationFn: () => createConfigureGenerateSwissDraw(stageId),
    onSuccess: () => {
      refreshOverview();
      notify.success(tDraw('toastCreated'));
    },
    onError: (error) => {
      refreshOverview();
      if (isDrawGenerateFailedError(error)) {
        notify.error(tDraw('toastGenerationFailed'));
        return;
      }
      if (!isStageDrawLaunchRefusalError(error)) {
        notify.error(tDraw('toastActionFailed'));
      }
    },
  });

  const manualBeginMutation = useMutation({
    mutationFn: () => beginSwissManualDraw(stageId),
    onSuccess: (result) => {
      refreshOverview();
      const firstCase = enumerateSwissCaseKeys(entryCount)[0] ?? null;
      setManualCaseKey(firstCase);
      setManualOpen(true);
      setRandomForkNotice(false);
      return result;
    },
    onError: (error) => {
      refreshOverview();
      if (isDrawGenerateFailedError(error)) {
        notify.error(tDraw('toastGenerationFailed'));
      }
    },
  });

  const publishMutation = useMutation({
    mutationFn: (drawId: string) => publishDraw(stageId, drawId),
    onSuccess: () => {
      refreshOverview();
      refreshHub();
      notify.success(tDraw('swissDraw.toastPublished'));
      onClose();
    },
    onError: (error) => {
      if (error instanceof ApiError && error.status === 409) {
        refreshOverview();
        refreshHub();
      }
    },
  });

  const cancelMutation = useMutation({
    mutationFn: (drawId: string) => cancelDraw(stageId, drawId),
    onSuccess: () => {
      setConfirm(null);
      refreshOverview();
      refreshHub();
      notify.success(tDraw('toastCancelled'));
    },
    onError: (error) => {
      if (error instanceof ApiError && error.status === 409) {
        refreshOverview();
        refreshHub();
      }
    },
  });

  const rerunMutation = useMutation({
    mutationFn: (drawId: string) => rerunSwissDrawGeneration(stageId, drawId),
    onSuccess: () => {
      refreshOverview();
      notify.success(tDraw('toastRerun'));
      setRandomForkNotice(false);
    },
    onError: (error) => {
      refreshOverview();
      if (isDrawGenerateFailedError(error)) {
        notify.error(tDraw('toastGenerationFailed'));
      }
    },
  });

  const redoMutation = useMutation({
    mutationFn: (drawId: string) => redoAppliedDraw(stageId, drawId),
    onSuccess: () => {
      setConfirm(null);
      refreshOverview();
      refreshHub();
      notify.success(tDraw('toastRerun'));
    },
    onError: (error) => {
      if (error instanceof ApiError && error.status === 409) {
        refreshOverview();
        refreshHub();
      }
    },
  });

  useClearMutationsOnOpen(open, randomMutation);
  useClearMutationsOnOpen(open, manualBeginMutation);
  useClearMutationsOnOpen(confirm === 'abandon', cancelMutation);
  useClearMutationsOnOpen(confirm === 'redo', redoMutation);

  const busy =
    randomMutation.isPending ||
    manualBeginMutation.isPending ||
    publishMutation.isPending ||
    cancelMutation.isPending ||
    rerunMutation.isPending ||
    redoMutation.isPending;

  const activeRedo =
    activeDraw != null
      ? redoPresentation(activeDraw)
      : { kind: 'hidden' as const };

  const canPublish =
    activeDraw != null &&
    activeDraw.status === 'Draft' &&
    activeDraw.resolutionState === 'Resolved';
  const canAbandon =
    activeDraw != null &&
    activeDraw.status === 'Draft' &&
    isDrawActionAvailable(drawActionsOf(activeDraw).cancel);
  const canRerunRandom =
    activeDraw != null &&
    activeDraw.status === 'Draft' &&
    activeDraw.swissResolution?.origin === 'Random';
  const canRedo = activeRedo.kind === 'available';
  const draftGridEditable =
    activeDraw?.status === 'Draft' &&
    activeDraw.resolutionState === 'Resolved' &&
    !busy;
  const readOnlyGrid =
    activeDraw?.status === 'Published' ||
    activeDraw?.status === 'Cancelled' ||
    !draftGridEditable;
  const showForkBanner =
    randomForkNotice &&
    activeDraw?.swissResolution?.origin === 'Random';

  const mutationError =
    (isStageDrawLaunchRefusalError(randomMutation.error)
      ? randomMutation.error
      : null) ??
    (isStageDrawLaunchRefusalError(manualBeginMutation.error)
      ? manualBeginMutation.error
      : null) ??
  publishMutation.error ??
    cancelMutation.error ??
    rerunMutation.error ??
    redoMutation.error;

  useLayoutEffect(() => {
    if (!open || overviewQuery.isLoading) {
      return;
    }
    footerRef.current
      ?.querySelector<HTMLElement>('button:not(:disabled)')
      ?.focus({ preventScroll: true });
  }, [open, overviewQuery.isLoading, activeDraw?.id, activeDraw?.status]);

  function openManualCase(caseKey: string) {
    if (activeDraw?.swissResolution?.origin === 'Random') {
      setRandomForkNotice(true);
    }
    setManualCaseKey(caseKey);
    setManualOpen(true);
  }

  const resolutionBanner =
    activeDraw?.swissResolution != null
      ? formatSwissResolutionBanner(
          tDraw,
          activeDraw.swissResolution.origin,
          activeDraw.swissResolution.generatedAt,
        )
      : null;

  return (
    <>
      <Dialog
        open={open}
        onClose={() => {
          if (!busy && !manualOpen) {
            onClose();
          }
        }}
        title={tDraw('swissDraw.title')}
        description={tDraw('swissDraw.lead')}
        size="lg"
        closeLabel={tCommon('close')}
        closeDisabled={busy || manualOpen}
        footerStatus={
          mutationError ? (
            <MutationError
              error={mutationError}
              structureStages={structureStages}
            />
          ) : null
        }
        footer={
          <div ref={footerRef} className="structure-draw-footer">
            {activeDraw != null && canAbandon ? (
              <button
                type="button"
                className="ds-btn ds-btn--secondary"
                disabled={busy}
                onClick={() => setConfirm('abandon')}
              >
                <CloseIcon size="sm" />
                {tDraw('abandon')}
              </button>
            ) : null}
            {activeDraw != null && canRerunRandom ? (
              <button
                type="button"
                className="ds-btn ds-btn--secondary"
                disabled={busy}
                onClick={() => rerunMutation.mutate(activeDraw.id)}
              >
                {rerunMutation.isPending ? (
                  <PendingLabel>{tDraw('swissDraw.redrawing')}</PendingLabel>
                ) : (
                  <>
                    <UndoIcon size="sm" />
                    {tDraw('swissDraw.redrawRandom')}
                  </>
                )}
              </button>
            ) : null}
            {canLaunch ? (
              <>
                <button
                  type="button"
                  className="ds-btn ds-btn--secondary"
                  disabled={busy || !canLaunch}
                  onClick={() => manualBeginMutation.mutate()}
                >
                  {manualBeginMutation.isPending ? (
                    <PendingLabel>{tDraw('swissDraw.startingManual')}</PendingLabel>
                  ) : (
                    <>
                      <PersonIcon size="sm" />
                      {tDraw('swissDraw.manualCta')}
                    </>
                  )}
                </button>
                <button
                  type="button"
                  className="ds-btn ds-btn--primary"
                  data-draw-run-trigger="launch"
                  disabled={busy || !canLaunch}
                  onClick={() => randomMutation.mutate()}
                >
                  {randomMutation.isPending ? (
                    <PendingLabel>{t('fiche.drawWorkflow.creating')}</PendingLabel>
                  ) : (
                    <>
                      <RandomIcon size="sm" />
                      {tDraw('swissDraw.randomCta')}
                    </>
                  )}
                </button>
              </>
            ) : null}
            {activeDraw != null && canPublish ? (
              <button
                type="button"
                className="ds-btn ds-btn--primary"
                disabled={busy}
                onClick={() => publishMutation.mutate(activeDraw.id)}
              >
                {publishMutation.isPending ? (
                  <PendingLabel>{tDraw('swissDraw.publishing')}</PendingLabel>
                ) : (
                  <>
                    <CheckIcon size="sm" />
                    {tDraw('swissDraw.publish')}
                  </>
                )}
              </button>
            ) : null}
            {activeDraw != null && canRedo ? (
              <button
                type="button"
                className="ds-btn ds-btn--secondary"
                disabled={busy}
                onClick={() => setConfirm('redo')}
              >
                <RandomIcon size="sm" />
                {tDraw('redo')}
              </button>
            ) : null}
          </div>
        }
      >
        <div className="structure-draw-dialog structure-swiss-draw-dialog ds-scroll-safe">
          {launchBlock && createBlockedShort ? (
            <Alert tone="warning" role="status">
              {createBlockedShort}
            </Alert>
          ) : null}

          {overviewQuery.isLoading ? (
            <WaitMark size="region">{t('fiche.drawWorkflow.loading')}</WaitMark>
          ) : null}

          {!overviewQuery.isLoading &&
          activeDraw == null &&
          swissDraws.length === 0 ? (
            <EmptyState
              variant="idle"
              icon={<RandomIcon size="lg" />}
              title={tDraw('swissDraw.emptyTitle')}
            >
              {tDraw('swissDraw.emptyBody')}
            </EmptyState>
          ) : null}

          {activeDraw != null ? (
            <>
              <div className="structure-draw-title">
                <h4 className="structure-draw-title__heading">
                  {tDraw('executionTitle', {
                    n: drawExecutionNumber(drawList, activeDraw.id),
                  })}
                </h4>
                <DrawStatusBadge status={activeDraw.status} density="compact" />
                {activeDraw.status === 'Published' &&
                activeDraw.isObsoleteForConsumption === true ? (
                  <Status density="compact" tone="attention">
                    {tDraw('obsolete')}
                  </Status>
                ) : null}
              </div>
              {resolutionBanner ? (
                <p className="structure-swiss-draw-banner ds-meta" role="status">
                  {resolutionBanner}
                </p>
              ) : null}
              {showForkBanner ? (
                <Alert tone="info" role="status">
                  {tDraw('swissDraw.manualForkBanner')}
                </Alert>
              ) : null}
              {activeDraw.isObsoleteForConsumption ? (
                <Alert tone="warning" role="status">
                  {tDraw('obsolete')}
                </Alert>
              ) : null}
              {activeSwissDrawShowsGrid(activeDraw) ? (
                !readOnlyGrid ? (
                  <SwissDrawCaseGrid
                    rows={gridProjection.rows}
                    unpaired={gridProjection.unpaired}
                    readOnly={false}
                    onCaseSelect={openManualCase}
                    ariaLabel={tDraw('swissDraw.gridAria')}
                  />
                ) : (
                  <DrawSlotConfrontationGrid
                    rows={gridProjection.rows}
                    unpaired={gridProjection.unpaired}
                    ariaLabel={tDraw('swissDraw.gridAria')}
                    rowVariant="teamsOnly"
                  />
                )
              ) : activeDraw.status === 'Draft' &&
                activeDraw.resolutionState !== 'Resolved' ? (
                <EmptyState
                  variant="idle"
                  icon={<PersonIcon size="lg" />}
                  title={tDraw('swissDraw.manualShellTitle')}
                >
                  {tDraw('swissDraw.manualShellBody')}
                </EmptyState>
              ) : null}
            </>
          ) : null}
        </div>
      </Dialog>

      <ConfirmDialog
        open={confirm === 'abandon'}
        title={tDraw('confirmAbandonTitle')}
        message={tDraw('confirmAbandon')}
        confirmLabel={tDraw('abandon')}
        cancelLabel={tCommon('cancel')}
        closeLabel={tCommon('close')}
        danger
        confirmPending={cancelMutation.isPending}
        onConfirm={() => {
          if (activeDraw) {
            cancelMutation.mutate(activeDraw.id);
          }
        }}
        onCancel={() => setConfirm(null)}
      />

      <ConfirmDialog
        open={confirm === 'redo'}
        title={tDraw('confirmRedoTitle')}
        message={tDraw('swissDraw.confirmRedo')}
        confirmLabel={tDraw('redo')}
        cancelLabel={tCommon('cancel')}
        closeLabel={tCommon('close')}
        confirmPending={redoMutation.isPending}
        onConfirm={() => {
          if (activeDraw) {
            redoMutation.mutate(activeDraw.id);
          }
        }}
        onCancel={() => setConfirm(null)}
      />

      {manualOpen && activeDraw && manualCaseKey ? (
        <StructureSwissManualPlacementDialog
          open
          onClose={() => {
            setManualOpen(false);
            setManualCaseKey(null);
            refreshOverview();
          }}
          competitionId={competitionId}
          stage={stage}
          entries={_blockDetailRoster.map((row) => ({
            entryId: row.entryId,
            displayName: row.displayName?.trim() || row.entryId,
            status: 'Active' as const,
          }))}
          draw={activeDraw}
          structureStages={structureStages}
          initialCaseKey={manualCaseKey}
          randomDraftForkWarning={activeDraw.swissResolution?.origin === 'Random'}
        />
      ) : null}
    </>
  );
}