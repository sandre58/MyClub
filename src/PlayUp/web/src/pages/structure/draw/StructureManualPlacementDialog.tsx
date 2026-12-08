// -----------------------------------------------------------------------
// Manual Cup placement — DirectAssignment dialog (Structure).
// -----------------------------------------------------------------------

import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useId, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { assignEntryToSlot, clearSlotAssignment } from '../../../api';
import { ApiError } from '../../../api';
import { Alert } from '../../../design-system/components/Alert';
import { ChoiceTile } from '../../../design-system/components/ChoiceTile';
import { ConfirmDialog } from '../../../design-system/components/ConfirmDialog';
import { Dialog } from '../../../design-system/components/Dialog';
import { useOpenEdge, useSyncWhen } from '../../../design-system/useRenderSync';
import {
  CheckIcon,
  DrawPendingIcon,
  EmptySelectionIcon,
  PersonIcon,
} from '../../../design-system/icons/contentIcons';
import { CloseIcon } from '../../../design-system/icons/shellIcons';
import { TeamCrest } from '../../../design-system/TeamCrest';
import { useClearMutationsOnOpen } from '../../../design-system/useClearMutationsOnOpen';
import { useDiscardConfirm } from '../../../design-system/useDiscardConfirm';
import type {
  SchematicCase,
  StructureEntry,
  StructureStageHubSummary,
} from '../../../types';
import { EmptyState, MutationError, PendingLabel } from '../../../ui';
import {
  listCupManualPlaces,
  occupiedCupPlaceLabel,
  occupiedEntryIds,
  type ManualPlaceMode,
} from './manualPlacementUi';
import { scheduleStructureRefresh } from '../structureInvalidation';
import { StructureManualPlacementSectionHead } from './StructureManualPlacementSectionHead';

