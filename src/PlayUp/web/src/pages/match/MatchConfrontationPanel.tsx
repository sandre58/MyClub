import { useTranslation } from 'react-i18next';
import { PanelHead } from '@myclub/design-system';
import { resultTypeLabel } from '../../i18n/enumLabels';
import type { MatchConfrontation } from '../../types';
import { formatScore } from '../../types/matches';

function entryLabel(name: string | null | undefined, fallback: string): string {
  const trimmed = name?.trim();
  return trimmed && trimmed.length > 0 ? trimmed : fallback;
}

function confrontationLegRowLabel(
  legIndex: number,
  t: ReturnType<typeof useTranslation<'matches'>>['t'],
): string {
  if (legIndex === 1) {
    return t('detail.confrontation.legLineFirst');
  }

  if (legIndex === 2) {
    return t('detail.confrontation.legLineSecond');
  }

  return t('detail.leg', { index: legIndex });
}

function latestCompletedLegIndex(confrontation: MatchConfrontation): number {
  return confrontation.legs.reduce((max, leg) => {
    if (leg.score == null) {
      return max;
    }

    return Math.max(max, leg.legIndex);
  }, 0);
}

export function MatchConfrontationPanel({
  confrontation,
}: {
  confrontation: MatchConfrontation;
}) {
  const { t } = useTranslation('matches');

  const aggregate = confrontation.aggregate;
  const firstName = entryLabel(
    aggregate?.firstEntryDisplayName,
    t('detail.confrontation.unknownEntry'),
  );
  const secondName = entryLabel(
    aggregate?.secondEntryDisplayName,
    t('detail.confrontation.unknownEntry'),
  );

  return (
    <section className="ds-panel" aria-labelledby="match-confrontation-heading">
      <PanelHead
        id="match-confrontation-heading"
        title={t('detail.confrontation.heading')}
      />

      <ul>
        {confrontation.legs.map((leg) => (
          <li key={leg.matchId} className="plain-row">
            <span>{confrontationLegRowLabel(leg.legIndex, t)}</span>
            {leg.score ? (
              <span>
                {formatScore(leg.score)}
                {leg.resultType && leg.resultType !== 'Played' ? (
                  <span> ({resultTypeLabel(leg.resultType)})</span>
                ) : null}
                {leg.extraTimePlayed ? (
                  <span className="caption">
                    {' '}
                    · {t('detail.confrontation.afterExtraTime')}
                  </span>
                ) : null}
                {leg.shootout ? (
                  <span className="caption">
                    {' '}
                    ·{' '}
                    {t('detail.confrontation.shootoutLine', {
                      score: formatScore(leg.shootout),
                    })}
                  </span>
                ) : null}
              </span>
            ) : (
              <span>{t('detail.confrontation.legPending')}</span>
            )}
          </li>
        ))}
      </ul>

      {aggregate ? (
        <div>
          <p>
            {aggregate.completedLegCount < 2
              ? t('detail.confrontation.afterLeg', {
                  index: latestCompletedLegIndex(confrontation),
                })
              : t('detail.confrontation.aggregateHeading')}
          </p>
          <p>
            {firstName}{' '}
            <span className="ds-num">{aggregate.firstEntryGoals}</span>
            <span aria-hidden="true">–</span>
            <span className="ds-num">{aggregate.secondEntryGoals}</span>{' '}
            {secondName}
          </p>
          {aggregate.tie ? (
            <ConfrontationTieLines
              aggregate={aggregate}
              firstName={firstName}
              secondName={secondName}
              t={t}
            />
          ) : null}
        </div>
      ) : null}
    </section>
  );
}

function ConfrontationTieLines({
  aggregate,
  firstName,
  secondName,
  t,
}: {
  aggregate: NonNullable<MatchConfrontation['aggregate']>;
  firstName: string;
  secondName: string;
  t: ReturnType<typeof useTranslation<'matches'>>['t'];
}) {
  const tie = aggregate.tie;
  if (!tie) {
    return null;
  }

  const awayFavoredName =
    tie.awayGoalsFavorsEntryId === aggregate.firstEntryId
      ? firstName
      : tie.awayGoalsFavorsEntryId === aggregate.secondEntryId
        ? secondName
        : null;

  return (
    <hgroup>
      {tie.levelAtAggregate && !tie.awayGoalsFavorsEntryId ? (
        <p>{t('detail.confrontation.levelAtAggregate')}</p>
      ) : null}
      {tie.awayGoalsRuleActive && awayFavoredName ? (
        <p>{t('detail.confrontation.awayGoals', { name: awayFavoredName })}</p>
      ) : null}
      {tie.decisiveLegExtraTimePlayed ? (
        <p>{t('detail.confrontation.afterExtraTime')}</p>
      ) : null}
      {tie.decisiveLegShootout ? (
        <p>
          {t('detail.confrontation.shootoutLine', {
            score: formatScore(tie.decisiveLegShootout),
          })}
        </p>
      ) : null}
    </hgroup>
  );
}
