import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useId, useState, type SubmitEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useParams } from 'react-router-dom';
import {
  correctMatchResult,
  fetchMatchDetail,
  fetchStageOverview,
  finishMatch,
  setRunningScore,
  startMatch,
} from '../../api';
import { Field, PageHead, PanelHead, Status } from '@myclub/design-system';
import { CheckIcon } from '../../playup-ui/icons/contentIcons';
import { matchStatusLabel } from '../../i18n/enumLabels';
import { queryKeys } from '../../queryKeys';
import {
  BackLink,
  ErrorState,
  LoadingState,
  MutationError,
  PendingLabel,
} from '../../ui';
import {
  sideLabel,
  type CorrectMatchResultRequest,
  type FinishMatchRequest,
  type MatchDetail,
  type MatchScore,
  type MatchStatus,
} from '../../types';
import {
  forgetOtherMatchReads,
  invalidateAfterMatchMutation,
  isMatchConflict,
  isMatchResultChanged,
} from './matchInvalidation';
import { MatchResultForm } from './MatchResultForm';
import { useMatchNotFoundHandler } from './matchNotFoundNavigation';
import { formatKickoffParts } from './matchListMeta';
import { MatchDisciplinaryPanel } from './MatchDisciplinaryPanel';
import { adjustRunningScore, displayedRunningScore } from './matchGoalsHelpers';
import { MatchGoalsPanel } from './MatchGoalsPanel';
import { MatchSheetPanel } from './MatchSheetPanel';
import { MatchSubstitutionsPanel } from './MatchSubstitutionsPanel';
import { MatchConfrontationPanel } from './MatchConfrontationPanel';
import '../plain.css';

/**
 * Championship match detail — two jobs for score, plus sheet:
 * live observed counter (`SetRunningScore`) ≠ official close (`Finish`).
 * Sheet = declared composition (Starter/Bench/jersey).
 */
export function MatchPage() {
  const { matchId = '' } = useParams();

  const matchQuery = useQuery({
    queryKey: queryKeys.matches.detail(matchId),
    queryFn: () => fetchMatchDetail(matchId),
    enabled: matchId.length > 0,
  });

  const stageId = matchQuery.data?.stageId;
  const stageQuery = useQuery({
    queryKey: queryKeys.stages.detail(stageId ?? ''),
    queryFn: () => fetchStageOverview(stageId!),
    enabled: Boolean(stageId),
  });

  return (
    <main id="main" className="page">
      {matchQuery.isPending && <LoadingState />}
      {matchQuery.isError && <ErrorState error={matchQuery.error} />}
      {matchQuery.data && (
        <MatchDetailView
          key={matchQuery.data.matchId}
          data={matchQuery.data}
          stageName={stageQuery.data?.name}
        />
      )}
    </main>
  );
}

