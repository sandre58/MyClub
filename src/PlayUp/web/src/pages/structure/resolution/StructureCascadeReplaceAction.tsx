import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useCallback, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { DynamicTranslate } from '../../../i18n/dynamicTranslate';

import {
  confirmCascadeReplace,
  previewCascadeReplace,
  type CascadePlayedMatch,
  type CascadeReplaceRequest,
} from '../../../api';
import { ConfirmDialog } from '../../../design-system/components/ConfirmDialog';
import type {
  StructureResolutionOccupant,
  StructureStageHubSummary,
} from '../../../types';
import { notify } from '../../../design-system/toastStore';
import { MutationError } from '../../../ui';
import { scheduleStructureRefresh } from '../structureInvalidation';
import { resolveLifecycleMutationMessage } from '../problems';
import { CascadeReplaceContext } from './structureCascadeReplaceContext';
import { isReplayableStale } from './structureResolutionOccupants';

type StructureCascadeReplaceActionProps = {
  stage: StructureStageHubSummary | null;
  competitionId: string;
  children: ReactNode;
};

function toRequest(
  occupant: StructureResolutionOccupant,
): CascadeReplaceRequest {
  return {
    target: occupant.target,
    entryId: occupant.entryId,
    slotKey: occupant.slotKey ?? null,
    groupId: occupant.groupId ?? null,
  };
}

export function StructureCascadeReplaceAction({
  stage,
  competitionId,
  children,
}: StructureCascadeReplaceActionProps) {
  const { t } = useTranslation('structure');
  const queryClient = useQueryClient();
  const [occupant, setOccupant] = useState<StructureResolutionOccupant | null>(
    null,
  );
  const [played, setPlayed] = useState<CascadePlayedMatch[]>([]);
  const [versionToken, setVersionToken] = useState<string | null>(null);
  const stageId = stage?.stageId ?? '';

  const preview = useMutation({
    mutationFn: (target: StructureResolutionOccupant) =>
      previewCascadeReplace(stageId, toRequest(target)),
    onSuccess: (result, target) => {
      setOccupant(target);
      setPlayed(result.playedMatches);
      setVersionToken(result.versionToken);
    },
    onError: (error) => {
      notify.error(resolveLifecycleMutationMessage(t, error));
      preview.reset();
    },
  });

  const confirm = useMutation({
    mutationFn: () => {
      if (!occupant || !versionToken) {
        throw new Error('Cascade preview is missing.');
      }
      return confirmCascadeReplace(stageId, {
        ...toRequest(occupant),
        versionToken,
      });
    },
    onSuccess: () => {
      setOccupant(null);
      setVersionToken(null);
      scheduleStructureRefresh(
        queryClient,
        competitionId,
        ['graph', 'hubStageShell'],
        {
          stageId,
        },
      );
    },
  });

  const requestReplace = useCallback(
    (target: StructureResolutionOccupant) => {
      if (!stage || !isReplayableStale(target)) {
        return;
      }
      confirm.reset();
      preview.mutate(target);
    },
    [confirm, preview, stage],
  );

  const blocked = confirm.isError;

  return (
    <CascadeReplaceContext.Provider value={{ requestReplace }}>
      {children}
      <ConfirmDialog
        open={occupant !== null && versionToken !== null}
        title={t('resolution.cascade.confirmTitle')}
        message={
          played.length === 0 ? (
            <p>{t('resolution.cascade.nonePlayed')}</p>
          ) : (
            <div>
              <p>{t('resolution.cascade.playedIntro')}</p>
              <ul>
                {played.map((match) => (
                  <li key={match.matchId}>
                    {playedMatchLabel(t, match, stage?.stageId ?? null)}
                  </li>
                ))}
              </ul>
            </div>
          )
        }
        confirmLabel={t('resolution.cascade.confirm')}
        cancelLabel={t('resolution.cascade.cancel')}
        confirmPending={confirm.isPending}
        confirmPendingLabel={t('resolution.cascade.pending')}
        confirmDisabled={blocked}
        danger={played.length > 0}
        footerStatus={blocked ? <MutationError error={confirm.error} /> : null}
        onConfirm={() => confirm.mutate()}
        onCancel={() => {
          if (!confirm.isPending) {
            setOccupant(null);
            setVersionToken(null);
          }
        }}
      />
    </CascadeReplaceContext.Provider>
  );
}

function playedMatchLabel(
  t: DynamicTranslate,
  match: CascadePlayedMatch,
  dialogStageId: string | null,
): string {
  const home = match.homeName?.trim() || undefined;
  const away = match.awayName?.trim() || undefined;
  const undecided = t('resolution.cascade.tbd');
  let teams: string;
  if (home && away) {
    teams = `${home} – ${away}`;
  } else if (home) {
    teams = `${home} – ${undecided}`;
  } else if (away) {
    teams = `${undecided} – ${away}`;
  } else {
    teams = t('resolution.cascade.playedMatchUnknown');
  }
  const phase = match.stageName?.trim();
  const parts: string[] = [];
  if (dialogStageId && match.stageId !== dialogStageId && phase) {
    parts.push(phase);
  }
  if (match.legIndex != null) {
    parts.push(t('resolution.cascade.leg', { leg: String(match.legIndex) }));
  }
  parts.push(teams);
  return parts.join(' — ');
}
