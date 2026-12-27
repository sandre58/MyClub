import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import type { TFunction } from 'i18next';
import { OverviewPodium } from '../../playup-ui/components/OverviewPodium';
import {
  PanelHead,
  SelectableTile,
  Status,
  TextLink,
} from '@myclub/design-system';
import { CalendarIcon } from '../../playup-ui/icons/contentIcons';
import {
  ChevronRightIcon,
  ClassementsNavIcon,
  MatchesNavIcon,
} from '../../playup-ui/icons/shellIcons';
import { toIntlLocale } from '../../i18n/intlLocale';
import type {
  CompetitionOutcome,
  OverviewCalendarSummary,
  OverviewMatchLine,
  OverviewSportUnit,
  OverviewStandingCompact,
  StructureStageHubSummary,
  StructureView,
} from '../../types';
import {
  resolveOverviewSportUnitLabel,
  structureStageById,
} from '../../model/structure/schematic/cupRoundDisplayLabel';

export function OutcomePodiumPanel({
  outcome,
  href,
}: {
  outcome: CompetitionOutcome;
  href: string;
}) {
  const { t } = useTranslation('overview');
  const byRank = (rank: number) =>
    outcome.places.find((place) => place.rank === rank);

  const first = byRank(1);
  if (!first) {
    return null;
  }

  const isPodium = outcome.presentation === 'Podium';
  const second = isPodium ? byRank(2) : undefined;
  const third = isPodium ? byRank(3) : undefined;
  const winnerLabel = isPodium
    ? t('sport.outcomeChampionLabel')
    : t('sport.outcomeWinnerLabel');

  return (
    <section className="ds-panel" aria-labelledby="overview-outcome-podium">
      <PanelHead
        id="overview-outcome-podium"
        title={t('sport.outcomeTitle')}
        icon={<ClassementsNavIcon size="md" />}
      />
      {isPodium ? (
        <OverviewPodium
          testId="overview-outcome-podium"
          presentation={outcome.presentation}
          steps={[
            {
              rank: 1,
              name: first.displayName,
              subtitle: winnerLabel,
              testId: `overview-outcome-${first.entryId}`,
            },
            ...(second
              ? [
                  {
                    rank: 2 as const,
                    name: second.displayName,
                    testId: `overview-outcome-${second.entryId}`,
                  },
                ]
              : []),
            ...(third
              ? [
                  {
                    rank: 3 as const,
                    name: third.displayName,
                    testId: `overview-outcome-${third.entryId}`,
                  },
                ]
              : []),
          ]}
        />
      ) : (
        <div
          className="overview-outcome overview-outcome--winner"
          data-testid="overview-outcome-podium"
          data-presentation={outcome.presentation}
        >
          <div
            className="overview-outcome__hero"
            data-testid={`overview-outcome-${first.entryId}`}
          >
            <span
              className="overview-outcome__hero-rank ds-tabular"
              aria-hidden="true"
            >
              1
            </span>
            <p className="overview-outcome__hero-name">{first.displayName}</p>
            <p className="overview-outcome__hero-label">{winnerLabel}</p>
          </div>
        </div>
      )}
      <p className="overview-panel__footer">
        <TextLink to={href}>{t('sport.outcomeOpenFull')}</TextLink>
      </p>
    </section>
  );
}

