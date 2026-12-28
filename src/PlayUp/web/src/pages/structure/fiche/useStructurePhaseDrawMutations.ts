import { useMutation, useQueryClient } from '@tanstack/react-query';
import { notify } from '@myclub/design-system';
import { useTranslation } from 'react-i18next';

import {
  releaseDrawAlignedPlacements,
  replaceStageDrawRules,
} from '../../../api';
import { redoAppliedDraw } from '../draw/drawRedo';
import { scheduleStructureRefresh } from '../shared/structureInvalidation';
import { patchDrawRulesDeactivatedOptimistic } from '../shared/structureQueryCache';

/**
 * Draw mutations of the phase fiche. The fiche stays mounted when the selected phase changes, and a
 * pending mutation takes the newest options, so each one reads its target phase at start.
 */
export function useStructurePhaseDrawMutations({
  competitionId,
  stageId,
  onDeactivated,
  onReleased,
  onRedone,
}: {
  competitionId: string;
  stageId: string;
  onDeactivated: () => void;
  onReleased: () => void;
  onRedone: () => void;
}) {
  const queryClient = useQueryClient();
  const { t: tDraw } = useTranslation('draw');
  const readTarget = () => ({ competitionId, stageId });
  const refresh = (target: ReturnType<typeof readTarget>) => {
    scheduleStructureRefresh(
      queryClient,
      target.competitionId,
      ['hubStageShell'],
      { stageId: target.stageId },
    );
    scheduleStructureRefresh(queryClient, target.competitionId, [
      'competitionReads',
      'matchReads',
    ]);
  };

  const deactivateDrawMutation = useMutation({
    mutationFn: () => replaceStageDrawRules(stageId, { clear: true }),
    onMutate: readTarget,
    onSuccess: (_data, _variables, target) => {
      onDeactivated();
      patchDrawRulesDeactivatedOptimistic(
        queryClient,
        target.competitionId,
        target.stageId,
      );
    },
  });

  const releaseMutation = useMutation({
    mutationFn: (drawId: string) =>
      releaseDrawAlignedPlacements(stageId, drawId),
    onMutate: readTarget,
    onSuccess: (result, _drawId, target) => {
      onReleased();
      notify.success(tDraw('toastReleased', { count: result.releasedCount }));
      refresh(target);
    },
  });

  const staleRedoMutation = useMutation({
    mutationFn: (drawId: string) => redoAppliedDraw(stageId, drawId),
    onMutate: readTarget,
    onSuccess: (_data, _drawId, target) => {
      onRedone();
      notify.success(tDraw('toastCreated'));
      refresh(target);
    },
  });

  return { deactivateDrawMutation, releaseMutation, staleRedoMutation };
}
