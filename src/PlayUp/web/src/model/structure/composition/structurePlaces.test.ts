import { describe, expect, it } from 'vitest';
import type { StructureStageHubSummary } from '../../../types';
import {
  resolveDestinationMeterCapacity,
  resolvePlacesN,
  resolvePlacesPerGroup,
} from './structurePlaces';

function stage(
  overrides: Partial<StructureStageHubSummary>,
): StructureStageHubSummary {
  return {
    stageId: 's1',
    name: 'Phase',
    status: 'Draft',
    teamCount: 0,
    matchCount: 0,
    groupCount: 0,
    roundCount: 0,
    matchdayCount: 0,
    slotCount: 0,
    numberOfPeriods: 2,
    durationPerPeriod: 45,
    hasExtraTime: false,
    extraTimeNumberOfPeriods: null,
    extraTimeDurationPerPeriod: null,
    hasPenaltyShootout: false,
    penaltyInitialKicksPerTeam: null,
    hasStandingRules: false,
    winPoints: null,
    drawPoints: null,
    lossPoints: null,
    hasDrawRules: false,
    drawMode: null,
    numberOfPots: null,
    hasQualificationRules: false,
    qualificationPathCount: 0,
    hasProgressionRules: false,
    progressionPathCount: 0,
    hasTieFormat: false,
    numberOfLegs: null,
    aggregateScoring: null,
    ...overrides,
  };
}

describe('resolveDestinationMeterCapacity (2c)', () => {
  it('hides meter capacity for fed Championship/Swiss destinations', () => {
    expect(
      resolveDestinationMeterCapacity(
        stage({
          formatKind: 'Championship',
          compositionCapacity: 6,
          isRootComposition: false,
        }),
      ),
    ).toBeNull();
    expect(
      resolveDestinationMeterCapacity(
        stage({
          formatKind: 'Swiss',
          compositionCapacity: 8,
          isRootComposition: false,
        }),
      ),
    ).toBeNull();
  });

  it('keeps capacity for root Championship and for Groups/Cup destinations', () => {
    expect(
      resolveDestinationMeterCapacity(
        stage({
          formatKind: 'Championship',
          compositionCapacity: 6,
          isRootComposition: true,
        }),
      ),
    ).toBe(6);
    expect(
      resolveDestinationMeterCapacity(
        stage({
          formatKind: 'Groups',
          groupCount: 2,
          groupCapacities: [4, 4],
          compositionCapacity: 8,
          isRootComposition: false,
        }),
      ),
    ).toBe(8);
  });
});

describe('resolvePlacesN', () => {
  it('prefers compositionCapacity', () => {
    expect(
      resolvePlacesN(
        stage({ compositionCapacity: 16, slotCount: 8, formatKind: 'Cup' }),
      ),
    ).toBe(16);
  });

  it('Cup falls back to slotCount for mono-round', () => {
    expect(
      resolvePlacesN(stage({ formatKind: 'Cup', slotCount: 8, roundCount: 1 })),
    ).toBe(8);
  });

  it('Cup multi-round derives entry places from full tree (14 → 8)', () => {
    expect(
      resolvePlacesN(
        stage({ formatKind: 'Cup', slotCount: 14, roundCount: 3 }),
      ),
    ).toBe(8);
  });

  it('Cup prefers compositionCapacity over slotCount', () => {
    expect(
      resolvePlacesN(
        stage({
          formatKind: 'Cup',
          compositionCapacity: 8,
          slotCount: 14,
          roundCount: 3,
        }),
      ),
    ).toBe(8);
  });

  it('Groups sums per-group capacities', () => {
    expect(
      resolvePlacesN(
        stage({
          formatKind: 'Groups',
          groupCount: 2,
          groupCapacities: [3, 5],
          numberOfPots: null,
          teamCount: 0,
        }),
      ),
    ).toBe(8);
    expect(
      resolvePlacesN(
        stage({
          formatKind: 'Groups',
          groupCount: 3,
          groupCapacities: [4, 4, 3],
          teamCount: 0,
        }),
      ),
    ).toBe(11);
  });

  it('Groups derives from groupCount × numberOfPots when capacity missing', () => {
    expect(
      resolvePlacesN(
        stage({
          formatKind: 'Groups',
          groupCount: 4,
          numberOfPots: 4,
          teamCount: 0,
        }),
      ),
    ).toBe(16);
  });
});

describe('resolvePlacesPerGroup', () => {
  it('uses the shared group capacity when groups are empty (not Math.max 1)', () => {
    expect(
      resolvePlacesPerGroup(
        stage({
          formatKind: 'Groups',
          groupCount: 4,
          groupCapacities: [4, 4, 4, 4],
          numberOfPots: null,
          teamCount: 0,
        }),
      ),
    ).toBe(4);
  });

  it('returns null for heterogeneous capacities — never invents a uniform size', () => {
    expect(
      resolvePlacesPerGroup(
        stage({
          formatKind: 'Groups',
          groupCount: 2,
          groupCapacities: [3, 5],
          hasHeterogeneousGroupCapacities: true,
          teamCount: 0,
        }),
      ),
    ).toBeNull();
  });

  it('returns null when capacity unknown — never invents 1', () => {
    expect(
      resolvePlacesPerGroup(
        stage({
          formatKind: 'Groups',
          groupCount: 4,
          teamCount: 0,
          numberOfPots: null,
        }),
      ),
    ).toBeNull();
  });
});
