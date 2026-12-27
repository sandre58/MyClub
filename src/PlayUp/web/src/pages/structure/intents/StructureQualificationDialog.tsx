// -----------------------------------------------------------------------
// Qualifications dialog — authoring Intentions (Population | Place Auto).
// UX Place = Placement destination picker (Slot | Group).
// -----------------------------------------------------------------------

import {
  useMutation,
  useQueries,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  fetchStageSchematic,
  replaceStageQualificationRules,
} from '../../../api';
import { Alert } from '@myclub/design-system';
import { ConfirmDialog } from '@myclub/design-system';
import { Dialog } from '@myclub/design-system';
import { Tooltip } from '@myclub/design-system';
import { ToastToneIcon } from '@myclub/design-system';
import {
  CheckIcon,
  EmptySelectionIcon,
  GroupsFormatIcon,
  OverviewAttentionIcon,
  PlusIcon,
  StandingRulesIcon,
  StructureIcon,
  StructureIssueIcon,
  SwissFormatIcon,
  TrashIcon,
} from '../../../playup-ui/icons/contentIcons';
import {
  ChevronDownIcon,
  CloseIcon,
} from '../../../playup-ui/icons/shellIcons';
import { useClearMutationsOnOpen } from '@myclub/design-system';
import { useOpenEdge, useSyncWhen } from '@myclub/design-system';
import { useDiscardConfirm } from '@myclub/design-system';
import { queryKeys } from '../../../queryKeys';
import type {
  QualificationIntentSourceKind,
  SchematicCase,
  StageSchematic,
  StructureStageHubSummary,
  StructureView,
} from '../../../types';
import {
  groupDeclaredCapacity,
  type QualificationGroupCapacity,
} from '../../../model/structure/composition/groupCapacities';
import {
  EmptyState,
  LoadingState,
  MutationError,
  PendingLabel,
} from '../../../ui';
import { persistentStructureMutationSotHref } from '../../../persistentStructureMutationSot';
import { StructureQualificationIntentEditor } from './StructureQualificationIntentEditor';
import { invalidateAfterQualificationRulesReplace } from '../shared/structureInvalidation';
import { sortiesAvalPeerStages } from '../../../model/structure/intents/structureSortiesDestinations';
import {
  buildOpeningSwissGrainMap,
  isMissingDestinationStage,
  type SwissDestinationGrain,
} from '../../../model/structure/intents/structureSortiesDestination';
import { areProgressionPlacesLabeled } from '../../../model/structure/draw/structurePlaceLabel';
import { expectedPopulationWithQualDraft } from '../../../model/structure/composition/structurePopulationVolume';
import { resolveDestinationMeterCapacity } from '../../../model/structure/composition/structurePlaces';
import { structureIssuePresentation } from '../../../shell/functionalProblemPresentation';
import { findStructureIssueProblem } from '../../../model/problems/organizerProblemRead';
import {
  countUnmappedPlaceSlots,
  emptyQualIntent,
  expandOccurrences,
  hasAnyDuplicateSourceOccurrence,
  hasDuplicateSourceOccurrence,
  incompleteIntentReason,
  intentFromApi,
  isIntentComplete,
  placeMapKeys,
  serializeIntents,
  summarizeIntentWho,
  syncPlaceSlotKeys,
  toApiIntent,
  applyDestinationToDraft,
  isFormOnlyDestination,
  normalizeFormOnlyDestinationDraft,
  type QualIntentDraft,
} from '../../../model/structure/intents/structureQualificationDraft';

type StructureQualificationDialogProps = {
  data: StructureView;
  stage: StructureStageHubSummary;
  open: boolean;
  onClose: () => void;
  /**
   * When set, dialog was opened from this destination phase Population
   * (ownership stays on `stage` = source).
   */
  openedFromDestinationStageId?: string | null;
};

function listGroupsFromSchematic(
  cases: SchematicCase[],
): QualificationGroupCapacity[] {
  const map = new Map<string, string>();
  const order: string[] = [];
  for (const item of cases) {
    const id = item.formPosition.groupId?.trim();
    if (!id) continue;
    const name = item.formPosition.groupName?.trim() || id;
    if (!map.has(id)) {
      map.set(id, name);
      order.push(id);
    }
  }
  return order.map((id) => ({
    id,
    name: map.get(id)!,
    capacity: groupDeclaredCapacity(cases, id),
  }));
}

