import { describe, expect, it } from 'vitest';
import type { SchematicCase, StructureStageHubSummary } from '../../../types';
import {
  acrossGroupsEligibleCount,
  balancedGroupCapacities,
  capacitiesMatchBalancedDistribution,
  clampGroupCount,
  groupCapacitySpread,
  groupDeclaredCapacity,
  hasHeterogeneousGroupCapacities,
  hasSignificantGroupCapacitySpread,
  isGroupCapacityBalanced,
  qualificationRankMax,
  resolveGroupCapacities,
  resizeGroupCapacities,
  sumGroupCapacities,
  uniformGroupCapacity,
} from './groupCapacities';

function stage(
  overrides: Partial<StructureStageHubSummary>,
): StructureStageHubSummary {
  return {
    stageId: 's1',
    name: 'Poules',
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

function seat(
  groupId: string,
  index: number,
  partial: Partial<SchematicCase> = {},
): SchematicCase {
  return {
    formPosition: {
      kind: 'GroupPlace',
      groupId,
      groupName: groupId,
      index,
      capacity: partial.formPosition?.capacity,
    },
    ...partial,
  };
}

describe('groupCapacities', () => {
  it('sums heterogeneous capacities for Places N', () => {
    expect(sumGroupCapacities([3, 5])).toBe(8);
    expect(sumGroupCapacities([4, 4, 3])).toBe(11);
    expect(sumGroupCapacities([4, 4, 5])).toBe(13);
  });

  it('detects heterogeneous capacities from the hub flag or the list', () => {
    expect(
      hasHeterogeneousGroupCapacities(
        stage({
          groupCapacities: [3, 5],
          hasHeterogeneousGroupCapacities: true,
        }),
      ),
    ).toBe(true);
    expect(
      hasHeterogeneousGroupCapacities(stage({ groupCapacities: [4, 4] })),
    ).toBe(false);
    expect(uniformGroupCapacity([4, 4, 4])).toBe(4);
    expect(uniformGroupCapacity([4, 4, 3])).toBeNull();
  });

  it('reads declared capacity from schematic seats without treating a 3-seat group as excess', () => {
    const cases = [
      seat('ga', 1, {
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'ga',
          groupName: 'A',
          index: 1,
          capacity: 3,
        },
      }),
      seat('ga', 2, {
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'ga',
          groupName: 'A',
          index: 2,
          capacity: 3,
        },
      }),
      seat('ga', 3, {
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'ga',
          groupName: 'A',
          index: 3,
          capacity: 3,
        },
      }),
      seat('gb', 1, {
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'gb',
          groupName: 'B',
          index: 1,
          capacity: 5,
        },
      }),
    ];
    expect(groupDeclaredCapacity(cases, 'ga')).toBe(3);
    expect(groupDeclaredCapacity(cases, 'gb')).toBe(5);
  });

  it('bounds qualification ranks from per-group capacity', () => {
    const groups = [
      { id: 'ga', name: 'A', capacity: 3 },
      { id: 'gb', name: 'B', capacity: 5 },
    ];
    expect(
      qualificationRankMax({
        sourceKind: 'EachGroup',
        groupId: '',
        groups,
      }),
    ).toBe(3);
    expect(
      qualificationRankMax({
        sourceKind: 'SingleGroup',
        groupId: 'gb',
        groups,
      }),
    ).toBe(5);
    expect(
      qualificationRankMax({
        sourceKind: 'AcrossGroups',
        groupId: '',
        groups,
      }),
    ).toBe(5);
    expect(acrossGroupsEligibleCount(groups, 4)).toBe(1);
    expect(acrossGroupsEligibleCount(groups, 3)).toBe(2);
  });

  it('resizes the per-group capacity list when the group count changes', () => {
    expect(resizeGroupCapacities(3, [4, 4], 4)).toEqual([4, 4, 4]);
    expect(
      resolveGroupCapacities(stage({ groupCapacities: [4, 4, 3] })),
    ).toEqual([4, 4, 3]);
  });

  it('distributes teams evenly across groups with larger sizes first', () => {
    expect(balancedGroupCapacities(12, 3)).toEqual([4, 4, 4]);
    expect(balancedGroupCapacities(14, 3)).toEqual([5, 5, 4]);
    expect(balancedGroupCapacities(11, 3)).toEqual([4, 4, 3]);
    expect(balancedGroupCapacities(5, 3)).toBeNull();
  });

  it('clamps group count to at most half the input teams', () => {
    expect(clampGroupCount(13, 8)).toBe(6);
    expect(clampGroupCount(8, 8)).toBe(4);
  });

  it('detects when capacities already match balanced distribution', () => {
    expect(capacitiesMatchBalancedDistribution([5, 4, 4], 13)).toBe(true);
    expect(capacitiesMatchBalancedDistribution([6, 4, 3], 13)).toBe(false);
    expect(capacitiesMatchBalancedDistribution([4, 4, 5], 13)).toBe(false);
  });

  it('detects balanced vs significant capacity spread', () => {
    expect(groupCapacitySpread([4, 4, 4])).toBe(0);
    expect(groupCapacitySpread([5, 5, 4])).toBe(1);
    expect(groupCapacitySpread([6, 4, 3])).toBe(3);
    expect(isGroupCapacityBalanced([5, 5, 4])).toBe(true);
    expect(isGroupCapacityBalanced([6, 4, 3])).toBe(false);
    expect(hasSignificantGroupCapacitySpread([5, 5, 4])).toBe(false);
    expect(hasSignificantGroupCapacitySpread([6, 4, 3])).toBe(true);
  });
});
