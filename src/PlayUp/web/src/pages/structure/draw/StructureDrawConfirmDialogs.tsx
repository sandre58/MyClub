import type { useStructureDrawMutations } from './useStructureDrawMutations';
import { useTranslation } from 'react-i18next';
import { ConfirmDialog } from '@myclub/design-system';
import { UndoIcon, UnlockIcon } from '../../../playup-ui/icons/contentIcons';
import { CloseIcon } from '../../../playup-ui/icons/shellIcons';
import type { StageDraw, StructureStageHubSummary } from '../../../types';
import {
  drawCreateBlockDetailNameIndex,
  formatDrawCreateBlockDetailLines,
} from '../../../model/structure/draw/drawCreateBlockDetail';
import {
  DRAW_RELEASE_ATTACHED_MATCHES,
  formatReleaseDrawnTeamsLabel,
} from '../../../model/structure/draw/drawActions';
import { MutationError } from '../../../ui';
import { ApiError } from '../../../api/http';
import { persistentStructureMutationSotHref } from '../../../persistentStructureMutationSot';
import { stickyMutationError } from './useStructureDrawMutations';

export type ConfirmKind =
  'apply' | 'abandon' | 'release' | 'redo' | 'cancelApplied';

function cancelAppliedGroupsMessage(
  draw: StageDraw,
  stage: StructureStageHubSummary,
  tDraw: (key: string) => string,
): string {
  const base = tDraw('confirmCancelAppliedGroups');
  const matchesBlocked =
    draw.actions?.redo.blockCode === DRAW_RELEASE_ATTACHED_MATCHES ||
    (stage.status === 'Ready' && stage.matchCount > 0);
  return matchesBlocked
    ? `${base} ${tDraw('confirmCancelAppliedGroupsMatches')}`
    : base;
}

