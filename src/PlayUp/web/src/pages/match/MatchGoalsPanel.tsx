import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useId, useState, type SubmitEvent } from 'react';
import { useTranslation } from 'react-i18next';
import {
  correctRecordedGoal,
  recordGoal,
  removeRecordedGoal,
  setRunningScore,
} from '../../api';
import { queryKeys } from '../../queryKeys';
import { Field } from '@myclub/design-system';
import { PanelHead } from '@myclub/design-system';
import {
  CheckIcon,
  PencilIcon,
  PlusIcon,
  TrashIcon,
} from '../../playup-ui/icons/contentIcons';
import { CloseIcon } from '../../playup-ui/icons/shellIcons';
import { EmptyState, MutationError, PendingLabel } from '../../ui';
import type {
  DeclaredParticipation,
  MatchDetail,
  MatchSide,
  RecordedGoal,
  CorrectRecordedGoalRequest,
  RecordGoalRequest,
} from '../../types';
import {
  adjustRunningScore,
  canMutateRecordedGoals,
  displayedRunningScore,
} from './matchGoalsHelpers';
import {
  invalidateAfterMatchMutation,
  isMatchConflict,
  isRecordedGoalsChanged,
  isRunningScoreChanged,
} from './matchInvalidation';
import { useMatchNotFoundHandler } from './matchNotFoundNavigation';

/**
 * Nominative goals panel — facts ≠ RunningScore ≠ Finish.
 * Live: RecordGoal / Correct / Remove then SetRunningScore as separate calls (not atomic).
 */
