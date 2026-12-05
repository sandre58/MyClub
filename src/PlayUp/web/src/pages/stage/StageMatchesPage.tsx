import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { useLocation, useParams } from 'react-router-dom';
import { MATCH_NOT_FOUND_NOTICE_KEY } from '../match/matchNotFoundNavigation';
import { fetchMatchesByStage, fetchStageOverview } from '../../api';
import {
  MatchRow,
  MatchRowScore,
} from '../../design-system/components/MatchRow';
import { TeamCrest } from '../../design-system/TeamCrest';
import { queryKeys } from '../../queryKeys';
import { PageHead } from '../../design-system/components/PageHead';
import {
  BackLink,
  EmptyState,
  ErrorState,
  LoadingState,
  MatchStatusBadge,
} from '../../ui';
import { sideLabel, type MatchSummary, type StageOverview } from '../../types';
import type { TFunction } from 'i18next';
import {
  matchResultTypeLabel,
  matchScheduledLabel,
  matchSportingContext,
} from '../match/matchListMeta';
import { structureDeepLink } from '../structure/structureNavigation';

export function StageMatchesPage() {
  const { stageId = '' } = useParams();
  const location = useLocation();
  const { t } = useTranslation('matches');
  const matchNotFoundNotice = (
    location.state as { [MATCH_NOT_FOUND_NOTICE_KEY]?: string } | null
  )?.[MATCH_NOT_FOUND_NOTICE_KEY];

  // Stage overview shares queryKeys.stages.detail with Structure / legacy redirect.
  const stageQuery = useQuery({
    queryKey: queryKeys.stages.detail(stageId),
    queryFn: () => fetchStageOverview(stageId),
    enabled: stageId.length > 0,
  });

  const matchesQuery = useQuery({
    queryKey: queryKeys.matches.byStage(stageId),
    queryFn: () => fetchMatchesByStage(stageId),
    enabled: stageId.length > 0,
  });

  const pending = stageQuery.isPending || matchesQuery.isPending;
  const error = stageQuery.error ?? matchesQuery.error;

  return (
    <main id="main" className="page">
      <PageHead
        eyebrow={t('stageList.eyebrow')}
        title={
          stageQuery.data
            ? t('stageList.titleNamed', { name: stageQuery.data.name })
            : t('stageList.titleFallback')
        }
        back={
          stageQuery.data?.competitionId ? (
            <BackLink
              to={structureDeepLink({
                competitionId: stageQuery.data.competitionId,
                stageId,
              })}
            >
              {t('stageList.back')}
            </BackLink>
          ) : undefined
        }
      />

      {matchNotFoundNotice ? (
        <p className="ds-notice ds-notice--warning" role="alert">
          {matchNotFoundNotice}
        </p>
      ) : null}

      {pending && <LoadingState />}
      {error && <ErrorState error={error} />}
      {matchesQuery.data && (
        <MatchList matches={matchesQuery.data} stage={stageQuery.data} />
      )}
    </main>
  );
}

function MatchList({
  matches,
  stage,
}: {
  matches: MatchSummary[];
  stage?: StageOverview;
}) {
  const { t } = useTranslation('matches');
  const { t: tStructure } = useTranslation('structure');

  if (matches.length === 0) {
    return (
      <EmptyState title={t('stageList.emptyTitle')}>
        {t('stageList.emptyBody')}
      </EmptyState>
    );
  }

  return (
    <div>
      {matches.map((match) => (
        <StageMatchRow
          key={match.matchId}
          match={match}
          stage={stage}
          tStructure={tStructure}
        />
      ))}
    </div>
  );
}

function StageMatchRow({
  match,
  stage,
  tStructure,
}: {
  match: MatchSummary;
  stage?: StageOverview;
  tStructure: TFunction<'structure'>;
}) {
  const { t, i18n } = useTranslation('matches');
  const homeName = sideLabel(match.home);
  const awayName = sideLabel(match.away);
  const sporting = matchSportingContext(
    match,
    t,
    'stageList.matchday',
    stage,
    tStructure,
  );
  const when = matchScheduledLabel(match, i18n.language);
  const resultKind = matchResultTypeLabel(match);
  const asideLabel = match.score
    ? `${match.score.homeGoals}–${match.score.awayGoals}`
    : (when ?? t('stageList.vs'));

  const score = match.score ? (
    <MatchRowScore home={match.score.homeGoals} away={match.score.awayGoals} />
  ) : when ? (
    <MatchRowScore home={when} away="" muted />
  ) : (
    <MatchRowScore home={t('stageList.vs')} away="" muted />
  );

  const meta = [sporting, resultKind].filter(Boolean).join(' · ');

  return (
    <MatchRow
      to={`/matches/${match.matchId}`}
      ariaLabel={`${homeName} – ${awayName}, ${asideLabel}`}
      scoreMuted={match.score == null}
      home={{
        name: homeName,
        crest: (
          <TeamCrest
            name={homeName}
            logoMediaId={match.home.logoMediaId}
            primaryColor={match.home.primaryColor}
            size="sm"
          />
        ),
      }}
      away={{
        name: awayName,
        crest: (
          <TeamCrest
            name={awayName}
            logoMediaId={match.away.logoMediaId}
            primaryColor={match.away.primaryColor}
            size="sm"
          />
        ),
      }}
      score={score}
      aside={
        <>
          {meta ? <span>{meta}</span> : null}
          <MatchStatusBadge status={match.status} />
        </>
      }
    />
  );
}
