import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState, type RefObject } from 'react';
import { useTranslation } from 'react-i18next';

import { generateNextSwissRound, getSwissNextRoundPreview } from '../../../api';
import { ApiError } from '../../../api/http';
import { Alert } from '../../../design-system/components/Alert';
import { Dialog } from '../../../design-system/components/Dialog';
import { PendingLabel } from '../../../ui';
import { queryKeys } from '../../../queryKeys';
import { apiErrorLabel } from '../../../i18n/apiErrorLabel';
import { resolveLifecycleMutationMessage } from '../problems/resolveStructureProblemMessage';
import { swissGenerateNextRoundBlockerLabel } from './swissGenerateNextRoundBlockerLabel';
import { refreshAfterSwissNextRoundCreated } from './swissNextRoundPreviewRefresh';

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

  const ready = preview?.ready === true;
  const blockers =
    preview?.blockerCodes?.filter((code) => code.trim().length > 0) ?? [];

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
      size="md"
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
                t('fiche.swissNextRoundPreview.createRound')
              )}
            </button>
          ) : null}
        </>
      }
    >
      {loading ? (
        <p className="structure-swiss-preview-dialog__status">
          {t('fiche.swissNextRoundPreview.loading')}
        </p>
      ) : null}
      {previewError ? (
        <Alert tone="danger" role="alert">
          {previewError}
        </Alert>
      ) : null}
      {preview && !ready ? (
        <div className="structure-swiss-preview-dialog__blockers">
          <p className="structure-swiss-preview-dialog__blockers-lede">
            {t('fiche.swissNextRoundPreview.notReady')}
          </p>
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
          <ul className="structure-swiss-preview-dialog__pairs">
            {preview.pairs.map((pair) => (
              <li
                key={`${pair.homeEntryId}:${pair.awayEntryId}`}
                className="structure-swiss-preview-dialog__pair"
              >
                <span className="structure-swiss-preview-dialog__side">
                  <span className="structure-swiss-preview-dialog__role">
                    {t('fiche.swissNextRoundPreview.home')}
                  </span>
                  <span>{pair.homeDisplayName}</span>
                </span>
                <span
                  className="structure-swiss-preview-dialog__vs"
                  aria-hidden="true"
                >
                  —
                </span>
                <span className="structure-swiss-preview-dialog__side">
                  <span className="structure-swiss-preview-dialog__role">
                    {t('fiche.swissNextRoundPreview.away')}
                  </span>
                  <span>{pair.awayDisplayName}</span>
                </span>
              </li>
            ))}
          </ul>
          {preview.bye ? (
            <p className="structure-swiss-preview-dialog__bye">
              <span className="structure-swiss-preview-dialog__bye-label">
                {t('fiche.swissNextRoundPreview.bye')}
              </span>
              {preview.bye.displayName}
            </p>
          ) : null}
        </div>
      ) : null}
    </Dialog>
  );
}
