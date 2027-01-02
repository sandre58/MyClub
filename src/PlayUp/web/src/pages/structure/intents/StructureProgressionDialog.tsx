// -----------------------------------------------------------------------
// Progression dialog — Intent Round × Outcome → Destination.
// UX Place = Placement destination picker (Slot | Group).
// Place mapping: Expand[i] ↔ destinationSlotKeys[i] XOR destinationGroupIds[i].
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
  fetchStageOverview,
  fetchStageSchematic,
  replaceStageProgressionRules,
} from '../../../api';
import { Alert, Button } from '@myclub/design-system';
import { Tooltip } from '@myclub/design-system';
import { ToastToneIcon } from '@myclub/design-system';
import {
  CupFormatIcon,
  EmptySelectionIcon,
  PlusIcon,
  StructureIcon,
  StructureIssueIcon,
  TrophyIcon,
} from '../../../playup-ui/icons/contentIcons';
import { StructureIntentEditorShell } from './StructureIntentEditorShell';
import { StructureIntentExpandableRow } from './StructureIntentExpandableRow';
import { StructureIntentFiguresBanner } from './StructureIntentFiguresBanner';
import { useClearMutationsOnOpen } from '@myclub/design-system';
import { useOpenEdge } from '@myclub/design-system';
import { useDiscardConfirm } from '@myclub/design-system';
import { queryKeys } from '../../../queryKeys';
import {
  isContentStale,
  isQueryFresh,
  useServerDraft,
} from '../../../shell/useServerDraft';
import type {
  StageBracketPair,
  StageSchematic,
  StructureStageHubSummary,
  StructureView,
} from '../../../types';
import { EmptyState, LoadingState, MutationError } from '../../../ui';
import { persistentStructureMutationSotHref } from '../../../persistentStructureMutationSot';
import {
  StructureProgressionIntentEditor,
  type ProgRoundOption,
} from './StructureProgressionIntentEditor';
import {
  invalidateStructureQueries,
  scheduleStructureRefresh,
} from '../shared/structureInvalidation';
import { sortiesAvalPeerStages } from '../../../model/structure/intents/structureSortiesDestinations';
import {
  buildOpeningSwissGrainMap,
  isMissingDestinationStage,
  type SwissDestinationGrain,
} from '../../../model/structure/intents/structureSortiesDestination';
import { structureIssuePresentation } from '../../../shell/functionalProblemPresentation';
import { findStructureIssueProblem } from '../../../model/problems/organizerProblemRead';
import {
  championshipTerminalRound,
  roundsWithFixtures,
} from '../../../model/structure/intents/structureProgressionChampionshipPath';
import { progressionSourcePairs } from '../../../model/structure/intents/structureProgressionSourcePairs';
import { THIRD_PLACE_ROUND_NUMBER } from '../../../model/structure/schematic/cupTreeShapeHelpers';
import {
  countUnmappedPlaceSlots,
  emptyProgIntent,
  expandContribution,
  expandCount,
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
  type ProgIntentDraft,
} from '../../../model/structure/intents/structureProgressionDraft';
import { areProgressionPlacesLabeled } from '../../../model/structure/draw/structurePlaceLabel';
import { expectedPopulationWithProgDraft } from '../../../model/structure/composition/structurePopulationVolume';
import { resolveDestinationMeterCapacity } from '../../../model/structure/composition/structurePlaces';

