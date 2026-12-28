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
  it('hides meter capacity for a fed Championship destination', () => {
    expect(
      resolveDestinationMeterCapacity(
        stage({
          formatKind: 'Championship',
          compositionCapacity: 6,
          isRootComposition: false,
        }),
      ),
    ).toBeNull();
  });

  it('keeps the team count of a fed Swiss destination', () => {
    expect(
      resolveDestinationMeterCapacity(
        stage({
          formatKind: 'Swiss',
          compositionCapacity: 8,
          isRootComposition: false,
        }),
      ),
    ).toBe(8);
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
  it('reads compositionCapacity, whatever the form counts', () => {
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

  it('is unknown without compositionCapacity: no client fallback', () => {
    expect(
      resolvePlacesN(stage({ formatKind: 'Cup', slotCount: 8, roundCount: 1 })),
    ).toBeNull();
    expect(
      resolvePlacesN(
        stage({
          formatKind: 'Groups',
          groupCount: 2,
          groupCapacities: [3, 5],
          numberOfPots: 4,
        }),
      ),
    ).toBeNull();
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
