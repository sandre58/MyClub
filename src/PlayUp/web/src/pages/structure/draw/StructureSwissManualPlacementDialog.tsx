import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useId, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  assignSwissDrawCase,
  clearSwissDrawCase,
} from '../../../api';
import { ApiError } from '../../../api/http';
import { Alert } from '../../../design-system/components/Alert';
import { ChoiceTile } from '../../../design-system/components/ChoiceTile';
import { ConfirmDialog } from '../../../design-system/components/ConfirmDialog';
import { Dialog } from '../../../design-system/components/Dialog';
import { useOpenEdge, useSyncWhen } from '../../../design-system/useRenderSync';
import {
  CheckIcon,
  EmptySelectionIcon,
} from '../../../design-system/icons/contentIcons';
import { CloseIcon } from '../../../design-system/icons/shellIcons';
import { TeamCrest } from '../../../design-system/TeamCrest';
import { useClearMutationsOnOpen } from '../../../design-system/useClearMutationsOnOpen';
import { useDiscardConfirm } from '../../../design-system/useDiscardConfirm';
import type {
  StageDraw,
  StructureEntry,
  StructureStageHubSummary,
} from '../../../types';
import { EmptyState, MutationError, PendingLabel } from '../../../ui';
import {
  findSwissEntryCaseKey,
  formatSwissCaseLabel,
  swissDrawCasesForManualPick,
} from './swissDrawUi';
import { scheduleStructureRefresh } from '../structureInvalidation';
import { StructureManualPlacementSectionHead } from './StructureManualPlacementSectionHead';

type StructureSwissManualPlacementDialogProps = {
  open: boolean;
  onClose: () => void;
  competitionId: string;
  stage: StructureStageHubSummary;
  entries: StructureEntry[];
  draw: StageDraw;
  structureStages: readonly StructureStageHubSummary[];
  initialCaseKey: string;
  randomDraftForkWarning?: boolean;
};

type TeamChoice = {
  entryId: string;
  displayName: string;
  logoMediaId?: string | null;
  primaryColor?: string | null;
  placedElsewhere?: string | null;
};

function compositionPoolIds(stage: StructureStageHubSummary): string[] {
  return stage.compositionEntryIds ?? [];
}