type StructureProgressionDialogProps = {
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

const EMPTY_BRACKET_PAIRS: StageBracketPair[] = [];

export function StructureProgressionDialog({
  data,
  stage,
  open,
  onClose,
  openedFromDestinationStageId = null,
}: StructureProgressionDialogProps) {
  const { t } = useTranslation('structure');
  const { t: tCommon } = useTranslation('common');
  const { t: tReg } = useTranslation('regulation');
  const queryClient = useQueryClient();

  const overviewQuery = useQuery({
    queryKey: queryKeys.stages.detail(stage.stageId),
    queryFn: () => fetchStageOverview(stage.stageId),
    enabled: open,
  });
  const sourceSchematicQuery = useQuery({
    queryKey: queryKeys.stages.schematic(stage.stageId),
    queryFn: () => fetchStageSchematic(stage.stageId),
    enabled: open,
  });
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

  const [intents, setIntents] = useState<ProgIntentDraft[]>([]);
  const [baselineSerialized, setBaselineSerialized] = useState('');
  const [openingSwissGrains, setOpeningSwissGrains] = useState<
    Map<string, SwissDestinationGrain>
  >(() => new Map());
  const [expandedId, setExpandedId] = useState<string | null>(null);
  /** False until overview + source schematic have settled for this open session. */
  const [sessionReady, setSessionReady] = useState(false);
  /** Version of the rules the draft was loaded from. */
  const [expectedVersion, setExpectedVersion] = useState('');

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

  function placesLabeledFor(intent: ProgIntentDraft): boolean {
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

  const dirty =
    sessionReady && serializeIntents(intents) !== baselineSerialized;
  const {
    discardOpen,
    requestClose: requestDiscardClose,
    cancelDiscard,
    confirmDiscard,
    resetDiscard,
  } = useDiscardConfirm(dirty, onClose);

  const rounds: ProgRoundOption[] = useMemo(() => {
    return (overviewQuery.data?.rounds ?? [])
      .filter(
        (r) =>
          r.cupTreeRoundNumber == null ||
          r.cupTreeRoundNumber !== THIRD_PLACE_ROUND_NUMBER,
      )
      .map((r) => ({
        id: r.id,
        name: r.name,
        fixtures: r.fixtures,
      }));
  }, [overviewQuery.data?.rounds]);

  const cupTreeRoundNumberByRoundId = useMemo(() => {
    const map = new Map<string, number | null | undefined>();
    for (const round of overviewQuery.data?.rounds ?? []) {
      map.set(round.id, round.cupTreeRoundNumber);
    }
    return map;
  }, [overviewQuery.data?.rounds]);
  const bracketPairs = overviewQuery.data?.bracketPairs ?? EMPTY_BRACKET_PAIRS;
  const hasCupShape = stage.cupShape != null;
  function sourcePairsFor(roundId: string) {
    return progressionSourcePairs(
      bracketPairs,
      hasCupShape,
      cupTreeRoundNumberByRoundId.get(roundId),
    );
  }
  const playableRounds = useMemo(() => roundsWithFixtures(rounds), [rounds]);
  const championshipTerminal = useMemo(
    () =>
      championshipTerminalRound(rounds, {
        cupShape: stage.cupShape ?? null,
        cupTreeRoundNumberByRoundId,
      }),
    [rounds, stage.cupShape, cupTreeRoundNumberByRoundId],
  );
  const championshipTerminalRoundId = championshipTerminal?.id ?? null;
  const roundById = useMemo(
    () => new Map(rounds.map((r) => [r.id, r])),
    [rounds],
  );

  /** Expand preview for a known round: source pairs, else its fixtures. */
  function expandedPathCountFor(round: ProgRoundOption): number {
    const pairs = sourcePairsFor(round.id);
    return hasCupShape || pairs.length > 0
      ? pairs.length
      : round.fixtures.length;
  }

  const mutation = useMutation({
    mutationFn: () => {
      if (intents.length === 0) {
        return replaceStageProgressionRules(stage.stageId, {
          expectedVersion,
          clear: true,
        });
      }
      return replaceStageProgressionRules(stage.stageId, {
        expectedVersion,
        intents: intents.map((draft, index) => toApiIntent(draft, index + 1)),
      });
    },
    onSuccess: () => {
      onClose();
      scheduleStructureRefresh(queryClient, data.competitionId, ['graph']);
    },
    onError: async (error) => {
      if (!isContentStale(error)) {
        return;
      }
      await invalidateStructureQueries(queryClient, data.competitionId, [
        'graph',
      ]);
      // A failed refetch keeps the typed input instead of showing old content.
      if (
        isQueryFresh(
          queryClient,
          queryKeys.competitions.structure(data.competitionId),
        )
      ) {
        reloadDraft();
      }
    },
  });

  useOpenEdge(open, { onOpen: () => setSessionReady(false) });

  useClearMutationsOnOpen(open, mutation);

  const progressionHydrateKey = [
    stage.stageId,
    stage.progressionRulesVersion,
    sourceSchematicQuery.isLoading ? 'loading' : 'ready',
    JSON.stringify(stage.progressionIntents ?? []),
  ].join('|');

  // A save attempt may not reset the draft.
  const reloadDraft = useServerDraft(
    open && !sourceSchematicQuery.isLoading,
    progressionHydrateKey,
    dirty,
    () => {
      const fromIntents = stage.progressionIntents ?? [];
      const next = fromIntents.map((intent) => {
        const synced = syncPlaceSlotKeys(intentFromApi(intent, stage.stageId));
        const peer = stageById.get(synced.destinationStageId.trim());
        return normalizeFormOnlyDestinationDraft(synced, peer?.formatKind);
      });
      setIntents(next);
      setBaselineSerialized(serializeIntents(next));
      setOpeningSwissGrains(buildOpeningSwissGrainMap(next, stageById));
      setExpandedId(null);
      setSessionReady(true);
      setExpectedVersion(stage.progressionRulesVersion ?? '');
      resetDiscard();
    },
  );

  const pathTotal = useMemo(
    () => intents.reduce((sum, intent) => sum + expandContribution(intent), 0),
    [intents],
  );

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
        code === 'DanglingProgressionTarget' ||
        code === 'MissingProgressionDestinationSlot' ||
        code === 'MissingProgressionDestinationGroup' ||
        code === 'DuplicateProgressionRoundOutcome',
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

  const draftEntriesByDestination = useMemo(() => {
    const map = new Map<string, number>();
    for (const intent of intents) {
      const destId = intent.destinationStageId.trim();
      if (!destId) continue;
      map.set(destId, (map.get(destId) ?? 0) + expandContribution(intent));
    }
    return map;
  }, [intents]);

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
      const expected = expectedPopulationWithProgDraft({
        data,
        destination: dest,
        sourceStageId: stage.stageId,
        draftProgVolume: draft,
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

  const canAuthor = peerStages.length > 0;

  const intentsComplete =
    sessionReady &&
    intents.every((intent) =>
      isIntentComplete(
        intent,
        intents,
        placesLabeledFor(intent),
        championshipTerminalRoundId,
      ),
    );

  const canSave = !mutation.isPending && intentsComplete;

  const unmappedPlaceSlots = useMemo(
    () => (sessionReady ? countUnmappedPlaceSlots(intents) : 0),
    [intents, sessionReady],
  );

  const hasDuplicatePlaceTarget =
    sessionReady &&
    intents.some(
      (intent) =>
        incompleteIntentReason(
          intent,
          intents,
          placesLabeledFor(intent),
          championshipTerminalRoundId,
        ) === 'DuplicatePlace',
    );

  const firstIncompleteReason = (() => {
    if (!sessionReady) return null;
    for (const intent of intents) {
      const reason = incompleteIntentReason(
        intent,
        intents,
        placesLabeledFor(intent),
        championshipTerminalRoundId,
      );
      if (reason != null) return reason;
    }
    return null;
  })();

  const saveBlockedReason =
    !sessionReady || mutation.isPending || mutation.isSuccess
      ? null
      : unmappedPlaceSlots > 0
        ? t('progression.saveBlockedUnmappedPlaces', {
            count: unmappedPlaceSlots,
          })
        : hasDuplicatePlaceTarget
          ? t('progression.saveBlockedDuplicatePlace')
          : firstIncompleteReason != null
            ? t(`progression.incompleteHint${firstIncompleteReason}`)
            : null;

  function requestClose() {
    requestDiscardClose(mutation.isPending);
  }

  function toggleRow(intent: ProgIntentDraft) {
    setExpandedId((prev) => (prev === intent.id ? null : intent.id));
  }

  function addIntent() {
    const peer = stageById.get(defaultDest);
    const next = applyDestinationToDraft(
      emptyProgIntent(defaultDest, 'population', intents.length + 1),
      defaultDest,
      peer?.formatKind,
    );
    if (championshipTerminal) {
      next.roundId = championshipTerminal.id;
      next.roundName = championshipTerminal.name;
      next.expandedPathCount = expandedPathCountFor(championshipTerminal);
    }
    setIntents((prev) => [...prev, next]);
    setExpandedId(next.id);
  }

  function removeIntent(id: string) {
    setIntents((prev) => prev.filter((p) => p.id !== id));
    setExpandedId((prev) => (prev === id ? null : prev));
  }

  function updateIntent(next: ProgIntentDraft) {
    setIntents((prev) =>
      prev.map((p) => (p.id === next.id ? syncPlaceSlotKeys(next) : p)),
    );
  }

  const contextDestinationName = contextDestinationId
    ? (stageNameById.get(contextDestinationId) ?? contextDestinationId)
    : null;

  const footerStatus =
    mutation.isError || overCapacityWarnings.length > 0 || saveBlockedReason ? (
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
            <p className="structure-intent-editor__hint-line">
              {saveBlockedReason}
            </p>
          </Alert>
        ) : null}
        {overCapacityWarnings.length > 0 ? (
          <Alert tone="warning" role="status">
            {overCapacityWarnings.map((warning) => (
              <p
                key={warning.stageId}
                className="structure-intent-editor__hint-line"
              >
                {t('progression.overCapacityWarning', {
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
    ) : null;

  return (
    <StructureIntentEditorShell
      open={open}
      onRequestClose={requestClose}
      title={t('progression.title', { phase: stage.name })}
      description={
        contextDestinationName
          ? t('progression.hintFromDestination', { source: stage.name })
          : t('progression.hint')
      }
      closeLabel={tCommon('close')}
      closeDisabled={mutation.isPending || discardOpen}
      discardOpen={discardOpen}
      onDiscardCancel={cancelDiscard}
      onDiscardConfirm={confirmDiscard}
      discardCopy={{
        title: tReg('editor.discardTitle'),
        message: tReg('editor.discardMessage'),
        confirmLabel: tReg('editor.discardConfirm'),
        cancelLabel: tCommon('cancel'),
        closeLabel: tCommon('close'),
      }}
      footerStatus={footerStatus}
      cancelLabel={tCommon('cancel')}
      saveLabel={t('progression.save')}
      savingLabel={t('progression.saving')}
      savePending={mutation.isPending}
      saveDisabled={!canSave}
      saveDirty={dirty}
      onSave={() => mutation.mutate()}
      figuresBanner={
        <StructureIntentFiguresBanner
          facts={[
            {
              value: sessionReady ? intents.length : '—',
              label: t('progression.factRules', { count: intents.length }),
              tone: 'secondary',
            },
            {
              value: sessionReady ? pathTotal : '—',
              label: t('progression.factEntries', { count: pathTotal }),
              tone: 'primary',
            },
          ]}
          addAction={
            <Button
              variant="primary"
              disabled={!sessionReady || !canAuthor || mutation.isPending}
              onClick={addIntent}
              icon={<PlusIcon size="sm" />}
            >
              {t('progression.add')}
            </Button>
          }
        />
      }
      bannerAlert={
        sessionReady &&
        (missingDestinationCount > 0 || hostDanglingEcho.length > 0) ? (
          <Alert tone="danger" role="status">
            {missingDestinationCount > 0 ? (
              <p className="structure-intent-editor__hint-line">
                {t('progression.missingDestinationsAlert', {
                  count: missingDestinationCount,
                })}
              </p>
            ) : null}
            {hostDanglingEcho.length > 0 ? (
              <p
                className={
                  missingDestinationCount > 0
                    ? 'structure-intent-editor__hint-line structure-intent-editor__hint-echo'
                    : 'structure-intent-editor__hint-line'
                }
              >
                {hostDanglingEcho.join(' · ')}
              </p>
            ) : null}
          </Alert>
        ) : null
      }
    >
      {!sessionReady ? (
        <LoadingState size="region" />
      ) : !canAuthor ? (
        <EmptyState
          variant="idle"
          icon={<StructureIcon size="lg" />}
          title={t('progression.emptyNoPeerTitle')}
        >
          {t('progression.emptyNoPeerBody')}
        </EmptyState>
      ) : intents.length === 0 ? (
        <EmptyState
          variant="idle"
          icon={<EmptySelectionIcon size="lg" />}
          title={t('progression.emptyTitle')}
        >
          {t('progression.emptyBody')}
        </EmptyState>
      ) : (
        <ul className="structure-intent-editor__list ds-scroll-safe">
          {intents.map((intent) => {
            const isExpanded = expandedId === intent.id;
            const who =
              summarizeIntentWho(intent, t) || t('progression.newPath');
            const destId = intent.destinationStageId.trim();
            const missingDest = isMissingDestinationStage(destId, stageById);
            const destName = missingDest
              ? t('progression.missingDestinationPhase')
              : (stageNameById.get(destId) ?? destId);
            const filledSlots = (
              placeMapKeys(intent)?.keys ?? intent.destinationSlotKeys
            ).filter((k) => k.trim());
            const expandN = expandCount(intent) || expandContribution(intent);
            // Form-only Champ/Swiss: no slot map — avoid filled/count "0/N places".
            const where =
              intent.targetKind === 'population' && destId
                ? t('progression.summary.whereCount', {
                    phase: destName,
                    count: expandN,
                  })
                : intent.targetKind === 'place' &&
                    intent.destinationForm &&
                    destId
                  ? expandN > 0
                    ? t('progression.summary.whereCount', {
                        phase: destName,
                        count: expandN,
                      })
                    : `→ ${destName}`
                  : intent.targetKind === 'place' && destId
                    ? t('progression.summary.wherePlaceMapped', {
                        phase: destName,
                        filled: filledSlots.length,
                        count: expandCount(intent),
                      })
                    : intent.targetKind === 'place'
                      ? t('progression.summary.wherePlaceFallback')
                      : missingDest
                        ? `→ ${destName}`
                        : null;
            const incompleteReason = incompleteIntentReason(
              intent,
              intents,
              placesLabeledFor(intent),
              championshipTerminalRoundId,
            );
            const statusMessage =
              incompleteReason == null
                ? null
                : t(`progression.incompleteHint${incompleteReason}`);

            return (
              <li key={intent.id} className="structure-intent-editor__item">
                <StructureIntentExpandableRow
                  isExpanded={isExpanded}
                  onToggle={() => toggleRow(intent)}
                  scopeIcon={
                    intent.outcome === 'Winner' ? (
                      <TrophyIcon size="lg" />
                    ) : (
                      <CupFormatIcon size="lg" />
                    )
                  }
                  missingDestinationTile={missingDest}
                  where={where}
                  whereMissing={missingDest}
                  whoRow={
                    <>
                      {missingDest ? (
                        <Tooltip
                          content={t('progression.missingDestinationTooltip', {
                            id: destId,
                          })}
                        >
                          <span
                            className="structure-intent-editor__blocking-mark"
                            aria-hidden="true"
                          >
                            <StructureIssueIcon size="sm" />
                          </span>
                        </Tooltip>
                      ) : incompleteReason != null && statusMessage ? (
                        <Tooltip content={statusMessage}>
                          <span
                            className="structure-intent-editor__blocking-mark"
                            aria-hidden="true"
                          >
                            <ToastToneIcon tone="attention" size="sm" />
                          </span>
                        </Tooltip>
                      ) : null}
                      <span className="structure-intent-editor__who">
                        {who}
                      </span>
                    </>
                  }
                  trashLabel={t('progression.remove')}
                  trashDisabled={mutation.isPending}
                  onRemove={() => removeIntent(intent.id)}
                  expandedPanel={
                    <StructureProgressionIntentEditor
                      draft={intent}
                      data={data}
                      sourceStage={stage}
                      peerStages={peerStages}
                      rounds={rounds}
                      playableRounds={playableRounds}
                      championshipTerminal={championshipTerminal}
                      bracketPairs={sourcePairsFor(intent.roundId)}
                      roundsLoading={overviewQuery.isLoading}
                      draftEntriesByDestination={draftEntriesByDestination}
                      openingSwissGrain={
                        openingSwissGrains.get(intent.id) ?? null
                      }
                      onChange={(next) => {
                        const round = roundById.get(next.roundId);
                        const count = round
                          ? expandedPathCountFor(round)
                          : next.expandedPathCount;
                        updateIntent({
                          ...next,
                          roundName: round?.name ?? next.roundName,
                          expandedPathCount: count,
                        });
                      }}
                    />
                  }
                />
              </li>
            );
          })}
        </ul>
      )}
    </StructureIntentEditorShell>
  );
}