function MatchDetailView({
  data,
  stageName,
}: {
  data: MatchDetail;
  stageName?: string;
}) {
  const { t, i18n } = useTranslation('matches');
  const queryClient = useQueryClient();
  const onMatchNotFound = useMatchNotFoundHandler(data.stageId);
  const homeName = sideLabel(data.home);
  const awayName = sideLabel(data.away);
  const board = displayedScore(data);

  const startMutation = useMutation({
    mutationFn: () => startMatch(data.matchId),
    onSuccess: () => invalidateAfterMatchMutation(queryClient, data),
    onError: onMatchNotFound,
  });

  // A conflict reloads the match: the score or the status on screen is out of date.
  const onScoreWriteError = (error: unknown) => {
    onMatchNotFound(error);
    if (isMatchConflict(error)) {
      return invalidateAfterMatchMutation(queryClient, data);
    }
  };

  const runningScoreMutation = useMutation({
    mutationFn: ({
      score,
      expected,
    }: {
      score: MatchScore;
      expected: MatchScore;
    }) => setRunningScore(data.matchId, score, expected),
    onSuccess: () => invalidateAfterMatchMutation(queryClient, data),
    onError: onScoreWriteError,
  });

  const refreshAfterResult = () => {
    forgetOtherMatchReads(queryClient);
    return invalidateAfterMatchMutation(queryClient, data);
  };

  const finishMutation = useMutation({
    mutationFn: (request: FinishMatchRequest) =>
      finishMatch(data.matchId, request),
    onSuccess: refreshAfterResult,
    onError: onScoreWriteError,
  });

  // The match as it was when the correction started: a later reload must not
  // become the basis of values typed against the earlier one.
  const [correctionBasis, setCorrectionBasis] = useState<MatchDetail | null>(
    null,
  );
  const correctMutation = useMutation({
    mutationFn: (request: CorrectMatchResultRequest) =>
      correctMatchResult(data.matchId, request),
    onSuccess: async () => {
      await refreshAfterResult();
      setCorrectionBasis(null);
    },
    onError: (error: unknown) => {
      onMatchNotFound(error);
      if (isMatchResultChanged(error)) {
        setCorrectionBasis(null);
      }
      if (isMatchConflict(error)) {
        // Not awaited: the refusal shows while the screen reloads.
        void refreshAfterResult();
      }
    },
  });

  const mutationError =
    correctMutation.error ??
    startMutation.error ??
    runningScoreMutation.error ??
    finishMutation.error;

  const busy =
    startMutation.isPending ||
    runningScoreMutation.isPending ||
    finishMutation.isPending ||
    correctMutation.isPending;

  const participantsResolved = Boolean(data.home.entryId && data.away.entryId);
  const canStart = data.status === 'Scheduled' && participantsResolved;
  const startBlocked = data.status === 'Scheduled' && !participantsResolved;
  const canSetRunningScore = data.status === 'Live' && participantsResolved;
  const canFinish =
    participantsResolved &&
    (data.status === 'Scheduled' ||
      data.status === 'Postponed' ||
      data.status === 'Live');
  const participantsBlocked =
    !participantsResolved &&
    (data.status === 'Scheduled' ||
      data.status === 'Postponed' ||
      data.status === 'Live');

  const runningPrefill = displayedRunningScore(data);

  const kickoffParts = formatKickoffParts(data.scheduledAt, i18n.language);
  const writeScore = (score: MatchScore) => {
    finishMutation.reset();
    runningScoreMutation.mutate({ score, expected: runningPrefill });
  };
  const stepScore = (side: 'Home' | 'Away', delta: 1 | -1) =>
    writeScore(adjustRunningScore(data.runningScore, side, delta));

  return (
    <div className="ds-page">
      <PageHead
        title={t('detail.titleVs', { home: homeName, away: awayName })}
        back={
          <BackLink to={`/competitions/${data.competitionId}/matches`}>
            {t('detail.backToMatches')}
          </BackLink>
        }
      />

      <section className="ds-panel plain-stack">
        <div className="plain-row">
          {stageName ? <span className="ds-eyebrow">{stageName}</span> : null}
          <MatchStatusLine
            status={data.status}
            official={board.source === 'official'}
          />
        </div>

        <MatchScoreLine
          board={board}
          busy={busy}
          canStart={canStart}
          startBlocked={startBlocked}
          homeName={homeName}
          awayName={awayName}
          kickoffTime={kickoffParts.time}
          onStart={() => startMutation.mutate()}
          startPending={startMutation.isPending}
        />

        {canSetRunningScore ? (
          <div className="plain-row">
            {(
              [
                ['detail.scoreStepHomeUp', homeName, 'Home', 1],
                ['detail.scoreStepHomeDown', homeName, 'Home', -1],
                ['detail.scoreStepAwayUp', awayName, 'Away', 1],
                ['detail.scoreStepAwayDown', awayName, 'Away', -1],
              ] as const
            ).map(([labelKey, name, side, delta]) => (
              <button
                key={labelKey}
                type="button"
                className="ds-btn ds-btn--secondary ds-btn--sm"
                aria-label={t(labelKey, { name })}
                disabled={busy}
                onClick={() => stepScore(side, delta)}
              >
                {name} {delta > 0 ? '+' : '−'}
              </button>
            ))}
          </div>
        ) : null}

        <p className="caption">
          {[
            kickoffParts.date,
            kickoffParts.time,
            data.confrontation != null ||
            (data.legIndex != null && data.legIndex > 1)
              ? t('detail.leg', {
                  index:
                    data.confrontation?.viewingLegIndex ?? data.legIndex ?? 1,
                })
              : null,
          ]
            .filter(Boolean)
            .join(' · ')}
        </p>
      </section>

      <div
        className="ds-visually-hidden"
        aria-live="polite"
        aria-label={t('detail.scoreAria', {
          home: homeName,
          away: awayName,
          homeGoals: board.homeLabel,
          awayGoals: board.awayLabel,
        })}
      />

      {board.source === 'live' ? (
        <p className="caption">{t('detail.scoreCaptionLive')}</p>
      ) : null}

      {board.source === 'official' ? (
        <p className="caption">{t('detail.scoreCaptionOfficial')}</p>
      ) : null}

      {data.confrontation == null && data.result?.extraTimePlayed ? (
        <p className="caption">{t('detail.confrontation.afterExtraTime')}</p>
      ) : null}

      {data.confrontation == null && data.result?.shootout ? (
        <p className="caption">
          {t('detail.confrontation.shootoutLine', {
            score: `${data.result.shootout.homeGoals} – ${data.result.shootout.awayGoals}`,
          })}
        </p>
      ) : null}

      {data.confrontation != null ? (
        <MatchConfrontationPanel confrontation={data.confrontation} />
      ) : null}

      <div className="ds-grid-2 ds-grid-2--major">
        <MatchGoalsPanel match={data} />
        <MatchSheetPanel match={data} />
      </div>

      <MatchSubstitutionsPanel match={data} />

      <MatchDisciplinaryPanel match={data} />

      {(canSetRunningScore || canFinish) && (
        <div aria-busy={busy}>
          {canSetRunningScore && (
            <section className="ds-panel" aria-labelledby="counter-job-heading">
              <PanelHead
                id="counter-job-heading"
                title={t('detail.runningScore')}
              />
              <p className="caption">{t('detail.runningScoreHint')}</p>
              <RunningScoreForm
                key={`${runningPrefill.homeGoals}-${runningPrefill.awayGoals}`}
                homeName={homeName}
                awayName={awayName}
                defaultScore={runningPrefill}
                pending={runningScoreMutation.isPending}
                onSubmit={writeScore}
              />
            </section>
          )}

          {canFinish && (
            <section className="ds-panel" aria-labelledby="close-job-heading">
              <PanelHead id="close-job-heading" title={t('detail.closeJob')} />
              <p className="caption">
                {data.status === 'Live'
                  ? t('detail.finishFromLiveHint')
                  : t('detail.finishAfterHint')}
              </p>
              <MatchResultForm
                key={
                  data.status === 'Live'
                    ? `${runningPrefill.homeGoals}-${runningPrefill.awayGoals}`
                    : 'after-the-fact'
                }
                homeName={homeName}
                awayName={awayName}
                initial={{
                  type: 'Played',
                  ...(data.status === 'Live'
                    ? runningPrefill
                    : { homeGoals: 0, awayGoals: 0 }),
                  extraTimePlayed: false,
                  shootout: null,
                }}
                options={data.resultEntry ?? null}
                pending={finishMutation.isPending}
                submitLabel={t('detail.finish')}
                pendingLabel={t('detail.finishing')}
                hint={t('detail.finishHint')}
                onSubmit={(request) => {
                  runningScoreMutation.reset();
                  finishMutation.mutate(
                    data.status === 'Live'
                      ? { ...request, expectedRunningScore: runningPrefill }
                      : request,
                  );
                }}
              />
            </section>
          )}
        </div>
      )}

      {data.status === 'Finished' && data.result && data.canCorrectResult ? (
        correctionBasis?.result ? (
          <section className="ds-panel" aria-labelledby="correct-job-heading">
            <PanelHead
              id="correct-job-heading"
              title={t('detail.correctResult')}
            />
            <p className="caption">{t('detail.correctHint')}</p>
            <MatchResultForm
              homeName={homeName}
              awayName={awayName}
              initial={correctionBasis.result}
              options={correctionBasis.resultEntry ?? null}
              pending={correctMutation.isPending}
              submitLabel={t('detail.saveCorrection')}
              pendingLabel={t('detail.savingCorrection')}
              hint={t('detail.correctGoalsNotUpdated')}
              onSubmit={(request) =>
                correctMutation.mutate({
                  ...request,
                  expectedResult: expectedResultOf(correctionBasis),
                })
              }
              onCancel={() => {
                correctMutation.reset();
                setCorrectionBasis(null);
              }}
            />
          </section>
        ) : (
          <div className="button-row">
            <button
              type="button"
              className="ds-btn ds-btn--secondary"
              disabled={busy}
              onClick={() => {
                correctMutation.reset();
                setCorrectionBasis(data);
              }}
            >
              {t('detail.correctResult')}
            </button>
          </div>
        )
      ) : null}

      {participantsBlocked ? (
        <p className="ds-notice" role="status">
          {t('detail.participantsUnresolved')}
        </p>
      ) : null}

      {data.status === 'Cancelled' && (
        <p className="ds-notice">
          {t('detail.noAction', { status: matchStatusLabel(data.status) })}
        </p>
      )}

      {mutationError != null ? <MutationError error={mutationError} /> : null}
    </div>
  );
}

