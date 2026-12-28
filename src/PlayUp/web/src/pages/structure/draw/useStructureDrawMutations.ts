import type { RefObject } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import {
  applyDraw,
  cancelDraw,
  createAndGenerateDraw,
  isDrawGenerateFailedError,
  isStageDrawLaunchRefusalError,
  publishAndApplyDraw,
  releaseDrawAlignedPlacements,
  rerunDrawGeneration,
} from '../../../api';
import { notify } from '@myclub/design-system';
import { useClearMutationsOnOpen } from '@myclub/design-system';
import type { StageDraw, StructureStageHubSummary } from '../../../types';
import { redoAppliedDraw } from './drawRedo';
import { scheduleStructureRefresh } from '../shared/structureInvalidation';
import { ApiError } from '../../../api/http';
import type { ConfirmKind } from './StructureDrawConfirmDialogs';

export function stickyMutationError(error: unknown): unknown {
  if (error == null || isDrawGenerateFailedError(error)) {
    return null;
  }
  return error;
}

/** Draw execution mutations; `confirm` and focus refs stay owned by the dialog. */
export function useStructureDrawMutations({
  open,
  confirm,
  competitionId,
  stage,
  drawKind,
  onClose,
  closeConfirm,
  pendingReleaseFocusRef,
}: {
  open: boolean;
  confirm: ConfirmKind | null;
  competitionId: string;
  stage: StructureStageHubSummary;
  drawKind: 'Group' | 'Slot' | null;
  onClose: () => void;
  closeConfirm: () => void;
  pendingReleaseFocusRef: RefObject<boolean>;
}) {
  const { t: tDraw } = useTranslation('draw');
  const queryClient = useQueryClient();
  const stageId = stage.stageId;

  /** Draft create / generate — hub + schematic unchanged until publish/apply. */
  function scheduleDrawOverviewRefresh() {
    scheduleStructureRefresh(queryClient, competitionId, ['stageOverview'], {
      stageId,
    });
  }

  function scheduleDrawHubRefresh() {
    scheduleStructureRefresh(queryClient, competitionId, ['hubStageShell'], {
      stageId,
    });
  }

  /** Apply, release and redo change who plays, beyond the stage itself. */
  function scheduleParticipantRefresh() {
    scheduleStructureRefresh(queryClient, competitionId, [
      'competitionReads',
      'matchReads',
    ]);
  }

  function schedulePlacementRefresh() {
    scheduleDrawHubRefresh();
    scheduleParticipantRefresh();
  }

  const createMutation = useMutation({
    mutationFn: () => {
      if (!drawKind) {
        throw new Error('Draw kind unavailable for this format.');
      }
      if (stage.drawCreateLaunch?.allowed !== true) {
        throw new Error(
          `Draw create blocked: ${stage.drawCreateLaunch?.blockReasonCode ?? 'denied'}`,
        );
      }
      return createAndGenerateDraw(stageId, drawKind);
    },
    onSuccess: (result) => {
      scheduleDrawOverviewRefresh();
      if (result.isNoSolution) {
        notify.attention(tDraw('toastCreatedNoSolution'));
      } else {
        notify.success(tDraw('toastCreated'));
      }
    },
    onError: (error) => {
      if (isStageDrawLaunchRefusalError(error)) {
        scheduleDrawOverviewRefresh();
        return;
      }
      if (isDrawGenerateFailedError(error)) {
        scheduleDrawOverviewRefresh();
        notify.error(tDraw('toastGenerationFailed'));
        return;
      }
      notify.error(tDraw('toastActionFailed'));
    },
  });

  const rerunMutation = useMutation({
    mutationFn: (drawId: string) =>
      rerunDrawGeneration(
        stageId,
        drawId,
        drawKind === 'Slot' ? 'Slot' : 'Group',
      ),
    onSuccess: (result) => {
      scheduleDrawOverviewRefresh();
      if (result.isNoSolution) {
        notify.attention(tDraw('toastCreatedNoSolution'));
      } else {
        notify.success(tDraw('toastRerun'));
      }
    },
    onError: (error) => {
      scheduleDrawOverviewRefresh();
      if (isDrawGenerateFailedError(error)) {
        notify.error(tDraw('toastGenerationFailed'));
      }
    },
  });

  const publishAndApplyMutation = useMutation({
    mutationFn: async (draw: StageDraw) => {
      return publishAndApplyDraw(stageId, draw.id);
    },
    onSuccess: () => {
      scheduleParticipantRefresh();
      notify.success(tDraw('toastPublishedAndApplied'));
      onClose();
    },
    onError: (error) => {
      if (
        error instanceof ApiError &&
        (error.status === 409 || error.status === 404)
      ) {
        scheduleDrawHubRefresh();
      }
    },
    onSettled: () => {
      scheduleDrawHubRefresh();
    },
  });

  const cancelMutation = useMutation({
    mutationFn: (drawId: string) => cancelDraw(stageId, drawId),
    onSuccess: () => {
      closeConfirm();
      scheduleDrawOverviewRefresh();
      scheduleDrawHubRefresh();
      notify.success(tDraw('toastCancelled'));
    },
    onError: (error) => {
      if (
        error instanceof ApiError &&
        (error.status === 409 || error.status === 404)
      ) {
        scheduleDrawOverviewRefresh();
        scheduleDrawHubRefresh();
      }
    },
  });

  const releaseMutation = useMutation({
    mutationFn: (drawId: string) =>
      releaseDrawAlignedPlacements(stageId, drawId),
    onSuccess: (result) => {
      closeConfirm();
      schedulePlacementRefresh();
      notify.success(tDraw('toastReleased', { count: result.releasedCount }));
    },
    onError: (error) => {
      if (
        error instanceof ApiError &&
        (error.status === 409 || error.status === 404)
      ) {
        scheduleDrawHubRefresh();
      }
    },
    onSettled: () => {
      pendingReleaseFocusRef.current = true;
    },
  });

  const applyMutation = useMutation({
    mutationFn: async (draw: StageDraw) => {
      return applyDraw(stageId, draw.id);
    },
    onSuccess: () => {
      closeConfirm();
      schedulePlacementRefresh();
      notify.success(tDraw('toastApplied'));
      onClose();
    },
    onError: (error) => {
      if (
        error instanceof ApiError &&
        (error.status === 409 || error.status === 404)
      ) {
        scheduleDrawHubRefresh();
      }
    },
  });

  const redoMutation = useMutation({
    mutationFn: (draw: StageDraw) => redoAppliedDraw(stageId, draw.id),
    onSuccess: (result) => {
      closeConfirm();
      schedulePlacementRefresh();
      if (result.isNoSolution) {
        notify.attention(tDraw('toastCreatedNoSolution'));
      } else {
        notify.success(tDraw('toastCreated'));
      }
    },
    onError: () => {
      // Atomic redo: any failure (409 refusal or otherwise) leaves the server state ahead of what
      // the dialog last fetched, so refresh regardless of status code.
      scheduleDrawHubRefresh();
    },
  });

  useClearMutationsOnOpen(
    open,
    publishAndApplyMutation,
    applyMutation,
    cancelMutation,
    releaseMutation,
    rerunMutation,
    redoMutation,
  );
  useClearMutationsOnOpen(confirm === 'apply', applyMutation);
  useClearMutationsOnOpen(confirm === 'abandon', cancelMutation);
  useClearMutationsOnOpen(confirm === 'cancelApplied', cancelMutation);
  useClearMutationsOnOpen(confirm === 'release', releaseMutation);
  useClearMutationsOnOpen(confirm === 'redo', redoMutation);

  return {
    createMutation,
    rerunMutation,
    publishAndApplyMutation,
    cancelMutation,
    releaseMutation,
    applyMutation,
    redoMutation,
  };
}
