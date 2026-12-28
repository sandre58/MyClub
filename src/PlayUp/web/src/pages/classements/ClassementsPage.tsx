import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { useParams, useSearchParams } from 'react-router-dom';
import { useEffect } from 'react';
import { fetchConsultation, fetchStructureView } from '../../api';
import { StatChipPanel } from '../../playup-ui/components/Chip';
import { MatchRow, MatchRowScore } from '../../playup-ui/components/MatchRow';
import { TextLink } from '@myclub/design-system';
import { PageHead } from '@myclub/design-system';
import { PanelHead } from '@myclub/design-system';
import { TeamCrest } from '../../playup-ui/TeamCrest';
import { RegulationIcon } from '../../playup-ui/icons/contentIcons';
import {
  ClassementsNavIcon,
  MatchesNavIcon,
} from '../../playup-ui/icons/shellIcons';
import {
  completionModeLabel,
  competitionStatusLabel,
  structureFormatKindLabel,
} from '../../i18n/enumLabels';
import { queryKeys } from '../../queryKeys';
import { sideLabel } from '../../types';
import type {
  ConsultationResult,
  ConsultationStandingRow,
  ConsultationStandingTable,
  ConsultationStandingsSection,
  ConsultationView,
  StructureRegulationSummary,
} from '../../types';
import { EmptyState, ErrorState, LoadingState } from '../../ui';
import '../plain.css';

/**
 * Standings workspace — GET /consultation (+ structure for standing points scale).
 * Presents Read facts only. Never recalculates rank or invents points.
 */
export function ClassementsPage() {
  const { competitionId = '' } = useParams();
  const { t } = useTranslation('classements');

  const query = useQuery({
    queryKey: queryKeys.competitions.consultation(competitionId),
    queryFn: () => fetchConsultation(competitionId),
    enabled: competitionId.length > 0,
  });

  return (
    <main id="main" className="page">
      {query.isPending && !query.data && <LoadingState label={t('loading')} />}
      {query.isError && !query.data && <ErrorState error={query.error} />}
      {query.data && <ClassementsView data={query.data} />}
    </main>
  );
}

function ClassementsView({ data }: { data: ConsultationView }) {
  const { t } = useTranslation('classements');
  const [searchParams] = useSearchParams();
  const focusStageId = searchParams.get('stage')?.trim() || null;
  const structureHref = `/competitions/${data.competitionId}/structure`;

  const orgQuery = useQuery({
    queryKey: queryKeys.competitions.structure(data.competitionId),
    queryFn: () => fetchStructureView(data.competitionId),
  });

  return (
    <div className="ds-page">
      <PageHead title={t('title')} />

      <ContextBand data={data} />

      <StandingsSection
        standings={data.standings}
        focusStageId={focusStageId}
      />

      <div className="ds-grid-2 ds-grid-2--major">
        <LastMatchdayPanel
          results={data.results}
          matchesHref={`/competitions/${data.competitionId}/matches`}
        />
        <RegulationPanel
          href={structureHref}
          regulation={orgQuery.data?.regulation ?? null}
          loading={orgQuery.isPending}
        />
      </div>
    </div>
  );
}

function ContextBand({ data }: { data: ConsultationView }) {
  const { t } = useTranslation('classements');
  const formatText =
    data.formatKind != null
      ? structureFormatKindLabel(data.formatKind)
      : data.structure.stages.length === 0
        ? t('context.notConfigured')
        : t('context.partialStructure');

  return (
    <ul className="plain-row" aria-label={data.name}>
      <li>{data.name}</li>
      <li>{competitionStatusLabel(data.status)}</li>
      <li className="caption">
        {t('context.format')}: {formatText}
      </li>
      {data.completionMode != null ? (
        <li className="caption">{completionModeLabel(data.completionMode)}</li>
      ) : null}
    </ul>
  );
}

function StandingsSection({
  standings,
  focusStageId,
}: {
  standings: ConsultationStandingsSection;
  focusStageId: string | null;
}) {
  const { t } = useTranslation('classements');

  if (!standings.applicable) {
    const reasonKey = standings.notApplicableReason;
    const reason =
      reasonKey === 'CupFormat' || reasonKey === 'NoStructure'
        ? t(`notApplicable.${reasonKey}`)
        : t('notApplicable.unknown');

    return (
      <section className="ds-panel" aria-labelledby="classements-na">
        <PanelHead
          id="classements-na"
          title={t('notApplicable.title')}
          icon={<ClassementsNavIcon size="md" />}
        />
        <EmptyState title={reason} />
      </section>
    );
  }

  if (standings.tables.length === 0) {
    return (
      <section className="ds-panel" aria-labelledby="classements-empty">
        <PanelHead
          id="classements-empty"
          title={t('table.overall')}
          icon={<ClassementsNavIcon size="md" />}
        />
        <EmptyState title={t('empty')} hint={t('emptyHint')} />
      </section>
    );
  }

  return <StandingsTables standings={standings} focusStageId={focusStageId} />;
}

