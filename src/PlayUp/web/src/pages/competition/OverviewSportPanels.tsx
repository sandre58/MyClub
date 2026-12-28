import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import type { TFunction } from 'i18next';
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
  const places = [1, 2, 3]
    .map(byRank)
    .filter((place) => place != null)
    .slice(0, isPodium ? 3 : 1);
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
      <div
        className="plain-stack"
        data-testid="overview-outcome-podium"
        data-presentation={outcome.presentation}
      >
        {places.map((place) => (
          <p
            key={place.entryId}
            className="plain-row"
            data-testid={`overview-outcome-${place.entryId}`}
          >
            <span className="ds-num">{place.rank}</span>
            <strong>{place.displayName}</strong>
            {place.rank === 1 ? (
              <span className="caption">{winnerLabel}</span>
            ) : null}
          </p>
        ))}
      </div>
      <p>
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
          className="plain-row"
          role="tablist"
          aria-label={t('sport.groupNav')}
        >
          {tables.map((candidate, index) => (
            <SelectableTile
              key={candidate.groupId ?? `${candidate.scope}-${index}`}
              type="button"
              role="tab"
              aria-selected={index === safeIndex}
              selected={index === safeIndex}
              onClick={() => setTableIndex(index)}
            >
              {candidate.groupName ?? t('sport.standingTitle')}
            </SelectableTile>
          ))}
        </div>
      )}
      <div>
        <table className="plain-table">
          <thead>
            <tr>
              <th scope="col">{t('sport.cols.position')}</th>
              <th scope="col">{t('sport.cols.team')}</th>
              <th scope="col">{t('sport.cols.played')}</th>
              <th scope="col">{t('sport.cols.points')}</th>
            </tr>
          </thead>
          <tbody>
            {table.rows.map((row) => (
              <tr
                key={row.entryId}
                data-testid={`overview-standing-${row.entryId}`}
              >
                <td>{row.position}</td>
                <td>{row.displayName}</td>
                <td>{row.played}</td>
                <td>{row.points}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p className="caption">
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
      className="ds-panel"
      aria-labelledby={titleId}
      data-testid="overview-calendar-panel"
    >
      <PanelHead
        id={titleId}
        title={t('dimensions.calendar.title')}
        icon={<CalendarIcon size="md" />}
      />
      <p className="caption">
        {t('dimensions.calendar.matchdays', { count: summary.matchdayCount })}
        {' · '}
        {t('dimensions.calendar.matches', { count: summary.matchCount })}
      </p>
      {summary.matchdays.length > 0 ? (
        <ul>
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
        <div>
          <p>
            {t('dimensions.calendar.nextHeading')}
            {next.matchdayNumber != null
              ? ` · ${t('dimensions.calendar.nextMatchday', { number: next.matchdayNumber })}`
              : null}
          </p>
          <p>
            {t('dimensions.calendar.nextLine', {
              home: next.homeDisplayName,
              away: next.awayDisplayName,
            })}
          </p>
        </div>
      ) : null}
      <p className="caption">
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
      {subtitle ? <p className="caption">{subtitle}</p> : null}
      {unit == null || unit.matches.length === 0 ? (
        <p className="caption">{empty}</p>
      ) : (
        <div>
          <SportMatchLineList matches={unit.matches} />
        </div>
      )}
      <p className="caption">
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
    <ul>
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
              className="plain-row"
              to={`/matches/${match.matchId}`}
              data-testid={`overview-match-${match.matchId}`}
            >
              <span className="plain-row">
                <span>{match.homeDisplayName}</span>
                <span aria-hidden="true">–</span>
                <span>{match.awayDisplayName}</span>
              </span>
              <span>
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
                  <span>{score}</span>
                ) : (
                  <span>{scheduledLabel}</span>
                )}
                <span aria-hidden="true">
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