export function MatchGoalsPanel({ match }: { match: MatchDetail }) {
  const { t } = useTranslation('matches');
  const { t: tc } = useTranslation('common');
  const queryClient = useQueryClient();
  const onMatchNotFound = useMatchNotFoundHandler(match.stageId);
  const canMutate = canMutateRecordedGoals(match);
  const isLive = match.status === 'Live';
  const sheet = match.declaredParticipations ?? [];
  const goals = match.recordedGoals ?? [];

  const [scorerId, setScorerId] = useState('');
  const [creditedSide, setCreditedSide] = useState<MatchSide>('Home');
  const [assisterId, setAssisterId] = useState('');
  const [editingGoalId, setEditingGoalId] = useState<string | null>(null);
  const [pendingRemoveId, setPendingRemoveId] = useState<string | null>(null);
  const [runningScoreError, setRunningScoreError] = useState<unknown>(null);
  // Goals on screen when the scorer was picked. A later background reload must
  // not count a goal from another screen as seen.
  const [knownGoalIds, setKnownGoalIds] = useState<string[] | null>(null);

  const createMutation = useMutation({
    mutationFn: async (request: RecordGoalRequest) => {
      setRunningScoreError(null);
      await recordGoal(match.matchId, request);
      if (isLive) {
        try {
          await setRunningScore(
            match.matchId,
            adjustRunningScore(match.runningScore, request.creditedSide, 1),
            displayedRunningScore(match),
          );
        } catch (error) {
          // Fact succeeded; RS is a separate call — reload and surface desync.
          setRunningScoreError(error);
        }
      }
    },
    onSuccess: async () => {
      resetCreateForm();
      await invalidateAfterMatchMutation(queryClient, match);
    },
    onError: async (error) => {
      onMatchNotFound(error);
      if (!isMatchConflict(error)) {
        return;
      }
      await invalidateAfterMatchMutation(queryClient, match);
      if (isRecordedGoalsChanged(error)) {
        // The refusal points at the reloaded list: sending again accepts it.
        const reloaded = queryClient.getQueryData<MatchDetail>(
          queryKeys.matches.detail(match.matchId),
        );
        setKnownGoalIds(goalIds(reloaded?.recordedGoals ?? []));
      }
    },
  });

  const correctMutation = useMutation({
    mutationFn: async ({
      goal,
      request,
    }: {
      goal: RecordedGoal;
      request: CorrectRecordedGoalRequest;
    }) => {
      setRunningScoreError(null);
      await correctRecordedGoal(match.matchId, goal.goalId, request);
      if (isLive && goal.creditedSide !== request.creditedSide) {
        try {
          const afterMinus = adjustRunningScore(
            match.runningScore,
            goal.creditedSide,
            -1,
          );
          await setRunningScore(
            match.matchId,
            adjustRunningScore(afterMinus, request.creditedSide, 1),
            displayedRunningScore(match),
          );
        } catch (error) {
          setRunningScoreError(error);
        }
      }
    },
    onSuccess: async () => {
      setEditingGoalId(null);
      resetCreateForm();
      await invalidateAfterMatchMutation(queryClient, match);
    },
    onError: onMatchNotFound,
  });

  const removeMutation = useMutation({
    mutationFn: async (goal: RecordedGoal) => {
      setRunningScoreError(null);
      await removeRecordedGoal(match.matchId, goal.goalId);
      if (isLive) {
        try {
          await setRunningScore(
            match.matchId,
            adjustRunningScore(match.runningScore, goal.creditedSide, -1),
            displayedRunningScore(match),
          );
        } catch (error) {
          setRunningScoreError(error);
        }
      }
    },
    onSuccess: async () => {
      setPendingRemoveId(null);
      await invalidateAfterMatchMutation(queryClient, match);
    },
    onError: (error) => {
      setPendingRemoveId(null);
      onMatchNotFound(error);
    },
  });

  function resetCreateForm() {
    setScorerId('');
    setAssisterId('');
    setCreditedSide('Home');
    setKnownGoalIds(null);
  }

  function onScorerPicked(memberId: string) {
    setScorerId(memberId);
    const participation = sheet.find((row) => row.memberId === memberId);
    if (participation) {
      setCreditedSide(participation.side);
    }
    if (assisterId === memberId) {
      setAssisterId('');
    }
  }

  const scorerParticipation = sheet.find((row) => row.memberId === scorerId);
  const isOwnGoalDraft =
    scorerParticipation != null && scorerParticipation.side !== creditedSide;
  const mutationError =
    createMutation.error ?? correctMutation.error ?? removeMutation.error;
  const busy =
    createMutation.isPending ||
    correctMutation.isPending ||
    removeMutation.isPending;

  return (
    <section className="ds-panel" aria-labelledby="goals-heading">
      <PanelHead id="goals-heading" title={t('goals.heading')} />
      <p className="caption">{t('goals.hint')}</p>

      {!canMutate && (
        <p className="ds-notice ds-notice--info">{t('goals.readOnly')}</p>
      )}

      {sheet.length === 0 && canMutate && (
        <p className="ds-notice ds-notice--info">{t('goals.needSheet')}</p>
      )}

      {goals.length === 0 ? (
        <EmptyState title={t('goals.emptyTitle')}>
          {t('goals.emptyBody')}
        </EmptyState>
      ) : (
        <div>
          {goals.map((goal) => (
            <div key={goal.goalId}>
              <div className="plain-row">
                <div className="plain-stack">
                  <strong>
                    {goal.scorerDisplayName ?? goal.scorerMemberId}
                  </strong>
                  <span className="caption">
                    {t('goals.credited', {
                      side:
                        goal.creditedSide === 'Home'
                          ? t('detail.home')
                          : t('detail.away'),
                    })}
                    {goal.isOwnGoal ? ` · ${t('goals.ownGoal')}` : ''}
                    {goal.assisterDisplayName
                      ? ` · ${t('goals.assist', { name: goal.assisterDisplayName })}`
                      : ''}
                  </span>
                </div>
              </div>

              {canMutate &&
                editingGoalId !== goal.goalId &&
                pendingRemoveId !== goal.goalId && (
                  <div className="plain-row">
                    <button
                      type="button"
                      className="ds-btn ds-btn--ghost"
                      disabled={busy}
                      onClick={() => {
                        setPendingRemoveId(null);
                        setEditingGoalId(goal.goalId);
                        setKnownGoalIds(null);
                        setScorerId(goal.scorerMemberId);
                        setCreditedSide(goal.creditedSide);
                        setAssisterId(goal.assisterMemberId ?? '');
                      }}
                    >
                      <PencilIcon size="sm" />
                      {t('goals.correct')}
                    </button>
                    <button
                      type="button"
                      className="ds-btn ds-btn--ghost"
                      disabled={busy}
                      onClick={() => {
                        // A scorer left over from a correction has no seen goals.
                        if (editingGoalId !== null) {
                          resetCreateForm();
                        }
                        setEditingGoalId(null);
                        setPendingRemoveId(goal.goalId);
                      }}
                    >
                      <TrashIcon size="sm" />
                      {t('goals.remove')}
                    </button>
                  </div>
                )}

              {canMutate && editingGoalId === goal.goalId && (
                <GoalForm
                  sheet={sheet}
                  scorerId={scorerId}
                  creditedSide={creditedSide}
                  assisterId={assisterId}
                  pending={correctMutation.isPending}
                  submitLabel={t('goals.saveCorrect')}
                  pendingLabel={t('goals.saving')}
                  onScorerChange={onScorerPicked}
                  onCreditedSideChange={setCreditedSide}
                  onAssisterChange={setAssisterId}
                  onCancel={() => {
                    setEditingGoalId(null);
                    resetCreateForm();
                  }}
                  onSubmit={(request) =>
                    correctMutation.mutate({ goal, request })
                  }
                />
              )}

              {canMutate && pendingRemoveId === goal.goalId && (
                <div className="ds-notice ds-notice--warning" role="group">
                  <p>
                    {t('goals.removeConsequence', {
                      name: goal.scorerDisplayName ?? goal.scorerMemberId,
                    })}
                  </p>
                  <div className="plain-row">
                    <button
                      type="button"
                      className="ds-btn ds-btn--destructive"
                      disabled={removeMutation.isPending}
                      onClick={() => removeMutation.mutate(goal)}
                    >
                      {removeMutation.isPending ? (
                        <PendingLabel>{t('goals.removing')}</PendingLabel>
                      ) : (
                        <>
                          <TrashIcon size="sm" />
                          {t('goals.confirmRemove')}
                        </>
                      )}
                    </button>
                    <button
                      type="button"
                      className="ds-btn ds-btn--ghost"
                      disabled={removeMutation.isPending}
                      onClick={() => setPendingRemoveId(null)}
                    >
                      <CloseIcon size="sm" />
                      {tc('cancel')}
                    </button>
                  </div>
                </div>
              )}
            </div>
          ))}
        </div>
      )}

      {(mutationError != null || runningScoreError != null) && (
        <div className="plain-stack">
          {mutationError != null && <MutationError error={mutationError} />}
          {runningScoreError != null && (
            <>
              <p className="ds-notice ds-notice--warning" role="status">
                {t('goals.runningScoreDesync')}
              </p>
              {!isRunningScoreChanged(runningScoreError) && (
                <MutationError error={runningScoreError} />
              )}
            </>
          )}
        </div>
      )}

      {canMutate && sheet.length > 0 && editingGoalId === null && (
        <GoalForm
          sheet={sheet}
          scorerId={scorerId}
          creditedSide={creditedSide}
          assisterId={assisterId}
          pending={createMutation.isPending}
          submitLabel={t('goals.addAction')}
          pendingLabel={t('goals.adding')}
          showOwnGoalHint={isOwnGoalDraft}
          onScorerChange={(memberId) => {
            onScorerPicked(memberId);
            setKnownGoalIds((known) =>
              memberId.length === 0 ? null : (known ?? goalIds(goals)),
            );
          }}
          onCreditedSideChange={setCreditedSide}
          onAssisterChange={setAssisterId}
          onSubmit={(request) =>
            createMutation.mutate({
              ...request,
              knownGoalIds: knownGoalIds ?? goalIds(goals),
            })
          }
        />
      )}
    </section>
  );
}