function StandingsTables({
  standings,
  focusStageId,
}: {
  standings: ConsultationStandingsSection;
  focusStageId: string | null;
}) {
  useEffect(() => {
    const scrollKey = standings.tables
      .map((table) => tableKey(table))
      .find((key) => key.startsWith(`${focusStageId}:`));
    if (scrollKey) {
      const element = document.getElementById(`standings-panel-${scrollKey}`);
      element?.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
      element?.focus({ preventScroll: true });
    }
  }, [focusStageId, standings.tables]);

  return (
    <div className="plain-stack" data-testid="standings-tables">
      {standings.tables.map((table) => (
        <StandingTableBlock key={tableKey(table)} table={table} />
      ))}
    </div>
  );
}

function tableKey(table: ConsultationStandingTable): string {
  return `${table.stageId}:${table.groupId ?? table.scope}`;
}

function StandingTableBlock({ table }: { table: ConsultationStandingTable }) {
  const { t } = useTranslation('classements');
  const heading =
    table.scope === 'Group' && table.groupName
      ? t('table.group', { name: table.groupName })
      : table.scope === 'Overall'
        ? t('table.overall')
        : t('table.stage', { name: table.stageName });

  const panelId = tableKey(table);
  return (
    <section
      id={`standings-panel-${panelId}`}
      tabIndex={-1}
      className="ds-panel"
      aria-labelledby={`standings-${panelId}`}
    >
      <PanelHead
        id={`standings-${tableKey(table)}`}
        title={heading}
        icon={<ClassementsNavIcon size="md" />}
      />
      {table.stageName && table.scope === 'Group' ? (
        <p className="caption">{table.stageName}</p>
      ) : null}

      {table.rows.length === 0 ? (
        <EmptyState title={t('empty')} hint={t('emptyHint')} />
      ) : (
        <div>
          <table className="plain-table">
            <thead>
              <tr>
                <th scope="col" aria-label={t('columns.position')} />
                <th scope="col">{t('columns.team')}</th>
                <th scope="col" className="ds-num">
                  {t('columns.played')}
                </th>
                <th scope="col" className="ds-num">
                  {t('columns.wins')}
                </th>
                <th scope="col" className="ds-num">
                  {t('columns.draws')}
                </th>
                <th scope="col" className="ds-num">
                  {t('columns.losses')}
                </th>
                <th scope="col" className="ds-num">
                  {t('columns.goalsFor')}
                </th>
                <th scope="col" className="ds-num">
                  {t('columns.goalsAgainst')}
                </th>
                <th scope="col" className="ds-num">
                  {t('columns.goalDifference')}
                </th>
                <th scope="col">{t('columns.points')}</th>
              </tr>
            </thead>
            <tbody>
              {table.rows.map((row) => (
                <StandingRow key={row.entryId} row={row} />
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}

function StandingRow({ row }: { row: ConsultationStandingRow }) {
  return (
    <tr data-rank={row.position} data-testid={`standing-row-${row.entryId}`}>
      <td className="ds-num">{row.position}</td>
      <td>
        <span>
          <span>{row.displayName}</span>
        </span>
      </td>
      <td className="ds-num">{row.played}</td>
      <td className="ds-num">{row.wins}</td>
      <td className="ds-num">{row.draws}</td>
      <td className="ds-num">{row.losses}</td>
      <td className="ds-num">{row.goalsFor}</td>
      <td className="ds-num">{row.goalsAgainst}</td>
      <td className="ds-num">{formatSigned(row.goalDifference)}</td>
      <td className="ds-num">{row.points}</td>
    </tr>
  );
}

function LastMatchdayPanel({
  results,
  matchesHref,
}: {
  results: ConsultationResult[];
  matchesHref: string;
}) {
  const { t } = useTranslation('classements');
  const slice = selectLastMatchday(results);
  const heading =
    slice == null
      ? t('lastMatchday.title')
      : (slice.contextLabel ??
        (slice.matchdayNumber != null
          ? t('lastMatchday.matchday', { n: slice.matchdayNumber })
          : t('lastMatchday.title')));

  return (
    <section className="ds-panel" aria-labelledby="classements-last-matchday">
      <PanelHead
        id="classements-last-matchday"
        title={heading}
        icon={<MatchesNavIcon size="md" />}
      />

      {!slice || slice.matches.length === 0 ? (
        <EmptyState title={t('lastMatchday.empty')} />
      ) : (
        <div>
          {slice.matches.map((match) => (
            <ConsultationMatchRow key={match.matchId} match={match} />
          ))}
        </div>
      )}

      <div className="caption">
        <TextLink to={matchesHref}>{t('lastMatchday.openMatches')}</TextLink>
      </div>
    </section>
  );
}

function ConsultationMatchRow({ match }: { match: ConsultationResult }) {
  const { t } = useTranslation('classements');
  const homeName = sideLabel(match.home);
  const awayName = sideLabel(match.away);
  const note =
    match.resultType === 'Forfeit' || match.resultType === 'WalkOver'
      ? t(`lastMatchday.resultType.${match.resultType}`)
      : null;
  const scoreLabel =
    match.score != null
      ? `${match.score.homeGoals}–${match.score.awayGoals}`
      : t('lastMatchday.pending');

  const score =
    match.score != null ? (
      <MatchRowScore
        home={match.score.homeGoals}
        away={match.score.awayGoals}
      />
    ) : (
      <MatchRowScore home={t('lastMatchday.pending')} away="" muted />
    );

  return (
    <MatchRow
      to={`/matches/${match.matchId}`}
      ariaLabel={`${homeName} – ${awayName}, ${scoreLabel}`}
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
      aside={note ? <span>{note}</span> : null}
    />
  );
}

function RegulationPanel({
  href,
  regulation,
  loading,
}: {
  href: string;
  regulation: StructureRegulationSummary | null;
  loading: boolean;
}) {
  const { t } = useTranslation('classements');

  return (
    <section className="ds-panel" aria-labelledby="classements-regulation">
      <PanelHead
        id="classements-regulation"
        title={t('regulation.title')}
        icon={<RegulationIcon size="md" />}
      />

      <p className="caption">{t('regulation.lede')}</p>

      {regulation ? (
        <>
          <p>{t('regulation.pointsHeading')}</p>
          <ul className="ds-chip-panel-list">
            <PointsChip
              tone="win"
              value={regulation.winPoints}
              label={t('regulation.pointsWin')}
            />
            <PointsChip
              tone="draw"
              value={regulation.drawPoints}
              label={t('regulation.pointsDraw')}
            />
            <PointsChip
              tone="loss"
              value={regulation.lossPoints}
              label={t('regulation.pointsLoss')}
            />
          </ul>
          <dl>
            <div>
              <dt>{t('regulation.match')}</dt>
              <dd>
                {t('regulation.matchValue', {
                  periods: regulation.numberOfPeriods,
                  duration: regulation.durationPerPeriod,
                })}
              </dd>
            </div>
            <div>
              <dt>{t('regulation.teams')}</dt>
              <dd>
                {t('regulation.teamsValue', {
                  min: regulation.minimumTeams,
                  max: regulation.maximumTeams,
                })}
              </dd>
            </div>
          </dl>
          <p className="caption">{t('regulation.rankingHint')}</p>
        </>
      ) : loading ? (
        <LoadingState size="region" label={t('regulation.loading')} />
      ) : (
        <p className="caption">{t('regulation.unavailable')}</p>
      )}

      <div className="caption">
        <TextLink to={href}>{t('regulation.openStructure')}</TextLink>
      </div>
    </section>
  );
}

function PointsChip({
  value,
  label,
  tone,
}: {
  value: number;
  label: string;
  tone: 'win' | 'draw' | 'loss';
}) {
  const { t } = useTranslation('classements');

  return (
    <StatChipPanel
      tone={tone}
      value={t('regulation.pointsValue', { value })}
      label={label}
    />
  );
}

/**
 * Last matchday slice — presentation only.
 * Uses the highest matchdayNumber from the Read payload when present;
 * otherwise groups by the last contextLabel in Read order.
 */
function selectLastMatchday(results: ConsultationResult[]): {
  matchdayNumber: number | null;
  contextLabel: string | null;
  matches: ConsultationResult[];
} | null {
  if (results.length === 0) {
    return null;
  }

  const numbered = results.filter((r) => r.matchdayNumber != null);
  if (numbered.length > 0) {
    const maxDay = Math.max(...numbered.map((r) => r.matchdayNumber as number));
    const matches = results.filter((r) => r.matchdayNumber === maxDay);
    return {
      matchdayNumber: maxDay,
      contextLabel: matches.find((m) => m.contextLabel)?.contextLabel ?? null,
      matches,
    };
  }

  const last = results[results.length - 1];
  const label = last.contextLabel;
  if (label) {
    return {
      matchdayNumber: null,
      contextLabel: label,
      matches: results.filter((r) => r.contextLabel === label),
    };
  }

  return {
    matchdayNumber: null,
    contextLabel: null,
    matches: results,
  };
}

/** Display helper only — does not recompute Diff from BP/BC. */
function formatSigned(value: number): string {
  if (value > 0) {
    return `+${value}`;
  }
  return String(value);
}
