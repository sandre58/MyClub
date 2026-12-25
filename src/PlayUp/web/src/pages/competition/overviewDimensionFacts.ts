import type { TFunction } from 'i18next';
import type {
  OverviewReferenceStageGameRules,
  OverviewView,
} from '../../types';

export function buildStructureCondensedMetrics({
  t,
  formatKind,
  stages,
  stageNames,
  groupCount,
  roundCount,
  matchdayCount,
  swissRoundCount,
}: {
  t: TFunction<'overview'>;
  formatKind: string | undefined;
  stages: OverviewView['operationalFocus']['stages'];
  stageNames: string[];
  groupCount: number;
  roundCount: number;
  matchdayCount: number;
  swissRoundCount: number;
}): string[] {
  const metrics: string[] = [];
  const push = (value: string | null | undefined) => {
    if (value && metrics.length < 3) {
      metrics.push(value);
    }
  };

  const phasesLabel =
    stages.length > 0
      ? stageNames.length > 0
        ? t('dimensions.structure.phasesDetail', {
            count: stages.length,
            names: stageNames.join(' · '),
          })
        : t('dimensions.structure.phases', { count: stages.length })
      : null;

  switch (formatKind) {
    case 'Championship':
      push(phasesLabel);
      if (matchdayCount > 0) {
        push(t('dimensions.structure.matchdays', { count: matchdayCount }));
      }
      if (groupCount > 0) {
        push(t('dimensions.structure.groups', { count: groupCount }));
      }
      break;
    case 'Groups':
      push(phasesLabel);
      if (groupCount > 0) {
        push(t('dimensions.structure.groups', { count: groupCount }));
      }
      if (matchdayCount > 0) {
        push(t('dimensions.structure.matchdays', { count: matchdayCount }));
      }
      break;
    case 'Cup':
      push(phasesLabel);
      if (roundCount > 0) {
        push(t('dimensions.structure.rounds', { count: roundCount }));
      }
      break;
    case 'Swiss':
      push(phasesLabel);
      if (swissRoundCount > 0 || matchdayCount > 0) {
        push(
          t('dimensions.structure.swissRounds', {
            generated: matchdayCount,
            planned: swissRoundCount,
          }),
        );
      }
      break;
    default:
      push(phasesLabel);
      if (groupCount > 0) {
        push(t('dimensions.structure.groups', { count: groupCount }));
      }
      if (roundCount > 0) {
        push(t('dimensions.structure.rounds', { count: roundCount }));
      }
      if (matchdayCount > 0) {
        push(t('dimensions.structure.matchdays', { count: matchdayCount }));
      }
      break;
  }

  return metrics;
}

/** Text facts for In-progress Regulation (points rendered separately as chips). */
export function buildGameRegulationTextFacts(
  rules: OverviewReferenceStageGameRules,
  t: TFunction<'overview'>,
): string[] {
  const facts: string[] = [];
  const push = (value: string | null | undefined) => {
    if (value && facts.length < 3) {
      facts.push(value);
    }
  };

  const duration = t('dimensions.regulation.formatDuration', {
    periods: rules.numberOfPeriods,
    duration: rules.durationPerPeriod,
  });

  if (rules.formatKind === 'Cup') {
    const legsLabel =
      rules.numberOfLegs >= 2
        ? rules.aggregateScoring
          ? t('dimensions.regulation.twoLegsAggregate')
          : t('dimensions.regulation.twoLegs')
        : t('dimensions.regulation.elimination');
    push(
      rules.variesByRound
        ? `${legsLabel} · ${t('dimensions.regulation.variesByRound')}`
        : legsLabel,
    );
    push(duration);

    const extras: string[] = [];
    if (rules.hasExtraTime || rules.hasTieExtraTime) {
      extras.push(t('dimensions.regulation.extraTime'));
    }
    if (rules.hasPenaltyShootout || rules.hasTiePenaltyShootout) {
      extras.push(t('dimensions.regulation.penalties'));
    }
    if (extras.length > 0) {
      push(extras.join(' · '));
    }
    return facts;
  }

  push(duration);
  if (
    rules.formatKind === 'Swiss' &&
    rules.swissPlannedRounds != null &&
    rules.swissPlannedRounds > 0
  ) {
    push(
      t('dimensions.regulation.swissPlannedRounds', {
        count: rules.swissPlannedRounds,
      }),
    );
  }

  return facts;
}