/** A finished match always has its result and both teams. */
function expectedResultOf(
  match: MatchDetail,
): CorrectMatchResultRequest['expectedResult'] {
  return {
    ...match.result!,
    homeEntryId: match.home.entryId!,
    awayEntryId: match.away.entryId!,
  };
}

function MatchStatusLine({
  status,
  official,
}: {
  status: MatchStatus;
  official: boolean;
}) {
  const { t } = useTranslation('matches');
  const tone =
    status === 'Live'
      ? 'live'
      : status === 'Scheduled' || status === 'Postponed'
        ? 'info'
        : 'neutral';

  return (
    <Status density="context" tone={tone} variant="soft" shape="rounded">
      {status === 'Finished' && official
        ? `${matchStatusLabel(status)} · ${t('detail.scoreCaptionOfficial')}`
        : matchStatusLabel(status)}
    </Status>
  );
}

function MatchScoreLine({
  board,
  canStart,
  startBlocked,
  kickoffTime,
  onStart,
  startPending,
  busy,
  homeName,
  awayName,
}: {
  board: ReturnType<typeof displayedScore>;
  canStart: boolean;
  startBlocked: boolean;
  kickoffTime: string | null;
  onStart: () => void;
  startPending: boolean;
  busy: boolean;
  homeName: string;
  awayName: string;
}) {
  const { t } = useTranslation('matches');
  const beforeStart = canStart || startBlocked;

  return (
    <div className="plain-row">
      <strong>{homeName}</strong>
      <span
        className="ds-num"
        aria-label={
          beforeStart || board.source === 'empty'
            ? undefined
            : t('detail.scoreAria', {
                home: homeName,
                away: awayName,
                homeGoals: board.homeLabel,
                awayGoals: board.awayLabel,
              })
        }
      >
        {beforeStart
          ? (kickoffTime ?? '–')
          : board.source === 'empty'
            ? '–'
            : `${board.homeDisplay} – ${board.awayDisplay}`}
      </span>
      <strong>{awayName}</strong>
      {beforeStart ? (
        <button
          type="button"
          className="ds-btn ds-btn--primary"
          disabled={startBlocked || startPending || busy}
          onClick={onStart}
        >
          {startPending ? (
            <PendingLabel>{t('detail.starting')}</PendingLabel>
          ) : (
            <>
              <CheckIcon size="sm" />
              {t('detail.start')}
            </>
          )}
        </button>
      ) : null}
    </div>
  );
}

