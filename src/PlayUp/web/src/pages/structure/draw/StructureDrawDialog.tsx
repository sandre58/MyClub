import { useQuery } from '@tanstack/react-query';
import { useOpenEdge, useSyncWhen } from '@myclub/design-system';
import { useId, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import {
  fetchStageOverview,
  isStageDrawLaunchRefusalError,
} from '../../../api';
import { Alert } from '@myclub/design-system';
import { WaitMark } from '../../../playup-ui/components/WaitMark';
import { Status } from '@myclub/design-system';
import { Dialog } from '@myclub/design-system';
import { Tooltip } from '@myclub/design-system';
import {
  CheckIcon,
  RandomIcon,
  UndoIcon,
  UnlockIcon,
} from '../../../playup-ui/icons/contentIcons';
import { CloseIcon } from '../../../playup-ui/icons/shellIcons';
import { queryKeys } from '../../../queryKeys';
import type {
  CompetitionStatus,
  StageDraw,
  StageGroupOverview,
  StageSlot,
  StructureFormatKind,
  StructureStageHubSummary,
} from '../../../types';
import {
  drawExecutionNumber,
  getDrawUiProjection,
  pickActiveDraw,
  drawCreateLaunchBlockCopy,
  slotsHaveOccupants,
  resolveDrawHeroModel,
  sortDrawsNewestFirst,
} from '../../../model/structure/draw/drawUi';
import {
  drawCreateBlockDetailNameIndex,
  formatDrawCreateBlockDetailLines,
} from '../../../model/structure/draw/drawCreateBlockDetail';
import {
  drawActionsOf,
  formatReleaseDrawnTeamsLabel,
  isDrawActionAvailable,
  releaseBlockReason,
  redoPresentation,
  releaseFooterMode,
} from '../../../model/structure/draw/drawActions';
import { resolvePlacesN } from '../../../model/structure/composition/structurePlaces';
import { resolveGroupCapacities } from '../../../model/structure/composition/groupCapacities';
import { functionalProblemPresentation } from '../../../shell/functionalProblemPresentation';
import {
  DrawStatusBadge,
  EmptyState,
  MutationError,
  PendingLabel,
} from '../../../ui';
import { persistentStructureMutationSotHref } from '../../../persistentStructureMutationSot';
import { DrawExecutionView } from './DrawExecutionView';
import { DrawHeroFacts } from './DrawHeroFacts';
import { drawGroupSeatCapacity } from '../../../model/structure/draw/drawGroupStages';
import { StructureDrawPreviousRuns } from './StructureDrawPreviousRuns';
import {
  StructureDrawConfirmDialogs,
  type ConfirmKind,
} from './StructureDrawConfirmDialogs';
import { useDrawFooterFocus } from './useDrawFooterFocus';
import {
  useStructureDrawMutations,
  stickyMutationError,
} from './useStructureDrawMutations';

function resolveDrawKindForFormat(
  format: StructureFormatKind | null | undefined,
): 'Group' | 'Slot' | null {
  if (format === 'Groups') {
    return 'Group';
  }
  if (format === 'Cup' || format === 'Swiss') {
    return 'Slot';
  }
  return null;
}

/** Work dialog — active execution is primary; cancelled runs disclose below. */
export type StructureDrawDialogProps = {
  open: boolean;
  onClose: () => void;
  competitionId: string;
  /** Callers still pass host status; draw CTAs are projected on the stage overview. */
  competitionStatus: CompetitionStatus;
  stage: StructureStageHubSummary;
  structureStages: readonly StructureStageHubSummary[];
  /** Seat names from the structure view, keyed by entry id. */
  blockDetailRoster: readonly {
    entryId: string;
    displayName?: string | null;
  }[];
};

const EMPTY_DRAWS: StageDraw[] = [];
const EMPTY_SLOTS: StageSlot[] = [];
const EMPTY_GROUPS: StageGroupOverview[] = [];

/**
 * Work dialog — stage draw executions.
 * Footer actions always target the active execution; cancelled runs disclose inline.
 */
export function StructureDrawDialog({
  open,
  onClose,
  competitionId,
  structureStages,
  stage,
  blockDetailRoster,
}: StructureDrawDialogProps) {
  const { t } = useTranslation('structure');
  const { t: tDraw } = useTranslation('draw');
  const { t: tCommon } = useTranslation('common');
  const stageId = stage.stageId;
  const drawKind = resolveDrawKindForFormat(stage.formatKind);

  const overviewQuery = useQuery({
    queryKey: queryKeys.stages.detail(stageId),
    queryFn: () => fetchStageOverview(stageId),
    enabled: open && Boolean(stageId),
  });

  const draws = overviewQuery.data?.draws;
  const slots = overviewQuery.data?.slots ?? EMPTY_SLOTS;
  const overviewGroups = overviewQuery.data?.groups ?? EMPTY_GROUPS;
  const bracketPairs = overviewQuery.data?.bracketPairs ?? [];
  const drawList = draws ?? EMPTY_DRAWS;
  const poolCount = stage.compositionEntryCount ?? 0;
  const placesN = stage.compositionCapacity ?? resolvePlacesN(stage);

  const [confirm, setConfirm] = useState<ConfirmKind | null>(null);
  const [confirmDrawId, setConfirmDrawId] = useState<string | null>(null);
  const [expandedDrawId, setExpandedDrawId] = useState<string | null>(null);
  const focusedFooterRef = useRef<HTMLButtonElement | null>(null);
  const pendingReleaseFocusRef = useRef(false);
  const dialogBodyRef = useRef<HTMLDivElement>(null);
  const runsDomId = useId();

  useOpenEdge(open, {
    onClose: () => {
      setConfirm(null);
      setConfirmDrawId(null);
      setExpandedDrawId(null);
      focusedFooterRef.current = null;
      pendingReleaseFocusRef.current = false;
    },
  });

  const activeDraw = useMemo(() => pickActiveDraw(drawList), [drawList]);
  const stageDrawMetrics = overviewQuery.data?.slotDrawDisplayMetrics ?? null;
  // Group draws ignore cup metrics. A slot draft prefers its displayMetrics.
  // When that field is absent, stage metrics are used. When both are absent,
  // resolveDrawHeroModel falls back to the stage team and place counts.
  const heroMetrics =
    activeDraw?.kind === 'Group'
      ? null
      : activeDraw?.kind === 'Slot'
        ? (activeDraw.displayMetrics ?? stageDrawMetrics)
        : stageDrawMetrics;
  const heroModel = resolveDrawHeroModel({
    formatKind: stage.formatKind,
    groupCount: stage.groupCount ?? 0,
    teamCount: poolCount,
    placesCount: placesN ?? 0,
    metrics: heroMetrics,
    inputsIntent: activeDraw?.inputsIntent ?? null,
    hasActiveDraw: activeDraw != null,
  });
  const cancelledDraws = useMemo(
    () =>
      sortDrawsNewestFirst(drawList).filter(
        (draw) => draw.status === 'Cancelled',
      ),
    [drawList],
  );

  useSyncWhen(
    open && draws != null,
    cancelledDraws.map((draw) => draw.id).join(','),
    () => {
      setExpandedDrawId((current) => {
        if (current == null) {
          return null;
        }
        return cancelledDraws.some((draw) => draw.id === current)
          ? current
          : null;
      });
    },
  );

  const confirmDraw =
    drawList.find((draw) => draw.id === confirmDrawId) ?? null;

  const showLaunch =
    drawKind != null && !overviewQuery.isLoading && !activeDraw;
  const launchAllowed = stage.drawCreateLaunch?.allowed === true;
  const canLaunch = showLaunch && launchAllowed;
  const launchBlock =
    showLaunch && !launchAllowed
      ? drawCreateLaunchBlockCopy(stage.drawCreateLaunch?.blockReasonCode)
      : null;
  const createBlockedReason = launchBlock?.reason ?? null;
  const createBlockPresentation = launchBlock?.presentation ?? null;
  const createBlockEcho =
    createBlockedReason != null
      ? functionalProblemPresentation({
          source: createBlockedReason,
          competitionId,
          stageId: stage.stageId,
        })
      : null;
  const createBlockedShort = launchBlock?.shortKey
    ? t(launchBlock.shortKey)
    : null;
  const createBlockedDetail =
    createBlockedReason != null &&
    createBlockPresentation?.kind === 'inline' &&
    launchBlock?.detailKey
      ? createBlockedReason === 'countMismatch'
        ? t(launchBlock.detailKey, {
            count: poolCount,
            places: placesN ?? 0,
          })
        : t(launchBlock.detailKey)
      : null;
  const blockDetailNames = drawCreateBlockDetailNameIndex({
    groups: overviewGroups,
    roster: blockDetailRoster,
  });
  const createBlockNamedLines =
    createBlockedDetail != null && createBlockPresentation?.kind === 'inline'
      ? formatDrawCreateBlockDetailLines(
          stage.drawCreateLaunch?.blockDetail,
          blockDetailNames,
          t,
        )
      : [];
  const hubGroupCapacities = resolveGroupCapacities(stage);
  const occupiedGroupPlaces = overviewGroups.reduce(
    (sum, group) => sum + group.entryIds.length,
    0,
  );
  const groupSeatCapacity = drawGroupSeatCapacity(
    overviewGroups,
    hubGroupCapacities,
  );
  const groupsHaveAFreePlace =
    groupSeatCapacity != null &&
    occupiedGroupPlaces > 0 &&
    occupiedGroupPlaces < groupSeatCapacity;

  function openConfirm(kind: ConfirmKind, drawId: string) {
    setConfirm(kind);
    setConfirmDrawId(drawId);
  }

  function closeConfirm() {
    setConfirm(null);
    setConfirmDrawId(null);
  }

  const {
    createMutation,
    rerunMutation,
    publishAndApplyMutation,
    cancelMutation,
    releaseMutation,
    applyMutation,
    redoMutation,
  } = useStructureDrawMutations({
    open,
    confirm,
    competitionId,
    stage,
    drawKind,
    onClose,
    closeConfirm,
    pendingReleaseFocusRef,
  });

  const busy =
    createMutation.isPending ||
    rerunMutation.isPending ||
    publishAndApplyMutation.isPending ||
    cancelMutation.isPending ||
    releaseMutation.isPending ||
    applyMutation.isPending ||
    redoMutation.isPending;

  const releaseBodyError = stickyMutationError(releaseMutation.error);

  const mutationError =
    (isStageDrawLaunchRefusalError(createMutation.error)
      ? createMutation.error
      : null) ??
    stickyMutationError(publishAndApplyMutation.error) ??
    stickyMutationError(cancelMutation.error) ??
    stickyMutationError(applyMutation.error) ??
    stickyMutationError(rerunMutation.error) ??
    stickyMutationError(redoMutation.error);

  const activeUi =
    activeDraw != null ? getDrawUiProjection(activeDraw, slots) : null;
  const activeRedo =
    activeDraw != null
      ? redoPresentation(activeDraw)
      : { kind: 'hidden' as const };

  const canValidate =
    activeDraw != null &&
    isDrawActionAvailable(drawActionsOf(activeDraw).publishAndApply);
  const canApplyResume =
    activeDraw != null &&
    isDrawActionAvailable(drawActionsOf(activeDraw).apply);
  const canRerun =
    activeDraw != null &&
    activeDraw.status === 'Draft' &&
    (activeDraw.kind === 'Slot' || activeDraw.kind === 'Group');
  const canAbandon =
    activeDraw != null &&
    activeUi != null &&
    !activeUi.isApplied &&
    isDrawActionAvailable(drawActionsOf(activeDraw).cancel);
  const canRedo = activeRedo.kind === 'available';
  const redoNamedLines =
    activeDraw != null && activeRedo.kind === 'blocked'
      ? formatDrawCreateBlockDetailLines(
          drawActionsOf(activeDraw).redo.blockDetail,
          blockDetailNames,
          t,
        )
      : [];
  const canCancelApplied =
    activeDraw != null &&
    activeUi?.isApplied === true &&
    isDrawActionAvailable(drawActionsOf(activeDraw).cancel);

  const releaseTarget = (() => {
    if (activeDraw != null) {
      return null;
    }
    const candidateId = overviewQuery.data?.releaseCandidateDrawId;
    if (candidateId == null) {
      return null;
    }
    const draw = cancelledDraws.find((item) => item.id === candidateId) ?? null;
    return draw != null && releaseFooterMode(draw) !== 'hidden' ? draw : null;
  })();

  const releaseFooterBlocked =
    releaseTarget != null && releaseFooterMode(releaseTarget) === 'disabled';
  const releaseFooterEnabled =
    releaseTarget != null && releaseFooterMode(releaseTarget) === 'enabled';
  const releaseFooterBlockedReason =
    releaseTarget != null ? releaseBlockReason(releaseTarget) : null;

  const focusKey = [
    overviewQuery.isLoading ? 'loading' : 'ready',
    activeDraw?.id ?? 'none',
    activeDraw?.status ?? '',
    activeDraw?.resolutionState ?? '',
    activeUi?.isApplied ? 'applied' : 'open',
    activeRedo.kind,
    canLaunch ? 'launch' : 'wait',
  ].join('|');

  const footerSignature = [
    activeDraw?.id ?? 'none',
    canAbandon ? 'abandon' : '',
    canCancelApplied ? 'cancelApplied' : '',
    releaseTarget ? `release:${releaseFooterBlocked ? 'blocked' : 'on'}` : '',
    canRerun ? 'rerun' : '',
    showLaunch ? 'launch' : '',
    canValidate ? 'validate' : '',
    canApplyResume ? 'apply' : '',
    canRedo ? 'redo' : '',
  ].join('|');

  useLayoutEffect(() => {
    if (expandedDrawId == null) {
      return;
    }
    dialogBodyRef.current
      ?.querySelector<HTMLElement>(
        `[data-draw-run-trigger="${expandedDrawId}"]`,
      )
      ?.scrollIntoView?.({ block: 'nearest' });
  }, [expandedDrawId]);

  useDrawFooterFocus({
    open,
    confirm,
    busy,
    footerSignature,
    isFetching: overviewQuery.isFetching,
    focusedFooterRef,
    pendingReleaseFocusRef,
  });

  const footerStatus = overviewQuery.isError ? (
    <Alert tone="danger" role="alert">
      {t('fiche.drawWorkflow.loadError')}
    </Alert>
  ) : mutationError ? (
    <MutationError
      error={mutationError}
      structureStages={structureStages}
      sotHref={persistentStructureMutationSotHref(mutationError, competitionId)}
    />
  ) : activeDraw != null && activeRedo.kind === 'blocked' ? (
    <Alert tone="info" role="status">
      <p className="ds-body">{tDraw(`redoBlocked.${activeRedo.reason}`)}</p>
      {redoNamedLines.map((line, index) => (
        <p key={index} className="ds-body">
          {line}
        </p>
      ))}
    </Alert>
  ) : releaseFooterBlocked ? (
    <Alert tone="info" role="status">
      {releaseFooterBlockedReason}
    </Alert>
  ) : !overviewQuery.isLoading &&
    createBlockedDetail != null &&
    createBlockPresentation?.kind === 'inline' &&
    !(createBlockedReason === 'noFreeSlot' && releaseFooterEnabled) ? (
    <Alert tone={createBlockPresentation.tone} role="status">
      <p className="ds-body">{createBlockedDetail}</p>
      {createBlockNamedLines.map((line, index) => (
        <p key={index} className="ds-body">
          {line}
        </p>
      ))}
      {createBlockEcho?.cta?.actionCode === 'AddEntry' &&
      createBlockEcho.sotHref ? (
        <p className="ds-body">
          <Link
            className="ds-text-link"
            to={createBlockEcho.sotHref}
            onClick={onClose}
          >
            {t('fiche.drawWorkflow.createBlocked.echoTeams')}
          </Link>
        </p>
      ) : null}
    </Alert>
  ) : null;

  return (
    <>
      <Dialog
        open={open}
        onClose={onClose}
        title={t('fiche.drawWorkflow.title', { phase: stage.name })}
        description={t('regulation.drawExecHeaderHint')}
        size="lg"
        closeLabel={tCommon('close')}
        closeDisabled={busy}
        trapFocus={confirm == null}
        initialFocus="footer"
        focusKey={focusKey}
        footer={
          <div
            className="structure-draw-footer"
            onFocus={(event) => {
              const target = event.target;
              if (
                target instanceof HTMLButtonElement &&
                target.closest('.structure-draw-footer')
              ) {
                focusedFooterRef.current = target;
              }
            }}
          >
            {activeDraw != null && canAbandon ? (
              <button
                type="button"
                className="ds-btn ds-btn--destructive"
                disabled={busy}
                onClick={() => {
                  createMutation.reset();
                  openConfirm('abandon', activeDraw!.id);
                }}
              >
                {cancelMutation.isPending ? (
                  <PendingLabel>{tDraw('abandoning')}</PendingLabel>
                ) : (
                  <>
                    <CloseIcon size="sm" />
                    {tDraw('abandon')}
                  </>
                )}
              </button>
            ) : null}
            {activeDraw != null && canCancelApplied ? (
              <button
                type="button"
                className="ds-btn ds-btn--destructive"
                disabled={busy}
                onClick={() => {
                  createMutation.reset();
                  openConfirm('cancelApplied', activeDraw!.id);
                }}
              >
                {cancelMutation.isPending ? (
                  <PendingLabel>{tDraw('cancelling')}</PendingLabel>
                ) : (
                  <>
                    <CloseIcon size="sm" />
                    {tDraw('cancelAppliedDraw')}
                  </>
                )}
              </button>
            ) : null}
            {releaseTarget ? (
              <button
                type="button"
                className="ds-btn ds-btn--secondary"
                data-action="release-draw-placements"
                disabled={busy || releaseFooterBlocked}
                onClick={() => {
                  createMutation.reset();
                  openConfirm('release', releaseTarget.id);
                }}
              >
                {releaseMutation.isPending ? (
                  <PendingLabel>{tDraw('releasingPlacements')}</PendingLabel>
                ) : (
                  <>
                    <UnlockIcon size="sm" />
                    {formatReleaseDrawnTeamsLabel(
                      tDraw,
                      releaseTarget,
                      drawList,
                    )}
                  </>
                )}
              </button>
            ) : null}
            {activeDraw != null && canRerun ? (
              <button
                type="button"
                className="ds-btn ds-btn--secondary"
                disabled={busy}
                onClick={() => {
                  createMutation.reset();
                  rerunMutation.mutate(activeDraw!.id);
                }}
              >
                {rerunMutation.isPending ? (
                  <PendingLabel>{tDraw('rerunning')}</PendingLabel>
                ) : (
                  <>
                    <RandomIcon size="sm" />
                    {tDraw('rerun')}
                  </>
                )}
              </button>
            ) : null}
            {showLaunch ? (
              createBlockedShort != null ? (
                <Tooltip content={createBlockedShort}>
                  <button
                    type="button"
                    className="ds-btn ds-btn--primary"
                    disabled
                    aria-label={t('fiche.drawWorkflow.create')}
                  >
                    <RandomIcon size="sm" />
                    {t('fiche.drawWorkflow.create')}
                  </button>
                </Tooltip>
              ) : (
                <button
                  type="button"
                  className="ds-btn ds-btn--primary"
                  data-draw-run-trigger="launch"
                  disabled={busy || !canLaunch}
                  onClick={() => {
                    if (!canLaunch) return;
                    createMutation.mutate(undefined, {
                      onSettled: (_result, error) => {
                        if (!isStageDrawLaunchRefusalError(error)) {
                          createMutation.reset();
                        }
                      },
                    });
                  }}
                >
                  {createMutation.isPending ? (
                    <PendingLabel>
                      {t('fiche.drawWorkflow.creating')}
                    </PendingLabel>
                  ) : (
                    <>
                      <RandomIcon size="sm" />
                      {t('fiche.drawWorkflow.create')}
                    </>
                  )}
                </button>
              )
            ) : null}
            {activeDraw != null && canValidate ? (
              <button
                type="button"
                className="ds-btn ds-btn--primary"
                disabled={busy}
                onClick={() => {
                  createMutation.reset();
                  applyMutation.reset();
                  publishAndApplyMutation.mutate(activeDraw!);
                }}
              >
                {publishAndApplyMutation.isPending ? (
                  <PendingLabel>{tDraw('validating')}</PendingLabel>
                ) : (
                  <>
                    <CheckIcon size="sm" />
                    {tDraw('validate')}
                  </>
                )}
              </button>
            ) : null}
            {activeDraw != null && canApplyResume ? (
              <button
                type="button"
                className="ds-btn ds-btn--primary"
                disabled={busy}
                onClick={() => {
                  createMutation.reset();
                  openConfirm('apply', activeDraw!.id);
                }}
              >
                {applyMutation.isPending ? (
                  <PendingLabel>{tDraw('applying')}</PendingLabel>
                ) : (
                  <>
                    <CheckIcon size="sm" />
                    {tDraw('apply')}
                  </>
                )}
              </button>
            ) : null}
            {activeDraw != null && canRedo ? (
              <button
                type="button"
                className="ds-btn ds-btn--primary"
                disabled={busy}
                onClick={() => {
                  createMutation.reset();
                  openConfirm('redo', activeDraw!.id);
                }}
              >
                {redoMutation.isPending ? (
                  <PendingLabel>{tDraw('redoing')}</PendingLabel>
                ) : (
                  <>
                    <UndoIcon size="sm" />
                    {tDraw('redo')}
                  </>
                )}
              </button>
            ) : null}
          </div>
        }
        footerStatus={footerStatus}
      >
        <div
          className="structure-draw-dialog ds-scroll-safe"
          ref={dialogBodyRef}
        >
          <DrawHeroFacts model={heroModel} />

          {/*
            slotDrawDisplayMetrics is the server count. When that payload is
            absent, the hint falls back to whether any slot already has an occupant.
          */}
          {canLaunch &&
          ((drawKind === 'Group' && groupsHaveAFreePlace) ||
            (drawKind === 'Slot' &&
              (stageDrawMetrics
                ? stageDrawMetrics.alreadyPlacedEntryCount > 0 &&
                  stageDrawMetrics.vacantSlotKeyCount > 0
                : slotsHaveOccupants(slots)))) ? (
            <Alert tone="info" role="status">
              <p className="ds-body">
                {t('fiche.drawWorkflow.partialFillHint')}
              </p>
            </Alert>
          ) : null}

          {overviewQuery.isLoading ? (
            <WaitMark size="region">{t('fiche.drawWorkflow.loading')}</WaitMark>
          ) : null}

          {!overviewQuery.isLoading && releaseBodyError ? (
            <MutationError
              error={releaseBodyError}
              structureStages={structureStages}
              sotHref={persistentStructureMutationSotHref(
                releaseBodyError,
                competitionId,
              )}
            />
          ) : null}

          {!overviewQuery.isLoading &&
          !overviewQuery.isError &&
          drawList.length === 0 ? (
            <EmptyState
              variant="idle"
              icon={<RandomIcon size="lg" />}
              title={t('fiche.drawWorkflow.emptyTitle')}
            >
              {drawKind == null
                ? t('fiche.drawWorkflow.kindUnsupported')
                : createBlockPresentation?.kind === 'inline'
                  ? null
                  : t('fiche.drawWorkflow.emptyBody')}
            </EmptyState>
          ) : null}

          {!overviewQuery.isLoading &&
          !overviewQuery.isError &&
          activeDraw == null &&
          cancelledDraws.length > 0 ? (
            <EmptyState
              variant="idle"
              icon={<RandomIcon size="lg" />}
              title={tDraw('noActiveTitle')}
            >
              {releaseTarget != null && !releaseFooterBlocked && !canLaunch
                ? tDraw('noActiveReleaseFirst', {
                    n: drawExecutionNumber(drawList, releaseTarget.id),
                  })
                : tDraw('noActiveBody')}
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
              <DrawExecutionView
                draw={activeDraw}
                readOnly={false}
                slots={slots}
                groups={overviewGroups}
                hubGroupCapacities={hubGroupCapacities}
                bracketPairs={bracketPairs}
              />
            </>
          ) : null}

          {cancelledDraws.length > 0 ? (
            <StructureDrawPreviousRuns
              cancelledDraws={cancelledDraws}
              drawList={drawList}
              activeDraw={activeDraw}
              expandedDrawId={expandedDrawId}
              setExpandedDrawId={setExpandedDrawId}
              runsDomId={runsDomId}
              slots={slots}
              overviewGroups={overviewGroups}
              hubGroupCapacities={hubGroupCapacities}
              bracketPairs={bracketPairs}
            />
          ) : null}
        </div>
      </Dialog>

      <StructureDrawConfirmDialogs
        confirm={confirm}
        confirmDraw={confirmDraw}
        closeConfirm={closeConfirm}
        applyMutation={applyMutation}
        cancelMutation={cancelMutation}
        releaseMutation={releaseMutation}
        redoMutation={redoMutation}
        publishAndApplyMutation={publishAndApplyMutation}
        competitionId={competitionId}
        stage={stage}
        structureStages={structureStages}
        drawList={drawList}
        drawKind={drawKind}
        activeDraw={activeDraw}
        blockDetailNames={blockDetailNames}
      />
    </>
  );
}