export function StructureSwissManualPlacementDialog({
  open,
  onClose,
  competitionId,
  stage,
  entries,
  draw,
  structureStages,
  initialCaseKey,
  randomDraftForkWarning = false,
}: StructureSwissManualPlacementDialogProps) {
  const { t } = useTranslation('structure');
  const { t: tDraw } = useTranslation('draw');
  const { t: tCommon } = useTranslation('common');
  const { t: tReg } = useTranslation('regulation');
  const queryClient = useQueryClient();
  const liveAnnouncerId = useId();
  const teamsListRef = useRef<HTMLDivElement>(null);

  const entryCount = stage.compositionEntryCount ?? 0;
  const placementSignature = (draw.swissCasePlacements ?? [])
    .map((row) => `${row.caseKey}\0${row.entryId ?? ''}`)
    .join('\n');

  const cases = useMemo(
    () =>
      swissDrawCasesForManualPick(
        entryCount,
        draw.swissCasePlacements ?? [],
        tDraw,
      ),
    // eslint-disable-next-line react-hooks/exhaustive-deps -- placementSignature tracks case rows
    [entryCount, placementSignature, tDraw],
  );

  const [caseKey, setCaseKey] = useState<string | null>(null);
  const [entryId, setEntryId] = useState<string | null>(null);
  const [expectedEntryId, setExpectedEntryId] = useState<string | null>(null);
  const [placeChangedFooter, setPlaceChangedFooter] = useState<string | null>(
    null,
  );
  const [liveNote, setLiveNote] = useState<string | null>(null);
  const [teamFocusRestoreEpoch, setTeamFocusRestoreEpoch] = useState(0);

  const selectedCase = cases.find((item) => item.caseKey === caseKey) ?? null;
  const baselineEntryId = selectedCase?.entryId ?? null;
  const dirty = caseKey != null && (entryId ?? null) !== (baselineEntryId ?? null);

  const {
    requestClose: requestDiscardClose,
    discardOpen,
    confirmDiscard,
    cancelDiscard,
  } = useDiscardConfirm(dirty, onClose);

  const refresh = () => {
    scheduleStructureRefresh(queryClient, competitionId, ['hubStage'], {
      stageId: stage.stageId,
    });
    scheduleStructureRefresh(queryClient, competitionId, ['stageOverview'], {
      stageId: stage.stageId,
    });
  };

  const openSeedKey = open ? `${draw.id}\0${initialCaseKey.trim()}` : '';

  useOpenEdge(open, {});

  useSyncWhen(open, openSeedKey, () => {
    const preferred = initialCaseKey.trim();
    setCaseKey(preferred);
    const place = cases.find((item) => item.caseKey === preferred);
    const occupant = place?.entryId ?? null;
    setEntryId(occupant);
    setExpectedEntryId(occupant);
    setPlaceChangedFooter(null);
  });

  const entryById = useMemo(() => {
    const map = new Map<string, StructureEntry>();
    for (const entry of entries) {
      map.set(entry.entryId, entry);
    }
    return map;
  }, [entries]);

  const occupiedElsewhere = useMemo(() => {
    const map = new Map<string, string>();
    for (const placement of draw.swissCasePlacements ?? []) {
      if (placement.entryId && placement.caseKey !== caseKey) {
        map.set(
          placement.entryId,
          formatSwissCaseLabel(tDraw, placement.caseKey),
        );
      }
    }
    return map;
  }, [draw.swissCasePlacements, caseKey, tDraw]);

  const teamChoices = useMemo((): TeamChoice[] => {
    const pool = new Set(compositionPoolIds(stage));
    const choices: TeamChoice[] = [];
    for (const id of pool) {
      const elsewhere = occupiedElsewhere.get(id);
      const entry = entryById.get(id);
      choices.push({
        entryId: id,
        displayName:
          entry?.displayName?.trim() ||
          entry?.shortName?.trim() ||
          t('manualPlacement.unknownTeam'),
        logoMediaId: entry?.logoMediaId,
        primaryColor: entry?.primaryColor,
        placedElsewhere: elsewhere,
      });
    }
    if (entryId && !choices.some((c) => c.entryId === entryId)) {
      const entry = entryById.get(entryId);
      choices.unshift({
        entryId,
        displayName:
          entry?.displayName?.trim() || t('manualPlacement.unknownTeam'),
        logoMediaId: entry?.logoMediaId,
        primaryColor: entry?.primaryColor,
      });
    }
    choices.sort((a, b) =>
      a.displayName.localeCompare(b.displayName, undefined, {
        numeric: true,
        sensitivity: 'base',
      }),
    );
    return choices;
  }, [stage, occupiedElsewhere, entryId, entryById, t]);

  const saveMutation = useMutation({
    mutationFn: async () => {
      if (!caseKey) {
        throw new Error('missing case');
      }
      const drawId = draw.id;
      const stageId = stage.stageId;

      if (entryId) {
        const previousCase = findSwissEntryCaseKey(
          draw.swissCasePlacements ?? [],
          entryId,
        );
        const forkFromRandom = draw.swissResolution?.origin === 'Random';
        if (
          !forkFromRandom &&
          previousCase &&
          previousCase !== caseKey
        ) {
          const previousOccupant =
            (draw.swissCasePlacements ?? []).find(
              (p) => p.caseKey === previousCase,
            )?.entryId ?? null;
          await clearSwissDrawCase(
            stageId,
            drawId,
            previousCase,
            previousOccupant,
          );
        }
        await assignSwissDrawCase(
          stageId,
          drawId,
          caseKey,
          entryId,
          expectedEntryId,
        );
        return;
      }
      await clearSwissDrawCase(stageId, drawId, caseKey, expectedEntryId);
    },
    onSuccess: () => {
      onClose();
      refresh();
    },
    onError: (error) => {
      refresh();
      if (
        error instanceof ApiError &&
        error.code === 'Application.SlotAssignmentStale'
      ) {
        setPlaceChangedFooter(t('manualPlacement.placeChangedUpdating'));
        saveMutation.reset();
        setTeamFocusRestoreEpoch((value) => value + 1);
      }
    },
  });

  useLayoutEffect(() => {
    if (teamFocusRestoreEpoch === 0) {
      return;
    }
    focusTeamList();
  }, [teamFocusRestoreEpoch, entryId]);

  useClearMutationsOnOpen(open, saveMutation);

  const pending = saveMutation.isPending;
  const mutationError = saveMutation.error;

  function focusTeamList() {
    const root = teamsListRef.current;
    if (!root) {
      return;
    }
    const selected = root.querySelector<HTMLElement>(
      'button[role="radio"][aria-checked="true"]:not(:disabled):not([aria-disabled="true"])',
    );
    const tile =
      selected ??
      root.querySelector<HTMLElement>(
        'button[role="radio"]:not(:disabled):not([aria-disabled="true"])',
      );
    if (tile) {
      tile.focus({ preventScroll: true });
      return;
    }
    root.focus({ preventScroll: true });
  }

  useLayoutEffect(() => {
    if (!open) {
      return;
    }
    focusTeamList();
  }, [open, caseKey]);

  const caseTargetLabel = selectedCase
    ? selectedCase.label
    : caseKey != null
      ? formatSwissCaseLabel(tDraw, caseKey)
      : '';

  const canSave = dirty;

  return (
    <>
      <Dialog
        open={open}
        onClose={() => requestDiscardClose(pending)}
        title={tDraw('swissDraw.manualDialogTitle', {
          phase: stage.name,
          target: caseTargetLabel,
        })}
        description={tDraw('swissDraw.manualDialogLead')}
        size="md"
        closeLabel={tCommon('close')}
        closeDisabled={pending || discardOpen}
        trapFocus={!discardOpen}
        footerStatus={
          randomDraftForkWarning ? (
            <Alert tone="info" role="status">
              {tDraw('swissDraw.manualForkBanner')}
            </Alert>
          ) : placeChangedFooter ? (
            <Alert tone="info" role="status">
              {placeChangedFooter}
            </Alert>
          ) : mutationError ? (
            <MutationError
              error={mutationError}
              structureStages={structureStages}
            />
          ) : null
        }
        footer={
          <>
            <button
              type="button"
              className="ds-btn ds-btn--secondary"
              disabled={pending || discardOpen}
              onClick={() => requestDiscardClose(pending)}
            >
              <CloseIcon size="sm" />
              {tCommon('cancel')}
            </button>
            <button
              type="button"
              className="ds-btn ds-btn--primary"
              disabled={pending || !canSave}
              onClick={() => {
                setPlaceChangedFooter(null);
                saveMutation.mutate();
              }}
            >
              {saveMutation.isPending ? (
                <PendingLabel>{t('manualPlacement.saving')}</PendingLabel>
              ) : (
                <>
                  <CheckIcon size="sm" />
                  {t('manualPlacement.save')}
                </>
              )}
            </button>
          </>
        }
      >
        <div className="structure-manual-placement structure-swiss-manual-placement">
          <p
            id={liveAnnouncerId}
            className="ds-visually-hidden"
            aria-live="polite"
          >
            {liveNote}
          </p>

          <div className="structure-manual-placement__field">
            <StructureManualPlacementSectionHead
              label={tDraw('swissDraw.caseLabel')}
            />
            <div
              className="structure-swiss-manual-placement__cases ds-scroll-safe"
              role="radiogroup"
              aria-label={tDraw('swissDraw.caseLabel')}
            >
              {cases.map((item) => (
                <ChoiceTile
                  key={item.caseKey}
                  label={item.label}
                  description={
                    item.entryId
                      ? entryById.get(item.entryId)?.displayName ??
                        tCommon('unknownEntry')
                      : tDraw('swissDraw.emptyCase')
                  }
                  layout="inline"
                  role="radio"
                  selected={caseKey === item.caseKey}
                  disabled={pending}
                  onChange={(next) => {
                    if (pending || !next) {
                      return;
                    }
                    const occupant = item.entryId;
                    setCaseKey(item.caseKey);
                    setEntryId(occupant);
                    setExpectedEntryId(occupant);
                    setPlaceChangedFooter(null);
                    saveMutation.reset();
                  }}
                />
              ))}
            </div>
          </div>

          <div className="structure-manual-placement__field structure-manual-placement__field--fill">
            <StructureManualPlacementSectionHead
              label={t('manualPlacement.teamLabel')}
              toolbar={
                <button
                  type="button"
                  className="ds-btn ds-btn--destructive ds-btn--sm structure-composition__select-all"
                  disabled={entryId == null || pending}
                  aria-label={t('groupPlacement.removeAll')}
                  onClick={() => {
                    setEntryId(null);
                    setLiveNote(t('manualPlacement.selectionCleared'));
                    saveMutation.reset();
                    focusTeamList();
                  }}
                >
                  <CloseIcon size="sm" />
                  {t('groupPlacement.removeAll')}
                </button>
              }
            />
            {teamChoices.length === 0 && !baselineEntryId ? (
              <EmptyState
                variant="idle"
                icon={<EmptySelectionIcon size="lg" />}
                title={t('manualPlacement.emptyPoolTitle')}
              >
                {t('manualPlacement.emptyPool')}
              </EmptyState>
            ) : (
              <div
                ref={teamsListRef}
                className="structure-manual-placement__teams ds-scroll-safe"
                role="radiogroup"
                aria-label={t('manualPlacement.teamLabel')}
              >
                {teamChoices.map((team) => {
                  const selected = entryId === team.entryId;
                  const elsewhere = team.placedElsewhere;
                  return (
                    <ChoiceTile
                      key={team.entryId}
                      label={team.displayName}
                      description={
                        elsewhere
                          ? tDraw('swissDraw.placedOnCaseHint', {
                              place: elsewhere,
                            })
                          : undefined
                      }
                      layout="inline"
                      reserveSelectionMark
                      leading={
                        <TeamCrest
                          name={team.displayName}
                          logoMediaId={team.logoMediaId}
                          primaryColor={team.primaryColor}
                          size="sm"
                        />
                      }
                      role="radio"
                      selected={selected}
                      disabled={pending}
                      unavailable={elsewhere != null && !selected}
                      onChange={(next) => {
                        if (pending || elsewhere != null) return;
                        setEntryId(next ? team.entryId : null);
                        saveMutation.reset();
                      }}
                    />
                  );
                })}
              </div>
            )}
          </div>
        </div>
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