type StructureManualPlacementDialogProps = {
  open: boolean;
  onClose: () => void;
  competitionId: string;
  stage: StructureStageHubSummary;
  entries: StructureEntry[];
  cases: SchematicCase[];
  structureStages: readonly StructureStageHubSummary[];
  /** Cup slot from schematic click or operational menu. */
  initialSlotKey: string;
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

export function StructureManualPlacementDialog({
  open,
  onClose,
  competitionId,
  stage,
  entries,
  cases,
  structureStages,
  initialSlotKey,
}: StructureManualPlacementDialogProps) {
  const { t } = useTranslation('structure');
  const { t: tCommon } = useTranslation('common');
  const { t: tReg } = useTranslation('regulation');
  const queryClient = useQueryClient();
  const liveAnnouncerId = useId();
  const teamsListRef = useRef<HTMLDivElement>(null);

  const places = useMemo(
    () => listCupManualPlaces(cases, structureStages),
    [cases, structureStages],
  );
  const [slotKey, setSlotKey] = useState<string | null>(null);
  const [entryId, setEntryId] = useState<string | null>(null);
  const [expectedEntryId, setExpectedEntryId] = useState<string | null>(null);
  const [placeChangedFooter, setPlaceChangedFooter] = useState<string | null>(
    null,
  );
  const [liveNote, setLiveNote] = useState<string | null>(null);
  const [teamFocusRestoreEpoch, setTeamFocusRestoreEpoch] = useState(0);
  const seededSlotKeyRef = useRef<string | null>(null);
  const lastHubOccupantRef = useRef<string | null | undefined>(undefined);

  const selectedPlace = places.find((p) => p.slotKey === slotKey) ?? null;
  const mode: ManualPlaceMode | null = selectedPlace?.mode ?? null;
  const isBlocked =
    mode === 'qualProg' || mode === 'draw' || mode === 'unavailable';
  const canEdit = mode === 'editable';

  const baselineEntryId =
    selectedPlace?.mode === 'editable' ? selectedPlace.entryId : null;
  const dirty =
    canEdit &&
    slotKey != null &&
    (entryId ?? null) !== (baselineEntryId ?? null);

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
  };

  const openSeedKey = open ? initialSlotKey.trim() : '';

  useOpenEdge(open, {
    onClose: () => {
      seededSlotKeyRef.current = null;
      lastHubOccupantRef.current = undefined;
    },
  });

  useSyncWhen(open, openSeedKey, () => {
    const preferred = initialSlotKey.trim();
    seededSlotKeyRef.current = preferred;
    setSlotKey(preferred);
    const place = places.find((item) => item.slotKey === preferred);
    const occupant = place?.mode === 'editable' ? place.entryId : null;
    setEntryId(occupant);
    setExpectedEntryId(occupant);
    setPlaceChangedFooter(null);
    lastHubOccupantRef.current = undefined;
  });

  const hubOccupantKey = useMemo(() => {
    if (!open || slotKey == null) {
      return '';
    }
    const place = places.find((item) => item.slotKey === slotKey);
    return `${slotKey}\0${place?.entryId ?? ''}\0${place?.mode ?? ''}`;
  }, [open, slotKey, places]);

  useSyncWhen(open && slotKey != null, hubOccupantKey, () => {
    if (slotKey !== seededSlotKeyRef.current) {
      return;
    }
    const place = places.find((item) => item.slotKey === slotKey);
    const occupant = place?.entryId ?? null;
    const previous = lastHubOccupantRef.current;
    if (previous !== undefined && previous === occupant) {
      return;
    }
    lastHubOccupantRef.current = occupant;
    if (previous === undefined) {
      return;
    }
    setExpectedEntryId(occupant);
    if (place?.mode === 'editable') {
      setEntryId(occupant);
    }
    setPlaceChangedFooter(t('manualPlacement.placeChanged'));
  });

  const occupied = useMemo(
    () => occupiedEntryIds(places, slotKey),
    [places, slotKey],
  );

  const entryById = useMemo(() => {
    const map = new Map<string, StructureEntry>();
    for (const entry of entries) {
      map.set(entry.entryId, entry);
    }
    return map;
  }, [entries]);

  const teamChoices = useMemo((): TeamChoice[] => {
    const pool = new Set(compositionPoolIds(stage));
    const choices: TeamChoice[] = [];
    for (const id of pool) {
      const elsewhere = occupiedCupPlaceLabel(places, id, slotKey);
      if (elsewhere) {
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
        continue;
      }
      if (occupied.has(id) && id !== entryId) continue;
      const entry = entryById.get(id);
      choices.push({
        entryId: id,
        displayName:
          entry?.displayName?.trim() ||
          entry?.shortName?.trim() ||
          t('manualPlacement.unknownTeam'),
        logoMediaId: entry?.logoMediaId,
        primaryColor: entry?.primaryColor,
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
  }, [stage, occupied, entryId, entryById, places, slotKey, t]);

  const saveMutation = useMutation({
    mutationFn: async () => {
      if (!slotKey) {
        throw new Error('missing selection');
      }
      if (entryId) {
        await assignEntryToSlot(
          stage.stageId,
          slotKey,
          entryId,
          expectedEntryId,
        );
        return;
      }
      await clearSlotAssignment(stage.stageId, slotKey, expectedEntryId);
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

  function dismissPlaceChangedFooter() {
    setPlaceChangedFooter(null);
  }

  function requestClose() {
    dismissPlaceChangedFooter();
    requestDiscardClose(pending);
  }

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

  const blockedEmpty =
    mode === 'qualProg'
      ? {
          title: t('manualPlacement.blockedQualProgTitle'),
          body: t('manualPlacement.blockedQualProg'),
          icon: <PersonIcon size="lg" />,
        }
      : mode === 'draw'
        ? {
            title: t('manualPlacement.blockedDrawTitle'),
            body: t('manualPlacement.blockedDraw'),
            icon: <DrawPendingIcon size="lg" />,
          }
        : mode === 'unavailable'
          ? {
              title: t('manualPlacement.blockedUnavailableTitle'),
              body: t('manualPlacement.blockedUnavailable'),
              icon: <EmptySelectionIcon size="lg" />,
            }
          : null;

  const canSave = canEdit && dirty;
  const cupTargetLabel = selectedPlace?.label ?? slotKey ?? '';

  const cupCheckedCount = canEdit && entryId != null ? 1 : 0;
  const cupStatsTone = cupCheckedCount === 1 ? 'success' : 'attention';

  return (
    <>
      <Dialog
        open={open}
        onClose={requestClose}
        title={t('manualPlacement.placementTitle', {
          phase: stage.name,
          target: cupTargetLabel,
        })}
        description={t('manualPlacement.lead')}
        size="md"
        closeLabel={tCommon('close')}
        closeDisabled={pending || discardOpen}
        trapFocus={!discardOpen}
        footerStatus={
          placeChangedFooter ? (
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
              onClick={requestClose}
            >
              <CloseIcon size="sm" />
              {tCommon('cancel')}
            </button>
            {canEdit ? (
              <button
                type="button"
                className="ds-btn ds-btn--primary"
                disabled={pending || !canSave}
                onClick={() => {
                  dismissPlaceChangedFooter();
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
            ) : null}
          </>
        }
      >
        <div className="structure-manual-placement">
          <p
            id={liveAnnouncerId}
            className="ds-visually-hidden"
            aria-live="polite"
          >
            {liveNote}
          </p>
          {canEdit ? (
            <div
              className="structure-qualification__facts structure-manual-placement__facts"
              data-tone={cupStatsTone}
              aria-live="polite"
            >
              <span
                className="structure-qualification__fact structure-qualification__fact--secondary"
                data-fact="places"
              >
                <span className="structure-qualification__fact-value">1</span>
                <span className="structure-qualification__fact-label">
                  {t('groupPlacement.factPlaces', { count: 1 })}
                </span>
              </span>
              <span
                className="structure-qualification__fact-rule"
                aria-hidden="true"
              />
              <span
                className="structure-qualification__fact structure-qualification__fact--primary"
                data-fact="occupied"
              >
                <span className="structure-qualification__fact-value">
                  {cupCheckedCount}
                </span>
                <span className="structure-qualification__fact-label">
                  {t('groupPlacement.factOccupied', { count: cupCheckedCount })}
                </span>
              </span>
            </div>
          ) : null}

          <div className="structure-manual-placement__body">
            {isBlocked && blockedEmpty ? (
              <EmptyState
                variant="idle"
                icon={blockedEmpty.icon}
                title={blockedEmpty.title}
              >
                {blockedEmpty.body}
              </EmptyState>
            ) : canEdit ? (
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
                        dismissPlaceChangedFooter();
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
                    tabIndex={-1}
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
                              ? t('manualPlacement.placedOnCupHint', {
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
                          unavailable={elsewhere != null}
                          onChange={(next) => {
                            if (pending || !canEdit || elsewhere) return;
                            dismissPlaceChangedFooter();
                            setEntryId(next ? team.entryId : null);
                            saveMutation.reset();
                          }}
                        />
                      );
                    })}
                  </div>
                )}
              </div>
            ) : null}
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
