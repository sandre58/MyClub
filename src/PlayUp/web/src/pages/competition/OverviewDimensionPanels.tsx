import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { TeamCrest } from '../../playup-ui/TeamCrest';
import { PanelHead, TextLink, Tooltip } from '@myclub/design-system';
import { StatChipPanel } from '../../playup-ui/components/Chip';
import {
  OverviewAttentionIcon,
  RegulationIcon,
  StructureIcon,
  TeamsIcon,
} from '../../playup-ui/icons/contentIcons';
import { structureFormatKindLabel } from '../../i18n/enumLabels';
import type {
  OverviewAction,
  OverviewDimension,
  OverviewReferenceStageGameRules,
  OverviewView,
  StructureEntry,
  StructureFormatKind,
} from '../../types';
import { ActionButtons } from './OverviewActionSections';
import {
  buildGameRegulationTextFacts,
  buildStructureCondensedMetrics,
} from './overviewDimensionFacts';
import type { ActionRunner } from './useOverviewActionRunner';

export function RegulationDimensionCard({
  variant = 'construction',
  regulation,
  gameRules,
  href,
  hrefLabel,
  actions,
  actionRunner,
}: {
  variant?: 'construction' | 'game';
  regulation: OverviewView['constructionDimensions']['regulation'];
  gameRules?: OverviewReferenceStageGameRules | null;
  href: string;
  hrefLabel: string;
  actions: OverviewAction[];
  actionRunner: ActionRunner;
}) {
  const { t } = useTranslation('overview');

  if (variant === 'game') {
    if (!gameRules) {
      return null;
    }

    const isCup = gameRules.formatKind === 'Cup';
    const textFacts = buildGameRegulationTextFacts(gameRules, t);
    const showPoints = !isCup;

    return (
      <article
        className="ds-panel"
        aria-labelledby="overview-regulation"
        data-testid="overview-regulation-game"
      >
        <PanelHead
          id="overview-regulation"
          title={t('dimensions.regulation.title')}
          icon={<RegulationIcon size="md" />}
        />
        <div>
          {showPoints && (
            <ul className="ds-chip-panel-list ds-chip-panel-list--emphasis">
              <PointsChip
                tone="win"
                value={gameRules.winPoints}
                label={t('dimensions.regulation.pointsWin')}
              />
              <PointsChip
                tone="draw"
                value={gameRules.drawPoints}
                label={t('dimensions.regulation.pointsDraw')}
              />
              <PointsChip
                tone="loss"
                value={gameRules.lossPoints}
                label={t('dimensions.regulation.pointsLoss')}
              />
            </ul>
          )}
          {textFacts.length > 0 && (
            <ul className="plain-list">
              {textFacts.map((fact) => (
                <li key={fact}>{fact}</li>
              ))}
            </ul>
          )}
        </div>
        <p className="caption">
          <OverviewLink to={href}>{hrefLabel}</OverviewLink>
        </p>
      </article>
    );
  }

  const competition = regulation.competition;

  return (
    <article
      className="ds-panel"
      aria-labelledby="overview-regulation"
      data-testid="overview-regulation-construction"
    >
      <PanelHead
        id="overview-regulation"
        title={t('dimensions.regulation.title')}
        icon={<RegulationIcon size="md" />}
      />
      <ul className="ds-chip-panel-list">
        <PointsChip
          tone="win"
          value={competition.winPoints}
          label={t('dimensions.regulation.pointsWin')}
        />
        <PointsChip
          tone="draw"
          value={competition.drawPoints}
          label={t('dimensions.regulation.pointsDraw')}
        />
        <PointsChip
          tone="loss"
          value={competition.lossPoints}
          label={t('dimensions.regulation.pointsLoss')}
        />
      </ul>
      <p className="caption">
        {t('dimensions.regulation.formatDuration', {
          periods: competition.numberOfPeriods,
          duration: competition.durationPerPeriod,
        })}
      </p>
      <ActionButtons actions={actions} actionRunner={actionRunner} />
      <p className="caption">
        <OverviewLink to={href}>{hrefLabel}</OverviewLink>
      </p>
    </article>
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
  const { t } = useTranslation('overview');

  return (
    <StatChipPanel
      tone={tone}
      value={t('dimensions.regulation.pointsValue', { value })}
      label={label}
    />
  );
}

/** Exit link toward the owning workspace — right-aligned. */
function OverviewLink({ to, children }: { to: string; children: ReactNode }) {
  return <TextLink to={to}>{children}</TextLink>;
}

export function TeamsPanel({
  variant = 'construction',
  dimension,
  entries,
  href,
  hrefLabel,
  actions,
  actionRunner,
}: {
  variant?: 'construction' | 'identity';
  dimension: OverviewDimension;
  entries: StructureEntry[];
  href: string;
  hrefLabel: string;
  actions: OverviewAction[];
  actionRunner: ActionRunner;
}) {
  const { t } = useTranslation('overview');
  const identity = variant === 'identity';
  const activeCount = Number(dimension.facts.activeCount ?? '0');
  const minimumTeams = Number(dimension.facts.minimumTeams ?? '0');
  const activeEntries = entries.filter((entry) => entry.status === 'Active');
  const preview = activeEntries.slice(0, 6);
  const overflow = Math.max(0, activeCount - preview.length);
  const belowMinimum = minimumTeams > 0 && activeCount < minimumTeams;

  return (
    <article className="ds-panel" aria-labelledby="overview-teams">
      <PanelHead
        id="overview-teams"
        title={t('dimensions.teams.title')}
        icon={<TeamsIcon size="md" />}
      />
      <p className="plain-row">
        <span className="ds-num">{activeCount}</span>
        <span>
          {identity
            ? t('dimensions.teams.figureLabelIdentity')
            : t('dimensions.teams.figureLabel')}
        </span>
      </p>
      {preview.length > 0 && (
        <ul
          className="plain-row"
          aria-label={
            identity
              ? t('dimensions.teams.crestsLabelIdentity')
              : t('dimensions.teams.crestsLabel')
          }
        >
          {preview.map((entry) => (
            <li key={entry.entryId}>
              <Tooltip content={entry.displayName}>
                <TeamCrest
                  name={entry.displayName}
                  logoMediaId={entry.logoMediaId}
                  primaryColor={entry.primaryColor}
                  size="sm"
                />
              </Tooltip>
            </li>
          ))}
          {overflow > 0 && <li>+{overflow}</li>}
        </ul>
      )}
      {!identity && belowMinimum && (
        <p>
          <OverviewAttentionIcon size="sm" aria-hidden="true" />
          {t('dimensions.teams.minimumRequired', { minimumTeams })}
        </p>
      )}
      {!identity && (
        <ActionButtons actions={actions} actionRunner={actionRunner} />
      )}
      <p className="caption">
        <OverviewLink to={href}>{hrefLabel}</OverviewLink>
      </p>
    </article>
  );
}

/**
 * Structure — editorial rows (construction) or one-line facts (in-progress condensed).
 * Detailed matchdays / group names absent from Read — not invented here.
 */
export function StructurePanel({
  variant = 'construction',
  dimension,
  stages,
  matchTotal,
  href,
  hrefLabel,
  actions,
  actionRunner,
}: {
  variant?: 'construction' | 'condensed';
  dimension: OverviewDimension;
  stages: OverviewView['operationalFocus']['stages'];
  matchTotal: number;
  href: string;
  hrefLabel: string;
  actions: OverviewAction[];
  actionRunner: ActionRunner;
}) {
  const { t } = useTranslation('overview');
  const formatKind = dimension.facts.formatKind;
  const formatConfigured = Boolean(formatKind) && formatKind !== 'None';
  const groupCount = Number(dimension.facts.groupCount ?? '0');
  const roundCount = Number(dimension.facts.roundCount ?? '0');
  const matchdayCount = Number(dimension.facts.matchdayCount ?? '0');
  const slotCount = Number(dimension.facts.slotCount ?? '0');
  const swissRoundCount = Number(dimension.facts.swissRoundCount ?? '0');
  const swissByeCount = Number(dimension.facts.swissByeCount ?? '0');
  const stageNames = stages.map((stage) => stage.name).filter(Boolean);

  if (variant === 'condensed') {
    const formatLabel =
      formatConfigured && formatKind
        ? structureFormatKindLabel(formatKind as StructureFormatKind)
        : t('dimensions.structure.none');
    const metrics = buildStructureCondensedMetrics({
      t,
      formatKind,
      stages,
      stageNames,
      groupCount,
      roundCount,
      matchdayCount,
      swissRoundCount,
    });

    return (
      <article
        className="ds-panel"
        aria-labelledby="overview-structure"
        data-testid="overview-structure-condensed"
      >
        <PanelHead
          id="overview-structure"
          title={t('dimensions.structure.title')}
          icon={<StructureIcon size="md" />}
        />
        <div>
          <p className="ds-num" data-testid="overview-structure-format">
            {formatLabel}
          </p>
          {metrics.length > 0 && (
            <ul className="plain-list">
              {metrics.map((metric) => (
                <li key={metric}>{metric}</li>
              ))}
            </ul>
          )}
        </div>
        <p className="caption">
          <OverviewLink to={href}>{hrefLabel}</OverviewLink>
        </p>
      </article>
    );
  }

  return (
    <article
      className="ds-panel"
      aria-labelledby="overview-structure"
      data-testid="overview-structure-construction"
    >
      <PanelHead
        id="overview-structure"
        title={t('dimensions.structure.title')}
        icon={<StructureIcon size="md" />}
      />
      <ul className="plain-list">
        <StructureFactRow
          label={
            formatConfigured
              ? structureFormatKindLabel(formatKind as StructureFormatKind)
              : t('dimensions.structure.none')
          }
          detail={
            stageNames.length > 0
              ? t('dimensions.structure.phasesDetail', {
                  count: stages.length,
                  names: stageNames.join(' · '),
                })
              : undefined
          }
        />
        {groupCount > 0 && (
          <StructureFactRow
            label={t('dimensions.structure.groups', { count: groupCount })}
          />
        )}
        {roundCount > 0 && (
          <StructureFactRow
            label={t('dimensions.structure.rounds', { count: roundCount })}
          />
        )}
        {formatKind === 'Swiss' && swissRoundCount > 0 && (
          <StructureFactRow
            label={t('dimensions.structure.swissRounds', {
              generated: matchdayCount,
              planned: swissRoundCount,
            })}
          />
        )}
        {formatKind !== 'Swiss' && matchdayCount > 0 && (
          <StructureFactRow
            label={t('dimensions.structure.matchdays', {
              count: matchdayCount,
            })}
          />
        )}
        {formatKind === 'Swiss' && swissByeCount > 0 && (
          <StructureFactRow
            label={t('dimensions.structure.swissByes', {
              count: swissByeCount,
            })}
            detail={t('dimensions.structure.swissByesHint')}
          />
        )}
        {slotCount > 0 && (
          <StructureFactRow
            label={t('dimensions.structure.slots', { count: slotCount })}
          />
        )}
        <StructureFactRow
          label={
            matchTotal > 0
              ? t('dimensions.structure.matches', { count: matchTotal })
              : t('dimensions.structure.matchesNone')
          }
        />
      </ul>
      <ActionButtons actions={actions} actionRunner={actionRunner} />
      <p className="caption">
        <OverviewLink to={href}>{hrefLabel}</OverviewLink>
      </p>
    </article>
  );
}

function StructureFactRow({
  label,
  detail,
}: {
  label: string;
  detail?: string;
}) {
  return (
    <li>
      <span>{label}</span>
      {detail && <span>{detail}</span>}
    </li>
  );
}
