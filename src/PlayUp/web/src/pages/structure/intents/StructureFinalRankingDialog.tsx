// -----------------------------------------------------------------------
// Place awards — tile per confrontation (immutable fixture).
// Domain: 0..2 paths per card.
// -----------------------------------------------------------------------

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useId, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  fetchStageOverview,
  replaceStageFinalRankingRules,
} from '../../../api';
import { Alert, Button } from '@myclub/design-system';
import { DropDownButton } from '@myclub/design-system';
import { InputNumber } from '@myclub/design-system';
import { Tooltip } from '@myclub/design-system';
import {
  EmptySelectionIcon,
  PlusIcon,
  StructureIcon,
  TrashIcon,
} from '../../../playup-ui/icons/contentIcons';
import { StructureIntentEditorShell } from './StructureIntentEditorShell';
import { StructureIntentFiguresBanner } from './StructureIntentFiguresBanner';
import { ToastToneIcon } from '@myclub/design-system';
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
  StructureStageHubSummary,
  StructureView,
  StageBracketPair,
  StageRound,
} from '../../../types';
import { EmptyState, LoadingState, MutationError } from '../../../ui';
import {
  invalidateStructureQueries,
  scheduleStructureRefresh,
} from '../shared/structureInvalidation';
import { ordinalRankSuffix } from '../../../model/structure/intents/structureQualificationDraft';
import {
  areCardsComplete,
  awardedRankCount,
  cardsFromApiPaths,
  cardsToApiPaths,
  createNextPlacementCard,
  hasNonContiguousRanks,
  incompleteCardReason,
  listPlacementSourceOptions,
  parseOptionalRank,
  serializeCards,
  type FinalRankingCardDraft,
  type PlacementIncompleteReason,
} from '../../../model/structure/intents/structureFinalRankingDraft';

type StructureFinalRankingDialogProps = {
  data: StructureView;
  stage: StructureStageHubSummary;
  open: boolean;
  onClose: () => void;
};

const EMPTY_ROUNDS: StageRound[] = [];
const EMPTY_BRACKET_PAIRS: StageBracketPair[] = [];

