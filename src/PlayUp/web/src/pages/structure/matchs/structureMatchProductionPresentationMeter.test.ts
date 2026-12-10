import { describe, expect, it } from 'vitest';

import type {
  StructureMatchProductionGauge,
  StructureStageHubSummary,
} from '../../../types';
import { resolveMatchProductionMeterText } from './structureMatchProductionPresentation';

const t = ((key: string, options?: { count?: number }) => {
  if (
    key === 'fiche.operational.production.stateMessage.partial' &&
    options?.count != null
  ) {
    return options.count === 1
      ? `Il reste ${options.count} match à créer.`
      : `Il reste ${options.count} matchs à créer.`;
  }
  return key;
}) as Parameters<typeof resolveMatchProductionMeterText>[0];

function stageWithMeter(
  gauge: StructureMatchProductionGauge,
  partial: Partial<StructureStageHubSummary> = {},
): StructureStageHubSummary {
  return {
    stageId: 'stage',
    name: 'Cup',
    status: 'Ready',
    teamCount: 8,
    matchCount: 4,
    numberOfPeriods: 2,
    durationPerPeriod: 45,
    hasExtraTime: false,
    hasPenaltyShootout: false,
    hasDrawRules: false,
    hasQualificationRules: false,
    qualificationPathCount: 0,
    hasProgressionRules: false,
    progressionPathCount: 0,
    hasTieFormat: false,
    formatKind: 'Cup',
    cupShape: { firstRoundConfrontations: 4, roundCount: 3, thirdPlace: true },
    materialize: {
      commandCode: 'MaterializeFromOccupiedSlots',
      labelVariant: 'create',
      determinedCount: 4,
      eligibleCount: 2,
      materializedCount: 4,
      commandEnabled: true,
      confrontations: [],
      creatableRoundRemainingMatchSlots: 2,
    },
    ...partial,
  };
}

describe('resolveMatchProductionMeterText remaining count', () => {
  it('uses creatable round remaining for shaped multi-round cup gauges', () => {
    const gauge: StructureMatchProductionGauge = {
      current: 4,
      capacity: 8,
      messageCode: 'Partial',
      messageKind: 'info',
    };
    const stage = stageWithMeter(gauge);

    expect(
      resolveMatchProductionMeterText(t, gauge, 'materialized', stage),
    ).toBe('Il reste 2 matchs à créer.');
  });

  it('uses primary gauge delta for shaped single-round cup', () => {
    const gauge: StructureMatchProductionGauge = {
      current: 2,
      capacity: 4,
      messageCode: 'Partial',
      messageKind: 'info',
    };
    const stage = stageWithMeter(gauge, {
      cupShape: {
        firstRoundConfrontations: 4,
        roundCount: 1,
        thirdPlace: false,
      },
      materialize: {
        commandCode: 'MaterializeFromOccupiedSlots',
        labelVariant: 'create',
        determinedCount: 4,
        eligibleCount: 2,
        materializedCount: 2,
        commandEnabled: true,
        confrontations: [],
        creatableRoundRemainingMatchSlots: 5,
      },
    });

    expect(
      resolveMatchProductionMeterText(t, gauge, 'materialized', stage),
    ).toBe('Il reste 2 matchs à créer.');
  });

  it('keeps primary gauge delta for legacy cups without multi-round shape', () => {
    const gauge: StructureMatchProductionGauge = {
      current: 1,
      capacity: 4,
      messageCode: 'Partial',
      messageKind: 'info',
    };
    const stage = stageWithMeter(gauge, {
      cupShape: undefined,
      materialize: {
        commandCode: 'MaterializeFromOccupiedSlots',
        labelVariant: 'create',
        determinedCount: 4,
        eligibleCount: 3,
        materializedCount: 1,
        commandEnabled: true,
        confrontations: [],
        creatableRoundRemainingMatchSlots: 99,
      },
    });

    expect(
      resolveMatchProductionMeterText(t, gauge, 'materialized', stage),
    ).toBe('Il reste 3 matchs à créer.');
  });
});
