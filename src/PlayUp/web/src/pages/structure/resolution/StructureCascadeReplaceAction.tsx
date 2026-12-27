import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useCallback, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { TFunction } from 'i18next';

import {
  confirmCascadeReplace,
  previewCascadeReplace,
  type CascadePlayedMatch,
  type CascadeReplaceRequest,
} from '../../../api';
import { Alert } from '@myclub/design-system';
import { ConfirmDialog } from '@myclub/design-system';
import { ApiError } from '../../../api';
import type {
  StructureResolutionOccupant,
  StructureStageHubSummary,
} from '../../../types';
import { notify } from '@myclub/design-system';
import { MutationError } from '../../../ui';
import { scheduleStructureRefresh } from '../shared/structureInvalidation';
import { resolveLifecycleMutationMessage } from '../../../model/structure/problems';
import { CascadeReplaceContext } from './structureCascadeReplaceContext';
import { isReplayableStale } from '../../../model/structure/resolution/structureResolutionOccupants';
import {
  swissUpstreamCorrection,
  swissUpstreamCorrectionMessage,
} from '../../../model/structure/resolution/swissUpstreamCorrection';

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
  const [previewBlock, setPreviewBlock] = useState<{
    code: string;
    stageId: string;
    status: string | null;
  } | null>(null);
  const stageId = stage?.stageId ?? '';
  const stageStatus = stage?.status ?? null;
  const previewBlockCode =
    previewBlock?.stageId === stageId && previewBlock.status === stageStatus
      ? previewBlock.code
      : null;

  const preview = useMutation({
    mutationFn: (input: {
      target: StructureResolutionOccupant;
      stageId: string;
      status: string | null;
    }) => previewCascadeReplace(input.stageId, toRequest(input.target)),
    onSuccess: (result, input) => {
      setPreviewBlock(null);
      setOccupant(input.target);
      setPlayed(result.playedMatches);
      setVersionToken(result.versionToken);
    },
    onError: (error, input) => {
      const code = error instanceof ApiError ? (error.code ?? null) : null;
      if (swissUpstreamCorrection(code, stage)) {
        setPreviewBlock({
          code: code ?? '',
          stageId: input.stageId,
          status: input.status,
        });
        preview.reset();
        return;
      }
      setPreviewBlock(null);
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
      setPreviewBlock(null);
      confirm.reset();
      preview.mutate({
        target,
        stageId: stage.stageId,
        status: stage.status ?? null,
      });
    },
    [confirm, preview, stage],
  );

  const blocked = confirm.isError;
  const previewCopy = swissUpstreamCorrection(previewBlockCode, stage);
  const confirmCode =
    confirm.error instanceof ApiError ? (confirm.error.code ?? null) : null;
  const confirmCopy = swissUpstreamCorrection(confirmCode, stage);
  const correctionAlert = (
    code: string,
    copy: NonNullable<ReturnType<typeof swissUpstreamCorrection>>,
  ) => (
    <Alert tone="warning" role="alert">
      {t(copy.stateKey)} — {swissUpstreamCorrectionMessage(t, code, copy)}
    </Alert>
  );

  return (
    <CascadeReplaceContext.Provider value={{ requestReplace }}>
      {previewCopy && previewBlockCode
        ? correctionAlert(previewBlockCode, previewCopy)
        : null}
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
        footerStatus={
          blocked ? (
            confirmCopy && confirmCode ? (
              correctionAlert(confirmCode, confirmCopy)
            ) : (
              <MutationError error={confirm.error} />
            )
          ) : null
        }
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
  t: TFunction<'structure'>,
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
