import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { queryKeys } from '../../queryKeys';
import { overviewActionInvalidatesStageReads } from '../structure/shared/structureInvalidation';
import type { OverviewAction, OverviewView } from '../../types';
import {
  overviewActionKey,
  resolveOverviewActionIntent,
} from './overviewActions';

export type ActionRunner = ReturnType<typeof useOverviewActionRunner>;

export type MaterializeFollowUp = {
  createdCount: number;
  attachedCount: number;
  alreadyComplete: boolean;
};

type MaterializeResult = {
  createdCount: number;
  attachedMatchIds: string[];
  alreadyComplete: boolean;
};

export function useOverviewActionRunner(data: OverviewView) {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [activeKey, setActiveKey] = useState<string | null>(null);
  const [pendingCycleAction, setPendingCycleAction] =
    useState<OverviewAction | null>(null);
  const [materializeFollowUp, setMaterializeFollowUp] =
    useState<MaterializeFollowUp | null>(null);
  const [swissPreviewStageId, setSwissPreviewStageId] = useState<string | null>(
    null,
  );
  const swissPreviewReturnRef = useRef<HTMLElement | null>(null);

  const mutation = useMutation({
    mutationFn: async (action: OverviewAction) => {
      const intent = resolveOverviewActionIntent(action, data);
      if (intent.kind !== 'execute') {
        throw new Error(`Action ${action.code} is not executable here`);
      }
      return intent.run();
    },
    onSuccess: async (result, action) => {
      await queryClient.invalidateQueries({
        queryKey: queryKeys.competitions.overview(data.competitionId),
      });
      await queryClient.invalidateQueries({
        queryKey: queryKeys.competitions.attention(data.competitionId),
      });

      if (overviewActionInvalidatesStageReads(action.code)) {
        await queryClient.invalidateQueries({ queryKey: ['stages'] });
        await queryClient.invalidateQueries({
          queryKey: queryKeys.stages.schematics,
        });
      }

      if (
        action.code === 'MaterializeMatches' ||
        action.code === 'MaterializeFromOccupiedSlots'
      ) {
        const materialize = result as MaterializeResult;
        await queryClient.invalidateQueries({
          queryKey: queryKeys.competitions.detail(data.competitionId),
        });
        await queryClient.invalidateQueries({
          queryKey: queryKeys.competitions.structure(data.competitionId),
        });
        await queryClient.invalidateQueries({
          queryKey: queryKeys.competitions.consultation(data.competitionId),
        });
        await queryClient.invalidateQueries({
          queryKey: queryKeys.competitions.matchHub(data.competitionId),
        });
        if (action.stageId) {
          await queryClient.invalidateQueries({
            queryKey: queryKeys.matches.byStage(action.stageId),
          });
        } else {
          await queryClient.invalidateQueries({
            queryKey: ['matches', 'by-stage'],
          });
        }
        setMaterializeFollowUp({
          createdCount: materialize.createdCount,
          attachedCount: materialize.attachedMatchIds.length,
          alreadyComplete: materialize.alreadyComplete,
        });
      }

      setActiveKey(null);
      setPendingCycleAction(null);
    },
    onError: () => {
      setActiveKey(null);
    },
  });

  function onActionClick(action: OverviewAction) {
    const intent = resolveOverviewActionIntent(action, data);
    if (intent.kind === 'navigate') {
      void navigate(intent.to);
      return;
    }
    if (intent.kind === 'openSwissNextRoundPreview') {
      swissPreviewReturnRef.current = document.activeElement as HTMLElement;
      setSwissPreviewStageId(intent.stageId);
      return;
    }
    if (intent.kind !== 'execute') {
      return;
    }
    if (
      action.code === 'SuspendCompetition' ||
      action.code === 'ResumeCompetition'
    ) {
      setPendingCycleAction(action);
      return;
    }
    setActiveKey(overviewActionKey(action));
    mutation.mutate(action);
  }

  function confirmPendingCycle() {
    if (!pendingCycleAction) {
      return;
    }
    const action = pendingCycleAction;
    setActiveKey(overviewActionKey(action));
    mutation.mutate(action);
  }

  return {
    onActionClick,
    confirmPendingCycle,
    dismissPendingCycle: () => setPendingCycleAction(null),
    pendingCycleAction,
    resolveIntent: (action: OverviewAction) =>
      resolveOverviewActionIntent(action, data),
    mutation,
    activeKey,
    materializeFollowUp,
    clearMaterializeFollowUp: () => setMaterializeFollowUp(null),
    swissPreviewStageId,
    swissPreviewReturnRef,
    closeSwissPreview: () => setSwissPreviewStageId(null),
  };
}