function goalIds(goals: RecordedGoal[]): string[] {
  return goals.map((goal) => goal.goalId);
}

function GoalForm({
  sheet,
  scorerId,
  creditedSide,
  assisterId,
  pending,
  submitLabel,
  pendingLabel,
  showOwnGoalHint = false,
  onScorerChange,
  onCreditedSideChange,
  onAssisterChange,
  onCancel,
  onSubmit,
}: {
  sheet: DeclaredParticipation[];
  scorerId: string;
  creditedSide: MatchSide;
  assisterId: string;
  pending: boolean;
  submitLabel: string;
  pendingLabel: string;
  showOwnGoalHint?: boolean;
  onScorerChange: (memberId: string) => void;
  onCreditedSideChange: (side: MatchSide) => void;
  onAssisterChange: (memberId: string) => void;
  onCancel?: () => void;
  onSubmit: (request: CorrectRecordedGoalRequest) => void;
}) {
  const { t } = useTranslation('matches');
  const { t: tc } = useTranslation('common');
  const scorerFieldId = useId();
  const assisterFieldId = useId();
  const scorer = sheet.find((row) => row.memberId === scorerId);
  const isOwnGoal = scorer != null && scorer.side !== creditedSide;
  const assisters = sheet.filter((row) => row.memberId !== scorerId);

  return (
    <form
      className="plain-stack"
      onSubmit={(event: SubmitEvent) => {
        event.preventDefault();
        if (scorerId.length === 0 || pending) {
          return;
        }
        onSubmit({
          scorerMemberId: scorerId,
          creditedSide,
          assisterMemberId:
            isOwnGoal || assisterId.length === 0 ? null : assisterId,
        });
      }}
    >
      <Field label={t('goals.scorer')} htmlFor={scorerFieldId} required>
        <select
          id={scorerFieldId}
          value={scorerId}
          onChange={(event) => onScorerChange(event.target.value)}
          disabled={pending}
          required
        >
          <option value="">{t('goals.scorerPlaceholder')}</option>
          {sheet.map((row) => (
            <option key={row.memberId} value={row.memberId}>
              {row.displayName ?? row.memberId}
            </option>
          ))}
        </select>
      </Field>

      <fieldset>
        <legend>{t('goals.creditedSide')}</legend>
        <label>
          <input
            type="radio"
            name="credited-side"
            checked={creditedSide === 'Home'}
            onChange={() => onCreditedSideChange('Home')}
            disabled={pending}
          />
          {t('detail.home')}
        </label>
        <label>
          <input
            type="radio"
            name="credited-side"
            checked={creditedSide === 'Away'}
            onChange={() => onCreditedSideChange('Away')}
            disabled={pending}
          />
          {t('detail.away')}
        </label>
      </fieldset>

      {(showOwnGoalHint || isOwnGoal) && (
        <p className="caption">{t('goals.ownGoalHint')}</p>
      )}

      <Field label={t('goals.assister')} htmlFor={assisterFieldId}>
        <select
          id={assisterFieldId}
          value={isOwnGoal ? '' : assisterId}
          onChange={(event) => onAssisterChange(event.target.value)}
          disabled={pending || isOwnGoal}
        >
          <option value="">{t('goals.assisterNone')}</option>
          {assisters.map((row) => (
            <option key={row.memberId} value={row.memberId}>
              {row.displayName ?? row.memberId}
            </option>
          ))}
        </select>
      </Field>

      <div className="plain-row">
        <button
          type="submit"
          className="ds-btn ds-btn--primary"
          disabled={pending || scorerId.length === 0}
        >
          {pending ? (
            <PendingLabel>{pendingLabel}</PendingLabel>
          ) : (
            <>
              {onCancel ? <CheckIcon size="sm" /> : <PlusIcon size="sm" />}
              {submitLabel}
            </>
          )}
        </button>
        {onCancel && (
          <button
            type="button"
            className="ds-btn ds-btn--ghost"
            disabled={pending}
            onClick={onCancel}
          >
            <CloseIcon size="sm" />
            {tc('cancel')}
          </button>
        )}
      </div>
    </form>
  );
}
