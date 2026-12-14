import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState, type RefObject } from 'react';
import { useTranslation } from 'react-i18next';

import {
  fetchStageOverview,
  generateNextSwissRound,
  getSwissNextRoundPreview,
} from '../../../api';
import { ApiError } from '../../../api/http';
import { Alert } from '../../../design-system/components/Alert';
import { Dialog } from '../../../design-system/components/Dialog';
import { CheckIcon } from '../../../design-system/icons/contentIcons';
import { CloseIcon } from '../../../design-system/icons/shellIcons';
import { LoadingState, PendingLabel } from '../../../ui';
import { queryKeys } from '../../../queryKeys';
import { apiErrorLabel } from '../../../i18n/apiErrorLabel';
import { resolveLifecycleMutationMessage } from '../problems/resolveStructureProblemMessage';
import { DrawSlotConfrontationGrid } from '../draw/DrawSlotConfrontationGrid';
import { swissGenerateNextRoundBlockerLabel } from './swissGenerateNextRoundBlockerLabel';
import { refreshAfterSwissNextRoundCreated } from './swissNextRoundPreviewRefresh';
import { swissPreviewPairsToDrawRows } from './swissNextRoundPreviewDrawProjection';
import { formatSwissPreviewRankLabel } from './swissPreviewStandingLabel';
import { pickActiveDraw } from '../draw/drawUi';

const STALE_OR_REGENERATE_CODES = new Set([
  'Application.SwissRoundPreviewStale',
  'Application.SwissRoundGenerationFailure',
]);

export type SwissNextRoundPreviewDialogProps = {
  open: boolean;
  competitionId: string;
  stageId: string;
  onClose: () => void;
  returnFocusRef?: RefObject<HTMLElement | null>;
};

