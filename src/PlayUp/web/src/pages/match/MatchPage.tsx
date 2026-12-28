import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useId, useState, type SubmitEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useParams } from 'react-router-dom';
import {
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
  type FinishMatchRequest,
  type MatchDetail,
  type MatchScore,
  type MatchStatus,
} from '../../types';
import { invalidateAfterMatchMutation } from './matchInvalidation';
import { useMatchNotFoundHandler } from './matchNotFoundNavigation';
import { formatKickoffParts } from './matchListMeta';
import { MatchDisciplinaryPanel } from './MatchDisciplinaryPanel';
import { adjustRunningScore } from './matchGoalsHelpers';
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
          data={matchQuery.data}
          stageName={stageQuery.data?.name}
        />
      )}
    </main>
  );
}

function championshipFinish(
  homeGoals: number,
  awayGoals: number,
): FinishMatchRequest {
  return {
    type: 'Played',
    homeGoals,
    awayGoals,
    extraTimePlayed: false,
  };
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

  const runningScoreMutation = useMutation({
    mutationFn: (score: MatchScore) => setRunningScore(data.matchId, score),
    onSuccess: () => invalidateAfterMatchMutation(queryClient, data),
    onError: onMatchNotFound,
  });

  const finishMutation = useMutation({
    mutationFn: (request: FinishMatchRequest) =>
      finishMatch(data.matchId, request),
    onSuccess: () => invalidateAfterMatchMutation(queryClient, data),
    onError: onMatchNotFound,
  });

  const mutationError =
    startMutation.error ?? runningScoreMutation.error ?? finishMutation.error;

  const busy =
    startMutation.isPending ||
    runningScoreMutation.isPending ||
    finishMutation.isPending;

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

  const runningPrefill: MatchScore = data.runningScore ?? {
    homeGoals: 0,
    awayGoals: 0,
  };

  const kickoffParts = formatKickoffParts(data.scheduledAt, i18n.language);
  const stepScore = (side: 'Home' | 'Away', delta: 1 | -1) =>
    runningScoreMutation.mutate(
      adjustRunningScore(data.runningScore, side, delta),
    );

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
                onSubmit={(score) => runningScoreMutation.mutate(score)}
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
              <OfficialScoreForm
                key={
                  data.status === 'Live'
                    ? `${runningPrefill.homeGoals}-${runningPrefill.awayGoals}`
                    : 'after-the-fact'
                }
                homeName={homeName}
                awayName={awayName}
                defaultHome={
                  data.status === 'Live' ? runningPrefill.homeGoals : 0
                }
                defaultAway={
                  data.status === 'Live' ? runningPrefill.awayGoals : 0
                }
                pending={finishMutation.isPending}
                submitLabel={t('detail.finish')}
                pendingLabel={t('detail.finishing')}
                hint={t('detail.finishHint')}
                onSubmit={(homeGoals, awayGoals) =>
                  finishMutation.mutate(
                    championshipFinish(homeGoals, awayGoals),
                  )
                }
              />
            </section>
          )}
        </div>
      )}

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
  const value = Number(raw);
  if (!Number.isInteger(value) || value < 0) {
    return null;
  }
  return value;
}

function OfficialScoreForm({
  homeName,
  awayName,
  defaultHome,
  defaultAway,
  pending,
  submitLabel,
  pendingLabel,
  hint,
  onSubmit,
}: {
  homeName: string;
  awayName: string;
  defaultHome: number;
  defaultAway: number;
  pending: boolean;
  submitLabel: string;
  pendingLabel: string;
  hint: string;
  onSubmit: (homeGoals: number, awayGoals: number) => void;
}) {
  const { t } = useTranslation('matches');
  const id = useId();
  const [homeGoals, setHomeGoals] = useState(String(defaultHome));
  const [awayGoals, setAwayGoals] = useState(String(defaultAway));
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
    onSubmit(home, away);
  }

  return (
    <form className="ds-form" onSubmit={handleSubmit} noValidate>
      <fieldset disabled={pending}>
        <legend className="fieldset__legend">{t('detail.finalScore')}</legend>
        <div className="form-row">
          <Field
            label={t('detail.goalsOfficial', { name: homeName })}
            htmlFor={`${id}-official-home`}
          >
            <input
              id={`${id}-official-home`}
              type="number"
              min={0}
              step={1}
              inputMode="numeric"
              value={homeGoals}
              onChange={(e) => setHomeGoals(e.target.value)}
            />
          </Field>
          <Field
            label={t('detail.goalsOfficial', { name: awayName })}
            htmlFor={`${id}-official-away`}
          >
            <input
              id={`${id}-official-away`}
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
            <PendingLabel>{pendingLabel}</PendingLabel>
          ) : (
            <>
              <CheckIcon size="sm" />
              {submitLabel}
            </>
          )}
        </button>
        <span className="caption">{hint}</span>
      </div>
    </form>
  );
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
