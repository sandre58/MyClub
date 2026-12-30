import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useId, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { replaceStageDrawRules } from '../../../api';
import { Alert } from '@myclub/design-system';
import { Button } from '@myclub/design-system';
import { ChoiceTile } from '@myclub/design-system';
import { ChoiceTileGroup } from '@myclub/design-system';
import { Dialog } from '@myclub/design-system';
import { Field } from '@myclub/design-system';
import { InputNumber } from '@myclub/design-system';
import { useClearMutationsOnOpen } from '@myclub/design-system';
import { RandomIcon, CheckIcon } from '../../../playup-ui/icons/contentIcons';
import { CloseIcon } from '../../../playup-ui/icons/shellIcons';
import { MutationError, PendingLabel } from '../../../ui';
import type {
  StructureStageHubSummary,
  ReplaceStageDrawRulesRequest,
} from '../../../types';
import { scheduleStructureRefresh } from '../shared/structureInvalidation';
import {
  maxGroupCapacity,
  resolveGroupCapacities,
} from '../../../model/structure/composition/groupCapacities';
import { patchDrawRulesActivatedOptimistic } from '../shared/structureQueryCache';
import {
  MatchRulesDialog,
  StandingRulesDialog,
} from '../../stage/StageMatchStandingDialogs';
import { TieFormatDialog } from '../../stage/StageTieFormatDialog';

export { MatchRulesDialog, StandingRulesDialog, TieFormatDialog };

export type DrawRulesDialogIntent = 'activate' | 'params';

/**
 * Activate (`DrawRules` null → Random min) or edit DrawRules params.
 * Deactivate lives under the stage-card CTA group (not in this dialog).
 * Fields: Mode (RO) + pot count (RO, Groups only). A Group draw always uses pots, one per
 * place of the largest group. Seeds/constraints not editable.
 * When `rulesLocked`, params are view-only (Generate already consumed the rules).
 */
export function DrawRulesDialog({
  competitionId,
  stage,
  structureStages,
  open,
  onClose,
  intent = 'params',
  rulesLocked = false,
}: {
  competitionId: string;
  stage: StructureStageHubSummary;
  structureStages: readonly StructureStageHubSummary[];
  open: boolean;
  onClose: () => void;
  intent?: DrawRulesDialogIntent;
  /** True when ReplaceDrawRules is Domain-blocked (generated non-cancelled Draw). */
  rulesLocked?: boolean;
}) {
  const { t } = useTranslation('structure');
  const { t: tCommon } = useTranslation('common');
  const formId = useId();
  const queryClient = useQueryClient();
  const isActivate = intent === 'activate';
  const showPots = stage.formatKind === 'Groups';
  const defaultPots =
    maxGroupCapacity(resolveGroupCapacities(stage)) ??
    (stage.numberOfPots != null && stage.numberOfPots >= 2
      ? stage.numberOfPots
      : 2);

  const pots = showPots ? defaultPots : null;
  /** A stored count that differs from the group sizes would block the draw. */
  const potsOutdated = showPots && stage.numberOfPots !== pots;
  /** Activate may save while clean (engagement). Locked = view only. */
  const canSave = !rulesLocked && (isActivate || potsOutdated);

  const saveMutation = useMutation({
    mutationFn: async () => {
      const body: ReplaceStageDrawRulesRequest = {
        clear: false,
        mode: 'Random',
        numberOfPots: pots ?? undefined,
      };
      await replaceStageDrawRules(stage.stageId, body);
      return { activated: isActivate };
    },
    onSuccess: (result) => {
      onClose();
      if (result.activated) {
        patchDrawRulesActivatedOptimistic(
          queryClient,
          competitionId,
          stage.stageId,
          pots,
        );
      } else {
        scheduleStructureRefresh(
          queryClient,
          competitionId,
          ['hubStageShell'],
          {
            stageId: stage.stageId,
          },
        );
      }
    },
  });

  useClearMutationsOnOpen(open, saveMutation);

  const title = isActivate
    ? t('regulation.drawActivateTitle', { phase: stage.name })
    : t('regulation.drawParamsTitle', { phase: stage.name });
  const description = isActivate
    ? t('regulation.drawActivateHeaderHint')
    : t('regulation.drawParamsHeaderHint');
  const saveLabel = isActivate ? t('fiche.activateDraw') : t('regulation.save');
  const busy = saveMutation.isPending;

  function requestSave() {
    if (busy || !canSave) {
      return;
    }
    saveMutation.mutate();
  }

  return (
    <Dialog
      open={open}
      onClose={onClose}
      title={title}
      description={description}
      size="sm"
      closeLabel={tCommon('close')}
      closeDisabled={busy}
      footer={
        <>
          <Button
            type="button"
            variant="ghost"
            icon={<CloseIcon size="sm" />}
            onClick={onClose}
            disabled={busy}
          >
            {rulesLocked ? tCommon('close') : tCommon('cancel')}
          </Button>
          {rulesLocked ? null : (
            <Button
              type="submit"
              form={formId}
              variant="primary"
              disabled={busy || !canSave}
              icon={
                saveMutation.isPending ? undefined : <CheckIcon size="sm" />
              }
            >
              {saveMutation.isPending ? (
                <PendingLabel>{t('regulation.saving')}</PendingLabel>
              ) : (
                saveLabel
              )}
            </Button>
          )}
        </>
      }
      footerStatus={
        saveMutation.isError ? (
          <MutationError
            error={saveMutation.error}
            structureStages={structureStages}
          />
        ) : rulesLocked ? (
          <Alert tone="info" role="status">
            {t('regulation.drawParamsLockedHint')}
          </Alert>
        ) : null
      }
    >
      <form
        id={formId}
        className="regulation-editor regulation-editor--stage"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          requestSave();
        }}
      >
        <Field label={t('regulation.drawModeLabel')}>
          <ChoiceTileGroup
            className="structure-dialog-scope-tiles"
            data-count="1"
            aria-label={t('regulation.drawModeLabel')}
          >
            <ChoiceTile
              label={t('fiche.drawModeRandomShort')}
              description={t('fiche.drawModeRandom')}
              leading={<RandomIcon size="sm" />}
              selected
              onChange={(selected) => {
                // Sole available mode — cannot deselect.
                if (!selected) return;
              }}
            />
          </ChoiceTileGroup>
        </Field>
        {pots != null ? (
          <Field
            label={t('regulation.numberOfPots')}
            message={t('regulation.potsHint')}
          >
            <InputNumber value={pots} disabled onChange={() => {}} />
          </Field>
        ) : null}
      </form>
    </Dialog>
  );
}
