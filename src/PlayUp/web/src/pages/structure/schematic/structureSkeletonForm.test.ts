import { describe, expect, it } from 'vitest';
import type { StructureStageHubSummary } from '../../../types';
import {
  applyAutomaticGroupDistribution,
  applyCustomizeGroupDistribution,
  applyGroupInputTeamCount,
  defaultSkeletonForm,
  skeletonFromStage,
  skeletonGroupsConfigEqual,
  skeletonPayload,
  skeletonStepValid,
} from './structureSkeletonForm';

function cupStageWithoutTree(slotCount: number): StructureStageHubSummary {
  return {
    stageId: 'cup-stage',
    name: 'Tableau',
    status: 'Draft',
    formatKind: 'Cup',
    slotCount,
    matchCount: 0,
    cupShape: null,
  } as StructureStageHubSummary;
}

function groupsStage(groupCapacities: number[]): StructureStageHubSummary {
  return {
    stageId: 'groups-stage',
    name: 'Poules',
    status: 'Draft',
    formatKind: 'Groups',
    groupCount: groupCapacities.length,
    groupCapacities,
    matchCount: 0,
  } as StructureStageHubSummary;
}

describe('skeletonPayload cup tree', () => {
  it('always sends shaped cup fields for Cup format', () => {
    const state = {
      ...defaultSkeletonForm('Cup'),
      firstRoundConfrontations: 8,
      cupRoundCount: 4,
      thirdPlace: true,
    };
    expect(skeletonPayload(state)).toMatchObject({
      firstRoundConfrontations: 8,
      roundCount: 4,
      thirdPlace: true,
      bracketSize: null,
    });
  });
});

describe('skeletonStepValid cup tree', () => {
  it('accepts default tree shape', () => {
    expect(skeletonStepValid(defaultSkeletonForm('Cup'))).toBe(true);
  });

  it('blocks submit while custom first-round team input is invalid', () => {
    const state = {
      ...defaultSkeletonForm('Cup'),
      cupFirstRoundTeamInputInvalid: true,
    };
    expect(skeletonStepValid(state)).toBe(false);
  });
});

describe('skeletonFromStage cup without tree', () => {
  it('prefills N/2 confrontations and one round for Cup(4)', () => {
    expect(skeletonFromStage(cupStageWithoutTree(4), null)).toMatchObject({
      format: 'Cup',
      bracketSize: 4,
      firstRoundConfrontations: 2,
      cupRoundCount: 1,
      thirdPlace: false,
    });
  });
});

describe('groups skeleton form', () => {
  it('defaults create mode to balanced automatic distribution', () => {
    const state = defaultSkeletonForm('Groups', 32);
    expect(state.customizeGroupDistribution).toBe(false);
    expect(state.groupInputTeamCount).toBe(8);
    expect(skeletonPayload(state)).toMatchObject({
      groupCount: 2,
      participantsPerGroup: 4,
      groupCapacities: null,
    });
  });

  it('clamps group count when lowering input teams', () => {
    const state = {
      ...defaultSkeletonForm('Groups'),
      groupInputTeamCount: 20,
      groupCount: 8,
      customizeGroupDistribution: false,
    };
    const next = applyGroupInputTeamCount(state, 8);
    expect(next.groupCount).toBe(4);
    expect(next.groupInputTeamCount).toBe(8);
  });

  it('blocks manual mode when seat total does not match input teams', () => {
    const state = {
      ...defaultSkeletonForm('Groups'),
      groupInputTeamCount: 13,
      groupCount: 3,
      customizeGroupDistribution: true,
      groupCapacities: [6, 4, 3],
    };
    expect(skeletonStepValid(state)).toBe(true);
    expect(
      skeletonStepValid({
        ...state,
        groupCapacities: [6, 4, 4],
      }),
    ).toBe(false);
  });

  it('initializes edit mode from balanced capacities with customize off', () => {
    const state = skeletonFromStage(groupsStage([5, 4, 4]), 'SingleRoundRobin');
    expect(state.groupInputTeamCount).toBe(13);
    expect(state.customizeGroupDistribution).toBe(false);
    expect(state.groupCapacities).toEqual([5, 4, 4]);
  });

  it('initializes edit mode from uneven capacities with customize on', () => {
    const uneven = skeletonFromStage(
      groupsStage([6, 4, 3]),
      'SingleRoundRobin',
    );
    expect(uneven.customizeGroupDistribution).toBe(true);
    expect(uneven.groupCapacities).toEqual([6, 4, 3]);

    const reordered = skeletonFromStage(
      groupsStage([4, 4, 5]),
      'SingleRoundRobin',
    );
    expect(reordered.customizeGroupDistribution).toBe(true);
  });

  it('treats customize toggle as clean when effective capacities stay the same', () => {
    const baseline = skeletonFromStage(groupsStage([4, 4]), 'SingleRoundRobin');
    const customized = applyCustomizeGroupDistribution(baseline, true);
    const restored = applyCustomizeGroupDistribution(customized, false);
    expect(skeletonGroupsConfigEqual(baseline, restored)).toBe(true);
  });

  it('automatic distribution from alerts rebalances while keeping customize on', () => {
    const manual = {
      ...defaultSkeletonForm('Groups'),
      groupInputTeamCount: 13,
      groupCount: 3,
      customizeGroupDistribution: true,
      groupCapacities: [6, 4, 3],
    };
    const balanced = applyAutomaticGroupDistribution(manual);
    expect(balanced.customizeGroupDistribution).toBe(true);
    expect(balanced.groupCapacities).toEqual([5, 4, 4]);
  });

  it('sends heterogeneous capacities when they are not uniform', () => {
    const state = {
      ...defaultSkeletonForm('Groups'),
      groupInputTeamCount: 11,
      groupCount: 3,
      customizeGroupDistribution: true,
      groupCapacities: [4, 4, 3],
    };
    expect(skeletonPayload(state)).toMatchObject({
      groupCount: 3,
      participantsPerGroup: null,
      groupCapacities: [4, 4, 3],
    });
    expect(skeletonStepValid(state)).toBe(true);
  });
});