export function StandingCompactPanel({
  standing,
  href,
}: {
  standing: OverviewStandingCompact;
  href: string;
}) {
  const { t } = useTranslation('overview');
  const tables = standing.tables;
  const isGroups = tables.length > 1 || tables[0]?.scope === 'Group';
  const [tableIndex, setTableIndex] = useState(0);
  const safeIndex = Math.min(tableIndex, Math.max(tables.length - 1, 0));
  const table = tables[safeIndex];
  if (!table) {
    return null;
  }

  const title =
    isGroups && table.groupName
      ? t('sport.standingGroupTitle', { name: table.groupName })
      : t('sport.standingTitle');

  return (
    <section className="ds-panel" aria-labelledby="overview-standing-compact">
      <PanelHead
        id="overview-standing-compact"
        title={title}
        icon={<ClassementsNavIcon size="md" />}
      />
      {tables.length > 1 && (
        <div
          className="overview-standing-nav"
          role="tablist"
          aria-label={t('sport.groupNav')}
        >
          {tables.map((candidate, index) => (
            <SelectableTile
              key={candidate.groupId ?? `${candidate.scope}-${index}`}
              type="button"
              role="tab"
              aria-selected={index === safeIndex}
              className="overview-standing-nav__tab"
              selected={index === safeIndex}
              onClick={() => setTableIndex(index)}
            >
              {candidate.groupName ?? t('sport.standingTitle')}
            </SelectableTile>
          ))}
        </div>
      )}
      <div className="overview-standing-wrap">
        <table className="overview-standing">
          <thead>
            <tr>
              <th scope="col" className="overview-standing__num">
                {t('sport.cols.position')}
              </th>
              <th scope="col">{t('sport.cols.team')}</th>
              <th scope="col" className="overview-standing__num">
                {t('sport.cols.played')}
              </th>
              <th scope="col" className="overview-standing__pts">
                {t('sport.cols.points')}
              </th>
            </tr>
          </thead>
          <tbody>
            {table.rows.map((row) => (
              <tr
                key={row.entryId}
                data-testid={`overview-standing-${row.entryId}`}
                className={
                  row.position === 1
                    ? 'overview-standing__row--leader'
                    : undefined
                }
              >
                <td className="overview-standing__num">{row.position}</td>
                <td className="overview-standing__team">{row.displayName}</td>
                <td className="overview-standing__num">{row.played}</td>
                <td className="overview-standing__pts">{row.points}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p className="overview-panel__footer">
        <TextLink to={href}>{t('sport.standingOpen')}</TextLink>
      </p>
    </section>
  );
}

export function CalendarSummaryPanel({
  summary,
  matchesHref,
}: {
  summary: OverviewCalendarSummary;
  matchesHref: string;
}) {
  const { t } = useTranslation('overview');
  const titleId = 'overview-calendar-summary';
  const next = summary.nextMatch;

  return (
    <section
      className="ds-panel overview-calendar"
      aria-labelledby={titleId}
      data-testid="overview-calendar-panel"
    >
      <PanelHead
        id={titleId}
        title={t('dimensions.calendar.title')}
        icon={<CalendarIcon size="md" />}
      />
      <p className="overview-calendar__totals">
        {t('dimensions.calendar.matchdays', { count: summary.matchdayCount })}
        {' · '}
        {t('dimensions.calendar.matches', { count: summary.matchCount })}
      </p>
      {summary.matchdays.length > 0 ? (
        <ul className="overview-calendar__matchdays">
          {summary.matchdays.map((matchday) => (
            <li key={matchday.matchdayNumber}>
              {t('dimensions.calendar.matchdayLine', {
                number: matchday.matchdayNumber,
                count: matchday.matchCount,
              })}
            </li>
          ))}
        </ul>
      ) : null}
      {next ? (
        <div className="overview-calendar__next">
          <p className="overview-calendar__next-heading">
            {t('dimensions.calendar.nextHeading')}
            {next.matchdayNumber != null
              ? ` · ${t('dimensions.calendar.nextMatchday', { number: next.matchdayNumber })}`
              : null}
          </p>
          <p className="overview-calendar__next-line">
            {t('dimensions.calendar.nextLine', {
              home: next.homeDisplayName,
              away: next.awayDisplayName,
            })}
          </p>
        </div>
      ) : null}
      <p className="overview-panel__footer">
        <TextLink to={matchesHref}>{t('dimensions.openMatches')}</TextLink>
      </p>
    </section>
  );
}

export function SportUnitPanel({
  kind,
  unit,
  matchesHref,
  structure,
}: {
  kind: 'recent' | 'next';
  unit: OverviewSportUnit | null;
  matchesHref: string;
  structure: StructureView | undefined;
}) {
  const { t } = useTranslation('overview');
  const { t: tStructure } = useTranslation('structure');
  const titleId =
    kind === 'recent' ? 'overview-recent-unit' : 'overview-next-unit';
  const title =
    kind === 'recent' ? t('sport.recentTitle') : t('sport.nextTitle');
  const empty =
    kind === 'recent' ? t('sport.recentEmpty') : t('sport.nextEmpty');
  const subtitle = unit
    ? sportUnitSubtitle(
        unit,
        t,
        unit.stageId ? structureStageById(structure, unit.stageId) : undefined,
        tStructure,
      )
    : null;

  return (
    <section className="ds-panel" aria-labelledby={titleId}>
      <PanelHead
        id={titleId}
        title={title}
        icon={<MatchesNavIcon size="md" />}
      />
      {subtitle ? (
        <p className="overview-sport-unit__subtitle">{subtitle}</p>
      ) : null}
      {unit == null || unit.matches.length === 0 ? (
        <p className="overview-sport-unit__empty">{empty}</p>
      ) : (
        <div className="overview-match-scroll">
          <SportMatchLineList matches={unit.matches} />
        </div>
      )}
      <p className="overview-panel__footer">
        <TextLink to={matchesHref}>{t('dimensions.openMatches')}</TextLink>
      </p>
    </section>
  );
}

function sportUnitSubtitle(
  unit: OverviewSportUnit,
  t: TFunction<'overview'>,
  structureStage: StructureStageHubSummary | undefined,
  tStructure: TFunction<'structure'>,
): string {
  const unitLabel = resolveOverviewSportUnitLabel(
    unit,
    structureStage,
    t,
    tStructure,
  );
  const countLabel = t('sport.unitMatchCount', { count: unit.matchCount });
  return `${unitLabel} · ${countLabel}`;
}

function SportMatchLineList({ matches }: { matches: OverviewMatchLine[] }) {
  const { t } = useTranslation('overview');
  const { i18n } = useTranslation();

  return (
    <ul className="overview-match-list">
      {matches.map((match) => {
        const score =
          match.score != null
            ? `${match.score.homeGoals}–${match.score.awayGoals}`
            : null;
        const isLive = match.status === 'Live';
        const isFinished = match.status === 'Finished';
        const scheduledLabel =
          match.scheduledAt != null
            ? formatMatchSchedule(
                match.scheduledAt,
                toIntlLocale(i18n.language),
              )
            : t('sport.scheduledUnset');

        return (
          <li key={match.matchId}>
            <Link
              className={
                isLive
                  ? 'overview-match overview-match--live'
                  : 'overview-match'
              }
              to={`/matches/${match.matchId}`}
              data-testid={`overview-match-${match.matchId}`}
            >
              <span className="overview-match__teams">
                <span className="overview-match__name">
                  {match.homeDisplayName}
                </span>
                <span className="overview-match__vs" aria-hidden="true">
                  –
                </span>
                <span className="overview-match__name">
                  {match.awayDisplayName}
                </span>
              </span>
              <span className="overview-match__aside">
                {isLive ? (
                  <Status
                    density="context"
                    tone="live"
                    variant="soft"
                    shape="rounded"
                  >
                    {t('sport.liveBadge')}
                  </Status>
                ) : isFinished && score ? (
                  <span className="overview-match__score">{score}</span>
                ) : (
                  <span className="overview-match__when">{scheduledLabel}</span>
                )}
                <span className="overview-match__chevron" aria-hidden="true">
                  <ChevronRightIcon size="sm" />
                </span>
              </span>
            </Link>
          </li>
        );
      })}
    </ul>
  );
}

function formatMatchSchedule(iso: string, locale: string): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) {
    return iso;
  }
  return new Intl.DateTimeFormat(locale, {
    dateStyle: 'short',
    timeStyle: 'short',
  }).format(date);
}