export function StructureDrawConfirmDialogs({
  confirm,
  confirmDraw,
  closeConfirm,
  applyMutation,
  cancelMutation,
  releaseMutation,
  redoMutation,
  publishAndApplyMutation,
  competitionId,
  stage,
  structureStages,
  drawList,
  drawKind,
  activeDraw,
  blockDetailNames,
}: Pick<
  ReturnType<typeof useStructureDrawMutations>,
  | 'applyMutation'
  | 'cancelMutation'
  | 'releaseMutation'
  | 'redoMutation'
  | 'publishAndApplyMutation'
> & {
  confirm: ConfirmKind | null;
  confirmDraw: StageDraw | null;
  closeConfirm: () => void;
  competitionId: string;
  stage: StructureStageHubSummary;
  structureStages: readonly StructureStageHubSummary[];
  drawList: StageDraw[];
  drawKind: 'Group' | 'Slot' | null;
  activeDraw: StageDraw | null;
  blockDetailNames: ReturnType<typeof drawCreateBlockDetailNameIndex>;
}) {
  const { t } = useTranslation('structure');
  const { t: tDraw } = useTranslation('draw');
  const { t: tCommon } = useTranslation('common');

  return (
    <>
      <ConfirmDialog
        open={confirm === 'apply'}
        title={tDraw('confirmApplyTitle')}
        message={tDraw('confirmApply')}
        confirmLabel={tDraw('apply')}
        cancelLabel={tCommon('cancel')}
        closeLabel={tCommon('close')}
        confirmDisabled={applyMutation.isPending}
        confirmPending={applyMutation.isPending}
        confirmPendingLabel={tDraw('applying')}
        footerStatus={
          applyMutation.isError ? (
            <MutationError
              error={applyMutation.error}
              structureStages={structureStages}
              sotHref={persistentStructureMutationSotHref(
                applyMutation.error,
                competitionId,
              )}
            />
          ) : null
        }
        onCancel={() => {
          if (applyMutation.isPending) {
            return;
          }
          closeConfirm();
        }}
        onConfirm={() => {
          if (!confirmDraw || applyMutation.isPending) {
            return;
          }
          publishAndApplyMutation.reset();
          applyMutation.mutate(confirmDraw);
        }}
      />

      <ConfirmDialog
        open={confirm === 'abandon'}
        title={tDraw('confirmAbandonTitle')}
        message={tDraw('confirmAbandon')}
        confirmLabel={tDraw('abandon')}
        confirmIcon={<CloseIcon size="sm" />}
        cancelLabel={tCommon('close')}
        closeLabel={tCommon('close')}
        danger
        confirmDisabled={cancelMutation.isPending}
        confirmPending={cancelMutation.isPending}
        confirmPendingLabel={tDraw('abandoning')}
        footerStatus={
          cancelMutation.isError ? (
            <MutationError
              error={cancelMutation.error}
              structureStages={structureStages}
              sotHref={persistentStructureMutationSotHref(
                cancelMutation.error,
                competitionId,
              )}
            />
          ) : null
        }
        onCancel={() => {
          if (cancelMutation.isPending) {
            return;
          }
          closeConfirm();
        }}
        onConfirm={() => {
          if (!confirmDraw || cancelMutation.isPending) {
            return;
          }
          cancelMutation.mutate(confirmDraw.id);
        }}
      />

      <ConfirmDialog
        open={confirm === 'cancelApplied'}
        title={tDraw('confirmCancelAppliedTitle')}
        message={
          confirmDraw?.kind === 'Group'
            ? cancelAppliedGroupsMessage(confirmDraw, stage, (key) =>
                tDraw(key),
              )
            : tDraw('confirmCancelApplied')
        }
        confirmLabel={tDraw('cancelAppliedDraw')}
        confirmIcon={<CloseIcon size="sm" />}
        cancelLabel={tCommon('close')}
        closeLabel={tCommon('close')}
        danger
        confirmDisabled={cancelMutation.isPending}
        confirmPending={cancelMutation.isPending}
        confirmPendingLabel={tDraw('cancelling')}
        footerStatus={
          cancelMutation.isError ? (
            <MutationError
              error={cancelMutation.error}
              structureStages={structureStages}
              sotHref={persistentStructureMutationSotHref(
                cancelMutation.error,
                competitionId,
              )}
            />
          ) : null
        }
        onCancel={() => {
          if (cancelMutation.isPending) {
            return;
          }
          closeConfirm();
        }}
        onConfirm={() => {
          if (!confirmDraw || cancelMutation.isPending) {
            return;
          }
          cancelMutation.mutate(confirmDraw.id);
        }}
      />

      <ConfirmDialog
        open={confirm === 'release'}
        title={tDraw('confirmReleaseTitle')}
        message={tDraw('confirmRelease')}
        confirmLabel={
          confirmDraw != null
            ? formatReleaseDrawnTeamsLabel(tDraw, confirmDraw, drawList)
            : tDraw('releasePlacements')
        }
        confirmIcon={<UnlockIcon size="sm" />}
        cancelLabel={tCommon('close')}
        closeLabel={tCommon('close')}
        confirmDisabled={releaseMutation.isPending}
        confirmPending={releaseMutation.isPending}
        confirmPendingLabel={tDraw('releasingPlacements')}
        footerStatus={
          releaseMutation.isError ? (
            <MutationError
              error={releaseMutation.error}
              structureStages={structureStages}
              sotHref={persistentStructureMutationSotHref(
                releaseMutation.error,
                competitionId,
              )}
            />
          ) : null
        }
        onCancel={() => {
          if (releaseMutation.isPending) {
            return;
          }
          closeConfirm();
        }}
        onConfirm={() => {
          if (!confirmDraw || releaseMutation.isPending) {
            return;
          }
          releaseMutation.mutate(confirmDraw.id);
        }}
      />

      <ConfirmDialog
        open={confirm === 'redo'}
        title={tDraw('confirmRedoTitle')}
        message={
          drawKind === 'Group'
            ? tDraw('confirmRedoGroups')
            : activeDraw?.inputsIntent === 'Partial'
              ? tDraw('confirmRedoCup')
              : tDraw('confirmRedo')
        }
        confirmLabel={tDraw('redo')}
        confirmIcon={<UndoIcon size="sm" />}
        cancelLabel={tCommon('close')}
        closeLabel={tCommon('close')}
        danger
        confirmDisabled={redoMutation.isPending}
        confirmPending={redoMutation.isPending}
        confirmPendingLabel={tDraw('redoing')}
        footerStatus={
          redoMutation.isError ? (
            <>
              <MutationError
                error={
                  stickyMutationError(redoMutation.error) ?? redoMutation.error
                }
                structureStages={structureStages}
                sotHref={persistentStructureMutationSotHref(
                  redoMutation.error,
                  competitionId,
                )}
              />
              {formatDrawCreateBlockDetailLines(
                redoMutation.error instanceof ApiError
                  ? redoMutation.error.reasons
                  : undefined,
                blockDetailNames,
                t,
              ).map((line, index) => (
                <p key={index} className="ds-body">
                  {line}
                </p>
              ))}
            </>
          ) : null
        }
        onCancel={() => {
          if (redoMutation.isPending) {
            return;
          }
          closeConfirm();
        }}
        onConfirm={() => {
          if (!confirmDraw || redoMutation.isPending) {
            return;
          }
          redoMutation.mutate(confirmDraw);
        }}
      />
    </>
  );
}