function scopeKindIcon(
  kind: QualificationIntentSourceKind,
  size: 'sm' | 'md' | 'lg' = 'sm',
) {
  switch (kind) {
    case 'AcrossGroups':
      return <SwissFormatIcon size={size} />;
    case 'Overall':
      return <StandingRulesIcon size={size} />;
    case 'EachGroup':
    case 'SingleGroup':
    default:
      return <GroupsFormatIcon size={size} />;
  }
}

export function StructureQualificationDialog({
  data,
  stage,
  open,
  onClose,
  openedFromDestinationStageId = null,
}: StructureQualificationDialogProps) {
  const { t, i18n } = useTranslation('structure');
  const { t: tCommon } = useTranslation('common');
  const { t: tReg } = useTranslation('regulation');
  const queryClient = useQueryClient();
  const locale = i18n.language ?? 'fr';

  /** Inter-Stage downstream only — self / upstream excluded (Sorties ownership). */
  const peerStages = useMemo(
    () => sortiesAvalPeerStages(data.stages, stage.stageId),
    [data.stages, stage.stageId],
  );
  const contextDestinationId = openedFromDestinationStageId?.trim() || '';
  const defaultDest =
    (contextDestinationId &&
    peerStages.some((peer) => peer.stageId === contextDestinationId)
      ? contextDestinationId
      : null) ??
    peerStages[0]?.stageId ??
    '';
  const stageNameById = useMemo(
    () => new Map(data.stages.map((s) => [s.stageId, s.name])),
    [data.stages],
  );
  const stageById = useMemo(
    () => new Map(data.stages.map((s) => [s.stageId, s])),
    [data.stages],
  );

  const [intents, setIntents] = useState<QualIntentDraft[]>([]);
  const [baselineSerialized, setBaselineSerialized] = useState('');
  const [openingSwissGrains, setOpeningSwissGrains] = useState<
    Map<string, SwissDestinationGrain>
  >(() => new Map());
  const [expandedId, setExpandedId] = useState<string | null>(null);
  /** False until source schematic has settled for this open session. */
  const [sessionReady, setSessionReady] = useState(false);

  const sourceSchematicQuery = useQuery({
    queryKey: queryKeys.stages.schematic(stage.stageId),
    queryFn: () => fetchStageSchematic(stage.stageId),
    enabled: open,
  });

  const groups = useMemo(
    () => listGroupsFromSchematic(sourceSchematicQuery.data?.cases ?? []),
    [sourceSchematicQuery.data?.cases],
  );
  const hasGroups = groups.length > 0;

  const dirty =
    sessionReady && serializeIntents(intents, groups) !== baselineSerialized;
  const {
    discardOpen,
    requestClose: requestDiscardClose,
    cancelDiscard,
    confirmDiscard,
    resetDiscard,
  } = useDiscardConfirm(dirty, onClose);

  const peerSchematicQueries = useQueries({
    queries: peerStages.map((peer) => ({
      queryKey: queryKeys.stages.schematic(peer.stageId),
      queryFn: () => fetchStageSchematic(peer.stageId),
      enabled: open && peerStages.length > 0,
    })),
  });

  const destinationSchematicById = useMemo(() => {
    const map = new Map<string, StageSchematic | undefined>();
    peerStages.forEach((peer, index) => {
      map.set(peer.stageId, peerSchematicQueries[index]?.data);
    });
    return map;
  }, [peerSchematicQueries, peerStages]);

  function placesLabeledFor(intent: QualIntentDraft): boolean {
    if (intent.targetKind !== 'place') return true;
    if (intent.destinationForm) return true;
    const destId = intent.destinationStageId.trim();
    if (!destId) return true;
    const peer = stageById.get(destId);
    if (isFormOnlyDestination(peer?.formatKind)) return true;
    const peerIndex = peerStages.findIndex((p) => p.stageId === destId);
    if (peerIndex >= 0 && peerSchematicQueries[peerIndex]?.isPending) {
      // Still loading — do not block as PlaceUnavailable yet.
      return true;
    }
    return areProgressionPlacesLabeled(destinationSchematicById.get(destId));
  }

  const mutation = useMutation({
    mutationFn: () => {
      const payload = intents.map((intent, index) =>
        toApiIntent(intent, index + 1, groups),
      );
      if (payload.length === 0) {
        return replaceStageQualificationRules(stage.stageId, { clear: true });
      }
      return replaceStageQualificationRules(stage.stageId, {
        intents: payload,
      });
    },
    onSuccess: () => {
      onClose();
      invalidateAfterQualificationRulesReplace(queryClient, data.competitionId);
    },
  });

  useOpenEdge(open, { onOpen: () => setSessionReady(false) });

  useClearMutationsOnOpen(open, mutation);

  const qualificationHydrateKey = [
    stage.stageId,
    sourceSchematicQuery.data !== undefined ? '1' : '0',
    JSON.stringify(stage.qualificationIntents ?? []),
    groups.length,
  ].join('|');

  // Neither a save attempt nor a failed refetch may reset the draft.
  useSyncWhen(
    open && sourceSchematicQuery.data !== undefined,
    qualificationHydrateKey,
    () => {
      const apiIntents = stage.qualificationIntents ?? [];
      const next = apiIntents.map(intentFromApi).map((intent) => {
        const synced = syncPlaceSlotKeys(intent, groups);
        const peer = stageById.get(synced.destinationStageId.trim());
        return normalizeFormOnlyDestinationDraft(synced, peer?.formatKind);
      });
      setIntents(next);
      setBaselineSerialized(serializeIntents(next, groups));
      setOpeningSwissGrains(buildOpeningSwissGrainMap(next, stageById));
      setExpandedId(null);
      setSessionReady(true);
      resetDiscard();
    },
  );

  const entryTotal = useMemo(() => {
    return intents.reduce(
      (sum, intent) => sum + expandOccurrences(intent, groups).length,
      0,
    );
  }, [intents, groups]);

  /** Live draft contribution (Z) per destination — separate from expected Population X. */
  const draftEntriesByDestination = useMemo(() => {
    const map = new Map<string, number>();
    for (const intent of intents) {
      const destId = intent.destinationStageId.trim();
      if (!destId) continue;
      const n = expandOccurrences(intent, groups).length;
      if (n <= 0) continue;
      map.set(destId, (map.get(destId) ?? 0) + n);
    }
    return map;
  }, [intents, groups]);

  const overCapacityWarnings = useMemo(() => {
    const warnings: {
      stageId: string;
      phase: string;
      count: number;
      capacity: number;
      draft: number;
    }[] = [];
    const destinations = new Set(draftEntriesByDestination.keys());
    for (const peer of peerStages) {
      destinations.add(peer.stageId);
    }
    for (const stageId of destinations) {
      const dest = stageById.get(stageId);
      if (!dest) continue;
      const capacity = resolveDestinationMeterCapacity(dest);
      if (capacity == null) continue;
      const draft = draftEntriesByDestination.get(stageId) ?? 0;
      const expected = expectedPopulationWithQualDraft({
        data,
        destination: dest,
        sourceStageId: stage.stageId,
        draftQualVolume: draft,
      });
      if (expected <= capacity) continue;
      warnings.push({
        stageId,
        phase: dest.name,
        count: expected,
        capacity,
        draft,
      });
    }
    return warnings;
  }, [data, draftEntriesByDestination, peerStages, stage.stageId, stageById]);

  const intentCount = intents.length;

  const missingDestinationCount = useMemo(
    () =>
      intents.filter((intent) =>
        isMissingDestinationStage(intent.destinationStageId, stageById),
      ).length,
    [intents, stageById],
  );

  const hostDanglingEcho = useMemo(() => {
    const codes = (stage.structureIssues ?? []).filter(
      (code) =>
        code === 'DanglingQualificationTarget' ||
        code === 'MissingQualificationDestinationSlot' ||
        code === 'MissingQualificationDestinationGroup' ||
        code === 'MissingQualificationSourceGroup',
    );
    return [...new Set(codes)].map((code) =>
      t(
        structureIssuePresentation({
          code,
          competitionId: data.competitionId,
          stageId: stage.stageId,
          problem: findStructureIssueProblem(stage, code),
        }).titleKey,
        { defaultValue: code },
      ),
    );
  }, [data.competitionId, stage, t]);

  const intentsComplete =
    sessionReady &&
    intents.every((intent) =>
      isIntentComplete(intent, groups, placesLabeledFor(intent), intents),
    );

  const canSave = !mutation.isPending && intentsComplete;

  const unmappedPlaceSlots = useMemo(
    () => (sessionReady ? countUnmappedPlaceSlots(intents, groups) : 0),
    [intents, groups, sessionReady],
  );

  const hasDuplicatePlaceTarget =
    sessionReady &&
    intents.some(
      (intent) =>
        incompleteIntentReason(
          intent,
          groups,
          placesLabeledFor(intent),
          intents,
        ) === 'DuplicatePlace',
    );

  const firstIncompleteReason = (() => {
    if (!sessionReady) return null;
    for (const intent of intents) {
      const reason = incompleteIntentReason(
        intent,
        groups,
        placesLabeledFor(intent),
        intents,
      );
      if (reason != null) return reason;
    }
    return null;
  })();

  const saveBlockedReason =
    !sessionReady || mutation.isPending || mutation.isSuccess
      ? null
      : unmappedPlaceSlots > 0
        ? t('qualification.saveBlockedUnmappedPlaces', {
            count: unmappedPlaceSlots,
          })
        : hasDuplicatePlaceTarget
          ? t('qualification.saveBlockedDuplicatePlace')
          : firstIncompleteReason != null
            ? t(`qualification.incompleteHint${firstIncompleteReason}`)
            : null;

  const hasDuplicateSources = useMemo(
    () => hasAnyDuplicateSourceOccurrence(intents, groups),
    [intents, groups],
  );

  function requestClose() {
    requestDiscardClose(mutation.isPending);
  }

  function toggleRow(intent: QualIntentDraft) {
    setExpandedId((prev) => (prev === intent.id ? null : intent.id));
  }

  function addIntent() {
    const peer = stageById.get(defaultDest);
    const next = applyDestinationToDraft(
      emptyQualIntent(defaultDest),
      defaultDest,
      peer?.formatKind,
    );
    if (!hasGroups) next.sourceKind = 'Overall';
    setIntents((prev) => [...prev, next]);
    setExpandedId(next.id);
  }

  function removeIntent(id: string) {
    setIntents((prev) => prev.filter((i) => i.id !== id));
    setExpandedId((prev) => (prev === id ? null : prev));
  }

  function updateIntent(next: QualIntentDraft) {
    setIntents((prev) =>
      prev.map((i) => (i.id === next.id ? syncPlaceSlotKeys(next, groups) : i)),
    );
  }

  const contextDestinationName = contextDestinationId
    ? (stageNameById.get(contextDestinationId) ?? contextDestinationId)
    : null;

  return (
    <>
      <Dialog
        open={open}
        onClose={requestClose}
        title={t('qualification.title', { phase: stage.name })}
        description={
          contextDestinationName
            ? t('qualification.hintFromDestination', { source: stage.name })
            : t('qualification.hint')
        }
        size="lg"
        closeLabel={tCommon('close')}
        closeDisabled={mutation.isPending || discardOpen}
        trapFocus={!discardOpen}
        footerStatus={
          mutation.isError ||
          overCapacityWarnings.length > 0 ||
          hasDuplicateSources ||
          saveBlockedReason ? (
            <>
              {mutation.isError ? (
                <MutationError
                  error={mutation.error}
                  structureStages={data.stages}
                  sotHref={persistentStructureMutationSotHref(
                    mutation.error,
                    data.competitionId,
                  )}
                />
              ) : null}
              {saveBlockedReason ? (
                <Alert tone="danger" role="alert">
                  <p className="structure-qualification__hint-line">
                    {saveBlockedReason}
                  </p>
                </Alert>
              ) : null}
              {hasDuplicateSources ? (
                <Alert tone="warning" role="status">
                  <p className="structure-qualification__hint-line">
                    {t('qualification.duplicateWarning')}
                  </p>
                </Alert>
              ) : null}
              {overCapacityWarnings.length > 0 ? (
                <Alert tone="warning" role="status">
                  {overCapacityWarnings.map((warning) => (
                    <p
                      key={warning.stageId}
                      className="structure-qualification__hint-line"
                    >
                      {t('qualification.overCapacityWarning', {
                        count: warning.count,
                        capacity: warning.capacity,
                        phase: warning.phase,
                        draft: warning.draft,
                      })}
                    </p>
                  ))}
                </Alert>
              ) : null}
            </>
          ) : null
        }
        footer={
          <>
            <button
              type="button"
              className="ds-btn ds-btn--secondary"
              disabled={mutation.isPending || discardOpen}
              onClick={requestClose}
            >
              <CloseIcon size="sm" />
              {tCommon('cancel')}
            </button>
            <button
              type="button"
              className="ds-btn ds-btn--primary"
              disabled={!canSave || !dirty}
              onClick={() => mutation.mutate()}
            >
              {mutation.isPending ? (
                <PendingLabel>{t('qualification.saving')}</PendingLabel>
              ) : (
                <>
                  <CheckIcon size="sm" />
                  {t('qualification.save')}
                </>
              )}
            </button>
          </>
        }
      >
        <div className="structure-qualification">
          <div className="structure-qualification__summary" aria-live="polite">
            <div className="structure-qualification__facts">
              <div className="structure-qualification__fact structure-qualification__fact--secondary">
                <span className="structure-qualification__fact-value">
                  {sessionReady ? intentCount : '—'}
                </span>
                <span className="structure-qualification__fact-label">
                  {t('qualification.factIntents', { count: intentCount })}
                </span>
              </div>
              <span
                className="structure-qualification__fact-rule"
                aria-hidden="true"
              />
              <div className="structure-qualification__fact structure-qualification__fact--primary">
                <span className="structure-qualification__fact-value">
                  {sessionReady ? entryTotal : '—'}
                </span>
                <span className="structure-qualification__fact-label">
                  {t('qualification.factEntries', { count: entryTotal })}
                </span>
              </div>
            </div>
            <button
              type="button"
              className="ds-btn ds-btn--primary"
              disabled={
                !sessionReady || peerStages.length === 0 || mutation.isPending
              }
              onClick={addIntent}
            >
              <PlusIcon size="sm" />
              <span>{t('qualification.add')}</span>
            </button>
          </div>

          {sessionReady &&
          (missingDestinationCount > 0 || hostDanglingEcho.length > 0) ? (
            <Alert tone="danger" role="status">
              {missingDestinationCount > 0 ? (
                <p className="structure-qualification__hint-line">
                  {t('qualification.missingDestinationsAlert', {
                    count: missingDestinationCount,
                  })}
                </p>
              ) : null}
              {hostDanglingEcho.length > 0 ? (
                <p
                  className={
                    missingDestinationCount > 0
                      ? 'structure-qualification__hint-line structure-qualification__hint-echo'
                      : 'structure-qualification__hint-line'
                  }
                >
                  {hostDanglingEcho.join(' · ')}
                </p>
              ) : null}
            </Alert>
          ) : null}

          {!sessionReady ? (
            sourceSchematicQuery.isError ? (
              <MutationError
                error={sourceSchematicQuery.error}
                structureStages={data.stages}
              />
            ) : (
              <LoadingState size="region" />
            )
          ) : peerStages.length === 0 ? (
            <EmptyState
              variant="idle"
              icon={<StructureIcon size="lg" />}
              title={t('qualification.emptyNoPeerTitle')}
            >
              {t('qualification.emptyNoPeerBody')}
            </EmptyState>
          ) : intents.length === 0 ? (
            <EmptyState
              variant="idle"
              icon={<EmptySelectionIcon size="lg" />}
              title={t('qualification.emptyTitle')}
            >
              {t('qualification.emptyBody')}
            </EmptyState>
          ) : (
            <ul className="structure-qualification__list ds-scroll-safe">
              {intents.map((intent) => {
                const isExpanded = expandedId === intent.id;
                const who =
                  summarizeIntentWho(intent, locale, t) ||
                  t('qualification.newPath');
                const destId = intent.destinationStageId.trim();
                const missingDest = isMissingDestinationStage(
                  destId,
                  stageById,
                );
                const destName = missingDest
                  ? t('qualification.missingDestinationPhase')
                  : (stageNameById.get(destId) ?? destId);
                const occCount = expandOccurrences(intent, groups).length;
                const filledSlots = (
                  placeMapKeys(intent)?.keys ?? intent.destinationSlotKeys
                ).filter((k) => k.trim());
                // Form-only Champ/Swiss: no slot map — never show filled/count "0/N places"
                // (that string is Cup/Groups Place mapping progress, not destination occupancy).
                const where =
                  intent.targetKind === 'place' &&
                  intent.destinationForm &&
                  destId
                    ? occCount > 0
                      ? t('qualification.summary.whereCount', {
                          phase: destName,
                          count: occCount,
                        })
                      : `→ ${destName}`
                    : intent.targetKind === 'place' && destId
                      ? t('qualification.summary.wherePlaceMapped', {
                          phase: destName,
                          filled: filledSlots.length,
                          count: occCount,
                        })
                      : intent.targetKind === 'place'
                        ? t('qualification.summary.wherePlaceFallback')
                        : destId && occCount > 0
                          ? t('qualification.summary.whereCount', {
                              phase: destName,
                              count: occCount,
                            })
                          : missingDest
                            ? `→ ${destName}`
                            : null;
                const incompleteReason = incompleteIntentReason(
                  intent,
                  groups,
                  placesLabeledFor(intent),
                  intents,
                );
                const statusMessage =
                  incompleteReason == null
                    ? null
                    : t(`qualification.incompleteHint${incompleteReason}`);
                const sourceDuplicate = hasDuplicateSourceOccurrence(
                  intent,
                  intents,
                  groups,
                );

                return (
                  <li key={intent.id} className="structure-qualification__item">
                    <div
                      className={[
                        'structure-qualification__tile',
                        'ds-selectable-tile',
                        missingDest
                          ? 'structure-qualification__tile--missing-dest'
                          : null,
                      ]
                        .filter(Boolean)
                        .join(' ')}
                      data-selected={isExpanded ? 'true' : 'false'}
                    >
                      <div className="structure-qualification__hit">
                        <button
                          type="button"
                          className="structure-qualification__row"
                          onClick={() => toggleRow(intent)}
                          aria-expanded={isExpanded}
                        >
                          <span
                            className="structure-qualification__scope-icon"
                            aria-hidden="true"
                          >
                            {scopeKindIcon(intent.sourceKind, 'lg')}
                          </span>
                          <span className="structure-qualification__copy">
                            <span className="structure-qualification__who-row">
                              {missingDest ? (
                                <Tooltip
                                  content={t(
                                    'qualification.missingDestinationTooltip',
                                    { id: destId },
                                  )}
                                >
                                  <span
                                    className="structure-qualification__blocking-mark"
                                    aria-hidden="true"
                                  >
                                    <StructureIssueIcon size="sm" />
                                  </span>
                                </Tooltip>
                              ) : incompleteReason != null && statusMessage ? (
                                <Tooltip content={statusMessage}>
                                  <span
                                    className="structure-qualification__blocking-mark"
                                    aria-hidden="true"
                                  >
                                    <ToastToneIcon tone="attention" size="sm" />
                                  </span>
                                </Tooltip>
                              ) : null}
                              {sourceDuplicate ? (
                                <Tooltip
                                  content={t('qualification.duplicateTooltip')}
                                >
                                  <span
                                    className="structure-qualification__dup-mark"
                                    aria-hidden="true"
                                  >
                                    <OverviewAttentionIcon size="sm" />
                                  </span>
                                </Tooltip>
                              ) : null}
                              <span className="structure-qualification__who">
                                {who}
                              </span>
                            </span>
                            {where ? (
                              <span
                                className={[
                                  'structure-qualification__where',
                                  missingDest
                                    ? 'structure-qualification__where--missing'
                                    : null,
                                ]
                                  .filter(Boolean)
                                  .join(' ')}
                              >
                                {where}
                              </span>
                            ) : null}
                          </span>
                          <span
                            className={[
                              'structure-qualification__chevron',
                              isExpanded
                                ? 'structure-qualification__chevron--open'
                                : null,
                            ]
                              .filter(Boolean)
                              .join(' ')}
                            aria-hidden="true"
                          >
                            <ChevronDownIcon size="sm" />
                          </span>
                        </button>
                        <button
                          type="button"
                          className="ds-btn ds-btn--ghost ds-btn--destructive ds-icon-button structure-qualification__trash"
                          aria-label={t('qualification.remove')}
                          disabled={mutation.isPending}
                          onClick={(event) => {
                            event.stopPropagation();
                            removeIntent(intent.id);
                          }}
                        >
                          <TrashIcon size="sm" />
                        </button>
                      </div>

                      {isExpanded ? (
                        <div className="structure-qualification__panel">
                          <StructureQualificationIntentEditor
                            draft={intent}
                            data={data}
                            sourceStageId={stage.stageId}
                            groups={groups}
                            hasGroups={hasGroups}
                            peerStages={peerStages}
                            draftEntriesByDestination={
                              draftEntriesByDestination
                            }
                            locale={locale}
                            openingSwissGrain={
                              openingSwissGrains.get(intent.id) ?? null
                            }
                            onChange={updateIntent}
                          />
                        </div>
                      ) : null}
                    </div>
                  </li>
                );
              })}
            </ul>
          )}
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
        onCancel={cancelDiscard}
        onConfirm={confirmDiscard}
      />
    </>
  );
}
