import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useId, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { replaceStageDrawRules } from '../../../api';
import { Alert } from '@myclub/design-system';
import { Button } from '@myclub/design-system';
import { ConfirmDialog } from '@myclub/design-system';
import { ChoiceTile } from '@myclub/design-system';
import { ChoiceTileGroup } from '@myclub/design-system';
import { Dialog } from '@myclub/design-system';
import { Field } from '@myclub/design-system';
import { InputNumber } from '@myclub/design-system';
import { SwitchPanel } from '@myclub/design-system';
import { useClearMutationsOnOpen } from '@myclub/design-system';
import { useSyncWhen } from '@myclub/design-system';
import { useDiscardConfirm } from '@myclub/design-system';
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
 * Fields: Mode (RO) + PotRules for Groups only (SwitchPanel). Seeds/constraints not editable.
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
  const { t: tReg } = useTranslation('regulation');
  const formId = useId();
  const queryClient = useQueryClient();
  const isActivate = intent === 'activate';
  const showPots = stage.formatKind === 'Groups';
  const defaultPots =
    maxGroupCapacity(resolveGroupCapacities(stage)) ??
    (stage.numberOfPots != null && stage.numberOfPots >= 2
      ? stage.numberOfPots
      : 2);

  const [usePots, setUsePots] = useState(false);
  const [numberOfPots, setNumberOfPots] = useState(defaultPots);
  const [baselineUsePots, setBaselineUsePots] = useState(false);
  const [baselinePots, setBaselinePots] = useState(defaultPots);

  const normalizedPots =
    showPots && usePots ? normalizeDrawPots(numberOfPots) : null;
  const isDirty =
    !rulesLocked &&
    showPots &&
    (usePots !== baselineUsePots || (usePots && numberOfPots !== baselinePots));
  /** Activate may save while clean (engagement). Params require a field delta. Locked = view only. */
  const canSave = !rulesLocked && (isActivate || isDirty);

  const {
    discardOpen,
    requestClose: requestDiscardClose,
    cancelDiscard,
    confirmDiscard,
    resetDiscard,
  } = useDiscardConfirm(isDirty, onClose);

  useSyncWhen(
    open,
    `${stage.stageId}:${stage.numberOfPots ?? 'none'}:${defaultPots}`,
    () => {
      const pots = normalizeDrawPots(stage.numberOfPots ?? null);
      const enabled = pots != null;
      const value = pots ?? defaultPots;
      setUsePots(enabled);
      setNumberOfPots(value);
      setBaselineUsePots(enabled);
      setBaselinePots(value);
      resetDiscard();
    },
  );

  const saveMutation = useMutation({
    mutationFn: async () => {
      const body: ReplaceStageDrawRulesRequest = {
        clear: false,
        mode: 'Random',
        numberOfPots: showPots ? (normalizedPots ?? undefined) : undefined,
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
          normalizedPots,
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

  function requestClose() {
    requestDiscardClose(busy);
  }

  function requestSave() {
    if (busy || !canSave) {
      return;
    }
    saveMutation.mutate();
  }

  return (
    <>
      <Dialog
        open={open}
        onClose={requestClose}
        title={title}
        description={description}
        size="sm"
        closeLabel={tCommon('close')}
        closeDisabled={busy || discardOpen}
        trapFocus={!discardOpen}
        footer={
          <>
            <Button
              type="button"
              variant="ghost"
              icon={<CloseIcon size="sm" />}
              onClick={requestClose}
              disabled={busy || discardOpen}
            >
              {rulesLocked ? tCommon('close') : tCommon('cancel')}
            </Button>
            {rulesLocked ? null : (
              <Button
                type="submit"
                form={formId}
                variant="primary"
                disabled={busy || discardOpen || !canSave}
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
              className="structure-qualification__scope-tiles"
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
          {showPots ? (
            <SwitchPanel
              title={t('regulation.potsPanelTitle')}
              description={t('regulation.potsPanelHint')}
              checked={usePots}
              disabled={rulesLocked}
              onChange={(checked) => {
                setUsePots(checked);
                if (checked && numberOfPots < 2) {
                  setNumberOfPots(defaultPots);
                }
              }}
              switchLabel={t('regulation.enablePots')}
            >
              <Field label={t('regulation.numberOfPots')} required>
                <InputNumber
                  value={numberOfPots}
                  min={2}
                  max={16}
                  controlsLayout="split"
                  disabled={rulesLocked}
                  onChange={(value) => {
                    if (value != null && Number.isFinite(value)) {
                      setNumberOfPots(value);
                    }
                  }}
                />
              </Field>
            </SwitchPanel>
          ) : null}
        </form>
      </Dialog>
      <ConfirmDialog
        open={discardOpen}
        title={tReg('editor.discardTitle')}
        message={tReg('editor.discardMessage')}
        confirmLabel={tReg('editor.discardConfirm')}
        cancelLabel={tCommon('cancel')}
        closeLabel={tCommon('close')}
        danger
        onConfirm={confirmDiscard}
        onCancel={cancelDiscard}
      />
    </>
  );
}

function normalizeDrawPots(value: number | null): number | null {
  return value != null && value >= 2 ? value : null;
}