export function StructureFinalRankingDialog({
  data,
  stage,
  open,
  onClose,
}: StructureFinalRankingDialogProps) {
  const { t } = useTranslation('structure');
  const { t: tCommon } = useTranslation('common');
  const { t: tReg } = useTranslation('regulation');
  const queryClient = useQueryClient();

  const overviewQuery = useQuery({
    queryKey: queryKeys.stages.detail(stage.stageId),
    queryFn: () => fetchStageOverview(stage.stageId),
    enabled: open,
  });

  const [cards, setCards] = useState<FinalRankingCardDraft[]>([]);
  const [baselineSerialized, setBaselineSerialized] = useState('');
  const [sessionReady, setSessionReady] = useState(false);
  /** Version of the rules the draft was loaded from. */
  const [expectedVersion, setExpectedVersion] = useState('');

  const rounds = overviewQuery.data?.rounds ?? EMPTY_ROUNDS;
  const bracketPairs = overviewQuery.data?.bracketPairs ?? EMPTY_BRACKET_PAIRS;
  const sourceOptions = useMemo(
    () =>
      listPlacementSourceOptions(bracketPairs, rounds, (n) =>
        t('fiche.rule.matchNumber', { n }),
      ),
    [bracketPairs, rounds, t],
  );
  const knownSourceKeys = useMemo(
    () => new Set(sourceOptions.map((o) => o.id)),
    [sourceOptions],
  );

  const dirty = sessionReady && serializeCards(cards) !== baselineSerialized;
  const {
    discardOpen,
    requestClose: requestDiscardClose,
    cancelDiscard,
    confirmDiscard,
    resetDiscard,
  } = useDiscardConfirm(dirty, onClose);

  const mutation = useMutation({
    mutationFn: () => {
      if (cards.length === 0) {
        return replaceStageFinalRankingRules(stage.stageId, {
          expectedVersion,
          clear: true,
        });
      }
      return replaceStageFinalRankingRules(stage.stageId, {
        expectedVersion,
        paths: cardsToApiPaths(cards),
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

  const placementHydrateKey = [
    stage.stageId,
    stage.finalRankingRulesVersion,
    overviewQuery.isLoading ? 'loading' : 'ready',
    JSON.stringify(stage.finalRankings ?? []),
  ].join('|');

  // A save attempt may not reset the draft.
  const reloadDraft = useServerDraft(
    open && !overviewQuery.isLoading,
    placementHydrateKey,
    dirty,
    () => {
      const existing = stage.finalRankings ?? [];
      const next = existing.length > 0 ? cardsFromApiPaths(existing) : [];
      setCards(next);
      setBaselineSerialized(serializeCards(next));
      setSessionReady(true);
      setExpectedVersion(stage.finalRankingRulesVersion ?? '');
      resetDiscard();
    },
  );

  const canAddNew = sourceOptions.length > 0;
  const canRemediate = cards.length > 0;
  const cardsComplete =
    sessionReady && areCardsComplete(cards, knownSourceKeys);
  const canSave = !mutation.isPending && cardsComplete;
  const rankTotal = sessionReady ? awardedRankCount(cards) : 0;
  const nonContiguous =
    sessionReady && cardsComplete && hasNonContiguousRanks(cards);

  const firstIncompleteReason =
    useMemo((): PlacementIncompleteReason | null => {
      if (!sessionReady) return null;
      for (const card of cards) {
        const reason = incompleteCardReason(card, cards, knownSourceKeys);
        if (reason != null) return reason;
      }
      return null;
    }, [cards, knownSourceKeys, sessionReady]);

  const saveBlockedReason =
    !sessionReady || mutation.isPending || mutation.isSuccess
      ? null
      : firstIncompleteReason != null
        ? t(`attribution.incompleteHint${firstIncompleteReason}`)
        : null;

  function requestClose() {
    requestDiscardClose(mutation.isPending);
  }

  function addSource(sourcePairKey: string) {
    setCards((prev) => [
      ...prev,
      createNextPlacementCard(prev, [sourcePairKey]),
    ]);
  }

  function removeCard(id: string) {
    setCards((prev) => prev.filter((c) => c.id !== id));
  }

  function updateCard(next: FinalRankingCardDraft) {
    setCards((prev) => prev.map((c) => (c.id === next.id ? next : c)));
  }

  const usedSourceKeys = useMemo(() => {
    const used = new Set<string>();
    for (const card of cards) {
      const id = card.sourcePairKey.trim();
      if (id) used.add(id);
    }
    return used;
  }, [cards]);

  const freeSourceItems = useMemo(
    () =>
      sourceOptions
        .filter((o) => !usedSourceKeys.has(o.id))
        .map((o) => ({ value: o.id, label: o.label })),
    [sourceOptions, usedSourceKeys],
  );

  const canAdd =
    sessionReady &&
    canAddNew &&
    freeSourceItems.length > 0 &&
    !mutation.isPending;

  const sourceLabelById = useMemo(() => {
    const map = new Map<string, string>();
    for (const o of sourceOptions) map.set(o.id, o.label);
    return map;
  }, [sourceOptions]);

  const footerStatus =
    mutation.isError || saveBlockedReason || nonContiguous ? (
      <>
        {mutation.isError ? (
          <MutationError error={mutation.error} structureStages={data.stages} />
        ) : null}
        {saveBlockedReason ? (
          <Alert tone="warning" role="status">
            <p className="structure-intent-editor__hint-line">
              {saveBlockedReason}
            </p>
          </Alert>
        ) : null}
        {nonContiguous && !saveBlockedReason ? (
          <Alert tone="warning" role="status">
            <p className="structure-intent-editor__hint-line">
              {t('attribution.nonContiguousWarning')}
            </p>
          </Alert>
        ) : null}
      </>
    ) : null;

  return (
    <StructureIntentEditorShell
      open={open}
      onRequestClose={requestClose}
      title={t('attribution.title', { phase: stage.name })}
      description={t('attribution.hint')}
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
      saveLabel={t('attribution.save')}
      savingLabel={t('attribution.saving')}
      savePending={mutation.isPending}
      saveDisabled={!canSave}
      saveDirty={dirty}
      onSave={() => mutation.mutate()}
      contentClassName="structure-attribution"
      figuresBanner={
        <StructureIntentFiguresBanner
          facts={[
            {
              value: sessionReady ? cards.length : '—',
              label: t('attribution.factCards', { count: cards.length }),
              tone: 'secondary',
            },
            {
              value: sessionReady ? rankTotal : '—',
              label: t('attribution.factRanks', { count: rankTotal }),
              tone: 'primary',
            },
          ]}
          addAction={
            <DropDownButton
              label={t('attribution.add')}
              aria-label={t('attribution.add')}
              leadingIcon={<PlusIcon size="sm" />}
              items={freeSourceItems}
              emptyLabel={t('attribution.addEmpty')}
              disabled={!canAdd}
              align="end"
              onSelect={addSource}
            />
          }
        />
      }
    >
      {!sessionReady ? (
        <LoadingState size="region" />
      ) : canRemediate ? (
        <div className="structure-attribution__body ds-scroll-safe">
          <ul className="structure-attribution__tiles">
            {cards.map((card) => (
              <li key={card.id}>
                <AttributionTile
                  draft={card}
                  all={cards}
                  title={
                    sourceLabelById.get(card.sourcePairKey.trim()) ??
                    t('attribution.unknownFixture')
                  }
                  knownSourceKeys={knownSourceKeys}
                  disabled={mutation.isPending}
                  onChange={updateCard}
                  onRemove={() => removeCard(card.id)}
                />
              </li>
            ))}
          </ul>
        </div>
      ) : canAddNew ? (
        <EmptyState
          variant="idle"
          icon={<EmptySelectionIcon size="lg" />}
          title={t('attribution.emptyTitle')}
        >
          {t('attribution.emptyBody')}
        </EmptyState>
      ) : (
        <EmptyState
          variant="idle"
          icon={<StructureIcon size="lg" />}
          title={t('attribution.emptyNoPairTitle')}
        >
          {t('attribution.emptyNoPairBody')}
        </EmptyState>
      )}
    </StructureIntentEditorShell>
  );
}

function AttributionTile({
  draft,
  all,
  title,
  knownSourceKeys,
  disabled,
  onChange,
  onRemove,
}: {
  draft: FinalRankingCardDraft;
  all: FinalRankingCardDraft[];
  title: string;
  knownSourceKeys: ReadonlySet<string>;
  disabled: boolean;
  onChange: (next: FinalRankingCardDraft) => void;
  onRemove: () => void;
}) {
  const { t, i18n } = useTranslation('structure');
  const winnerFieldId = useId();
  const loserFieldId = useId();

  const winnerValue = parseOptionalRank(draft.winnerRank);
  const loserValue = parseOptionalRank(draft.loserRank);
  const winnerNum = typeof winnerValue === 'number' ? winnerValue : null;
  const loserNum = typeof loserValue === 'number' ? loserValue : null;

  const incompleteReason = incompleteCardReason(draft, all, knownSourceKeys);
  const statusMessage =
    incompleteReason == null
      ? null
      : t(`attribution.incompleteHint${incompleteReason}`);

  return (
    <div className="structure-attribution__tile">
      <div className="structure-attribution__tile-title-row">
        {statusMessage ? (
          <Tooltip content={statusMessage}>
            <span
              className="structure-intent-editor__blocking-mark"
              aria-label={statusMessage}
            >
              <ToastToneIcon tone="attention" size="sm" />
            </span>
          </Tooltip>
        ) : null}
        <h3 className="structure-attribution__tile-title">{title}</h3>
      </div>

      <div className="structure-attribution__tile-ranks">
        <div className="structure-attribution__rank-control">
          <InputNumber
            id={winnerFieldId}
            min={1}
            value={winnerNum}
            controlsLayout="split"
            tone="success"
            disabled={disabled}
            prefix={t('attribution.winnerChip')}
            suffix={
              winnerNum != null
                ? ordinalRankSuffix(winnerNum, i18n.language)
                : undefined
            }
            aria-label={t('attribution.winnerRank')}
            onChange={(value) =>
              onChange({
                ...draft,
                winnerRank: value != null ? String(value) : '',
              })
            }
          />
        </div>
        <div className="structure-attribution__rank-control">
          <InputNumber
            id={loserFieldId}
            min={1}
            value={loserNum}
            controlsLayout="split"
            tone="danger"
            disabled={disabled}
            prefix={t('attribution.loserChip')}
            suffix={
              loserNum != null
                ? ordinalRankSuffix(loserNum, i18n.language)
                : undefined
            }
            aria-label={t('attribution.loserRank')}
            onChange={(value) =>
              onChange({
                ...draft,
                loserRank: value != null ? String(value) : '',
              })
            }
          />
        </div>
      </div>

      <Button
        variant="ghost"
        className="ds-btn--destructive structure-intent-editor__trash"
        iconOnly
        aria-label={t('attribution.remove')}
        disabled={disabled}
        onClick={onRemove}
        icon={<TrashIcon size="sm" />}
      />
    </div>
  );
}
