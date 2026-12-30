import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState, type RefObject } from 'react';
import { useTranslation } from 'react-i18next';

import { generateNextSwissRound, getSwissNextRoundPreview } from '../../../api';
import { ApiError } from '../../../api/http';
import { Alert, Button, Dialog } from '@myclub/design-system';
import { CheckIcon } from '../../../playup-ui/icons/contentIcons';
import { CloseIcon } from '../../../playup-ui/icons/shellIcons';
import { LoadingState, PendingLabel } from '../../../ui';
import { queryKeys } from '../../../queryKeys';
import { apiErrorLabel } from '../../../i18n/apiErrorLabel';
import { resolveLifecycleMutationMessage } from '../../../model/structure/problems/resolveStructureProblemMessage';
import { DrawSlotConfrontationGrid } from '../draw/DrawSlotConfrontationGrid';
import { swissGenerateNextRoundBlockerLabel } from '../../../model/structure/matchs/swissGenerateNextRoundBlockerLabel';
import { refreshAfterSwissNextRoundCreated } from './swissNextRoundPreviewRefresh';
import { swissPreviewPairsToDrawRows } from '../../../model/structure/matchs/swissNextRoundPreviewDrawProjection';
import { formatSwissPreviewRankLabel } from '../../../model/structure/matchs/swissPreviewStandingLabel';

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
  const queryClient = useQueryClient();
  const [stalePairingsNotice, setStalePairingsNotice] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);

  const previewQuery = useQuery({
    queryKey: queryKeys.stages.swissNextRoundPreview(stageId),
    queryFn: () => getSwissNextRoundPreview(stageId),
    enabled: open,
  });

  const handleClose = () => {
    setStalePairingsNotice(false);
    setSubmitError(null);
    onClose();
  };

  const refreshRoundReads = () =>
    refreshAfterSwissNextRoundCreated(queryClient, competitionId, stageId);

  const createMutation = useMutation({
    mutationFn: async () => {
      const fingerprint = previewQuery.data?.previewFingerprint;
      if (fingerprint == null || fingerprint.length === 0) {
        throw new Error('Preview fingerprint missing');
      }
      return generateNextSwissRound(stageId, fingerprint);
    },
    onSuccess: async () => {
      await refreshRoundReads();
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
        // Not ready: there is nothing to review before creating.
        setStalePairingsNotice(refetch.data?.ready === true);
        setSubmitError(null);
        // The round may exist already (repeated confirmation).
        if (refetch.data?.ready !== true) {
          await refreshRoundReads();
        }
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
          <Button
            variant="secondary"
            disabled={createMutation.isPending}
            onClick={handleClose}
            icon={<CloseIcon size="sm" />}
          >
            {tCommon('cancel')}
          </Button>
          {ready ? (
            <Button
              variant="primary"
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
              icon={
                createMutation.isPending ? undefined : <CheckIcon size="sm" />
              }
            >
              {createMutation.isPending ? (
                <PendingLabel>
                  {t('fiche.swissNextRoundPreview.creating')}
                </PendingLabel>
              ) : (
                t('fiche.swissNextRoundPreview.createRound')
              )}
            </Button>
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
      {preview && !ready ? (
        <div className="structure-swiss-preview-dialog__blockers">
          <ul>
            {blockers.map((code) => (
              <li key={code}>
                {swissGenerateNextRoundBlockerLabel(tEnums, code)}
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