export function SwissNextRoundPreviewDialog({
  open,
  competitionId,
  stageId,
  onClose,
  returnFocusRef,
}: SwissNextRoundPreviewDialogProps) {
  const { t } = useTranslation('structure');
  const { t: tCommon } = useTranslation('common');
  const { t: tEnums } = useTranslation('enums');
  const { t: tDraw } = useTranslation('draw');
  const queryClient = useQueryClient();
  const [stalePairingsNotice, setStalePairingsNotice] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);

  const previewQuery = useQuery({
    queryKey: queryKeys.stages.swissNextRoundPreview(stageId),
    queryFn: () => getSwissNextRoundPreview(stageId),
    enabled: open,
  });

  const overviewQuery = useQuery({
    queryKey: queryKeys.stages.detail(stageId),
    queryFn: () => fetchStageOverview(stageId),
    enabled: open,
  });

  const handleClose = () => {
    setStalePairingsNotice(false);
    setSubmitError(null);
    onClose();
  };

  const createMutation = useMutation({
    mutationFn: async () => {
      const fingerprint = previewQuery.data?.previewFingerprint;
      if (fingerprint == null || fingerprint.length === 0) {
        throw new Error('Preview fingerprint missing');
      }
      return generateNextSwissRound(stageId, fingerprint);
    },
    onSuccess: async () => {
      await refreshAfterSwissNextRoundCreated(
        queryClient,
        competitionId,
        stageId,
      );
      handleClose();
    },
    onError: async (error) => {
      if (
        error instanceof ApiError &&
        error.code != null &&
        STALE_OR_REGENERATE_CODES.has(error.code)
      ) {
        const refetch = await previewQuery.refetch();
        if (refetch.isError) {
          setStalePairingsNotice(false);
          setSubmitError(resolveLifecycleMutationMessage(t, refetch.error));
          return;
        }
        setStalePairingsNotice(true);
        setSubmitError(null);
        return;
      }
      setStalePairingsNotice(false);
      setSubmitError(resolveLifecycleMutationMessage(t, error));
    },
  });

  const preview = previewQuery.data;
  const loading = previewQuery.isPending;
  const previewError =
    previewQuery.isError && !stalePairingsNotice
      ? previewQuery.error instanceof ApiError
        ? (apiErrorLabel(previewQuery.error) ??
          resolveLifecycleMutationMessage(t, previewQuery.error))
        : resolveLifecycleMutationMessage(t, previewQuery.error)
      : null;

  const title =
    preview != null
      ? t('fiche.swissNextRoundPreview.title', {
          roundIndex: preview.nextRoundIndex,
          planned: preview.plannedRoundCount,
        })
      : t('fiche.swissNextRoundPreview.titleLoading');

  const description =
    preview != null && preview.ready
      ? t('fiche.swissNextRoundPreview.description')
      : preview != null && !preview.ready
        ? t('fiche.swissNextRoundPreview.descriptionNotReady')
        : undefined;

  const ready = preview?.ready === true;
  const blockers =
    preview?.blockerCodes?.filter((code) => code.trim().length > 0) ?? [];

  const publishedSwissDraw = (() => {
    if (!overviewQuery.isSuccess) {
      return null;
    }
    const active = pickActiveDraw(overviewQuery.data.draws);
    if (
      active?.kind === 'Swiss' &&
      active.status === 'Published' &&
      active.swissResolution
    ) {
      return active;
    }
    return (
      overviewQuery.data.draws.find(
        (draw) =>
          draw.kind === 'Swiss' &&
          draw.status === 'Published' &&
          draw.swissResolution,
      ) ?? null
    );
  })();

  const roundOneDrawBanner =
    preview != null &&
    preview.nextRoundIndex === 1 &&
    publishedSwissDraw?.swissResolution
      ? publishedSwissDraw.swissResolution.origin === 'Random'
        ? tDraw('swissDraw.bannerRandom', {
            date: new Date(
              publishedSwissDraw.swissResolution.generatedAt,
            ).toLocaleString(),
          })
        : tDraw('swissDraw.bannerManual', {
            date: new Date(
              publishedSwissDraw.swissResolution.generatedAt,
            ).toLocaleString(),
          })
      : null;

  const DRAW_BLOCKER_HINTS = new Set([
    'Application.SwissRoundOneDrawRequired',
    'Application.DrawObsoleteForConsumption',
  ]);

  const standingSuffix = (rank: number) => formatSwissPreviewRankLabel(t, rank);

  const byeStanding =
    preview?.bye && preview.standings
      ? preview.standings.find((line) => line.entryId === preview.bye?.entryId)
      : undefined;

  const footerStatus = stalePairingsNotice ? (
    <Alert tone="warning" role="status">
      {t('fiche.swissNextRoundPreview.stalePairingsMessage')}
    </Alert>
  ) : submitError ? (
    <Alert tone="danger" role="alert">
      {submitError}
    </Alert>
  ) : null;

  return (
    <Dialog
      open={open}
      onClose={handleClose}
      title={title}
      description={description}
      size="lg"
      closeLabel={tCommon('close')}
      returnFocusRef={returnFocusRef}
      closeDisabled={createMutation.isPending}
      footerStatus={footerStatus}
      footer={
        <>
          <button
            type="button"
            className="ds-btn ds-btn--secondary"
            disabled={createMutation.isPending}
            onClick={handleClose}
          >
            <CloseIcon size="sm" />
            {tCommon('cancel')}
          </button>
          {ready ? (
            <button
              type="button"
              className="ds-btn ds-btn--primary"
              disabled={
                createMutation.isPending ||
                loading ||
                !preview?.previewFingerprint
              }
              onClick={() => {
                setStalePairingsNotice(false);
                setSubmitError(null);
                createMutation.mutate();
              }}
            >
              {createMutation.isPending ? (
                <PendingLabel>
                  {t('fiche.swissNextRoundPreview.creating')}
                </PendingLabel>
              ) : (
                <>
                  <CheckIcon size="sm" />
                  {t('fiche.swissNextRoundPreview.createRound')}
                </>
              )}
            </button>
          ) : null}
        </>
      }
    >
      {loading ? (
        <LoadingState
          size="region"
          label={t('fiche.swissNextRoundPreview.loading')}
        />
      ) : null}
      {previewError ? (
        <Alert tone="danger" role="alert">
          {previewError}
        </Alert>
      ) : null}
      {roundOneDrawBanner ? (
        <p className="structure-swiss-draw-banner ds-meta" role="status">
          {roundOneDrawBanner}
        </p>
      ) : null}
      {preview && !ready ? (
        <div className="structure-swiss-preview-dialog__blockers">
          <ul>
            {blockers.map((code) => (
              <li key={code}>
                {swissGenerateNextRoundBlockerLabel(tEnums, code)}
                {DRAW_BLOCKER_HINTS.has(code) ? (
                  <span className="structure-swiss-preview-dialog__blocker-hint">
                    {' '}
                    {t('fiche.swissNextRoundPreview.drawBlockerAction')}
                  </span>
                ) : null}
              </li>
            ))}
          </ul>
        </div>
      ) : null}
      {preview && ready ? (
        <div className="structure-swiss-preview-dialog__pairings">
          <DrawSlotConfrontationGrid
            rows={swissPreviewPairsToDrawRows(
              preview.pairs,
              tCommon('unknownEntry'),
              preview.standings,
              standingSuffix,
            )}
            ariaLabel={t('fiche.swissNextRoundPreview.pairingsAria')}
            rowVariant="teamsVs"
          />
          {preview.bye ? (
            <p className="structure-swiss-preview-dialog__bye">
              <span className="structure-swiss-preview-dialog__bye-label">
                {t('fiche.swissNextRoundPreview.bye')}
              </span>
              {preview.bye.displayName}
              {byeStanding ? (
                <span className="ds-meta structure-swiss-preview-standing-mark">
                  {' '}
                  {standingSuffix(byeStanding.rank)}
                </span>
              ) : null}
            </p>
          ) : null}
        </div>
      ) : null}
    </Dialog>
  );
}