function displayedScore(data: MatchDetail): {
  source: 'official' | 'live' | 'empty';
  homeDisplay: string | number;
  awayDisplay: string | number;
  homeLabel: string;
  awayLabel: string;
} {
  if (data.result) {
    return {
      source: 'official',
      homeDisplay: data.result.homeGoals,
      awayDisplay: data.result.awayGoals,
      homeLabel: String(data.result.homeGoals),
      awayLabel: String(data.result.awayGoals),
    };
  }
  if (data.status === 'Live' && data.runningScore) {
    return {
      source: 'live',
      homeDisplay: data.runningScore.homeGoals,
      awayDisplay: data.runningScore.awayGoals,
      homeLabel: String(data.runningScore.homeGoals),
      awayLabel: String(data.runningScore.awayGoals),
    };
  }
  return {
    source: 'empty',
    homeDisplay: '–',
    awayDisplay: '–',
    homeLabel: '–',
    awayLabel: '–',
  };
}

function parseNonNegativeInt(raw: string): number | null {
  if (raw.trim() === '') {
    return null;
  }
  const value = Number(raw);
  return Number.isInteger(value) && value >= 0 ? value : null;
}

function RunningScoreForm({
  homeName,
  awayName,
  defaultScore,
  pending,
  onSubmit,
}: {
  homeName: string;
  awayName: string;
  defaultScore: MatchScore;
  pending: boolean;
  onSubmit: (score: MatchScore) => void;
}) {
  const { t } = useTranslation('matches');
  const id = useId();
  const [homeGoals, setHomeGoals] = useState(String(defaultScore.homeGoals));
  const [awayGoals, setAwayGoals] = useState(String(defaultScore.awayGoals));
  const [localError, setLocalError] = useState<string | null>(null);

  function handleSubmit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault();
    const home = parseNonNegativeInt(homeGoals);
    const away = parseNonNegativeInt(awayGoals);
    if (home == null || away == null) {
      setLocalError(t('detail.errorGoals'));
      return;
    }
    setLocalError(null);
    onSubmit({ homeGoals: home, awayGoals: away });
  }

  return (
    <form className="ds-form" onSubmit={handleSubmit} noValidate>
      <fieldset disabled={pending}>
        <legend className="fieldset__legend">
          {t('detail.runningScoreLegend')}
        </legend>
        <div className="form-row">
          <Field
            label={t('detail.goalsRunning', { name: homeName })}
            htmlFor={`${id}-running-home`}
          >
            <input
              id={`${id}-running-home`}
              type="number"
              min={0}
              step={1}
              inputMode="numeric"
              value={homeGoals}
              onChange={(e) => setHomeGoals(e.target.value)}
            />
          </Field>
          <Field
            label={t('detail.goalsRunning', { name: awayName })}
            htmlFor={`${id}-running-away`}
          >
            <input
              id={`${id}-running-away`}
              type="number"
              min={0}
              step={1}
              inputMode="numeric"
              value={awayGoals}
              onChange={(e) => setAwayGoals(e.target.value)}
            />
          </Field>
        </div>
      </fieldset>

      {localError && (
        <p className="ds-notice ds-notice--danger" role="alert">
          {localError}
        </p>
      )}

      <div className="button-row">
        <button
          type="submit"
          className="ds-btn ds-btn--primary"
          disabled={pending}
        >
          {pending ? (
            <PendingLabel>{t('detail.updatingScore')}</PendingLabel>
          ) : (
            <>
              <CheckIcon size="sm" />
              {t('detail.updateRunningScore')}
            </>
          )}
        </button>
      </div>
    </form>
  );
}
