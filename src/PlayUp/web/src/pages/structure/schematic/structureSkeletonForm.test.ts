import { describe, expect, it } from 'vitest';
import type { StructureStageHubSummary } from '../../../types';
import {
  defaultSkeletonForm,
  skeletonFromStage,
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

  it('prefills N/2 confrontations and one round for Cup(8)', () => {
    expect(skeletonFromStage(cupStageWithoutTree(8), null)).toMatchObject({
      format: 'Cup',
      bracketSize: 8,
      firstRoundConfrontations: 4,
      cupRoundCount: 1,
      thirdPlace: false,
    });
  });

  it('prefills one confrontation and one round for Cup(2)', () => {
    expect(skeletonFromStage(cupStageWithoutTree(2), null)).toMatchObject({
      format: 'Cup',
      bracketSize: 2,
      firstRoundConfrontations: 1,
      cupRoundCount: 1,
      thirdPlace: false,
    });
  });

  it('uses cupEntryRoundConfrontationCount when present on legacy cup', () => {
    const legacyWithEntryCount = {
      ...cupStageWithoutTree(12),
      cupEntryRoundConfrontationCount: 2,
    } as StructureStageHubSummary;
    expect(skeletonFromStage(legacyWithEntryCount, null)).toMatchObject({
      firstRoundConfrontations: 2,
      cupRoundCount: 1,
    });
  });

  it('falls back to floor(slotCount/2) when hub entry count is absent', () => {
    expect(
      skeletonFromStage(cupStageWithoutTree(6), null).firstRoundConfrontations,
    ).toBe(3);
    expect(
      skeletonFromStage(cupStageWithoutTree(2), null).firstRoundConfrontations,
    ).toBe(1);
  });

  it('leaves championship defaults unaffected', () => {
    const championship = {
      stageId: 'champ',
      name: 'Phase',
      status: 'Draft',
      formatKind: 'Championship',
      slotCount: 8,
      matchCount: 0,
    } as StructureStageHubSummary;
    expect(skeletonFromStage(championship, 'SingleRoundRobin')).toMatchObject({
      format: 'Championship',
      bracketSize: 8,
    });
    expect(
      skeletonFromStage(championship, 'SingleRoundRobin'),
    ).not.toMatchObject({ format: 'Cup' });
  });

  it('uses persisted cupShape when present', () => {
    const shaped = {
      ...cupStageWithoutTree(8),
      cupShape: {
        firstRoundConfrontations: 8,
        roundCount: 3,
        thirdPlace: true,
      },
    } as StructureStageHubSummary;
    expect(skeletonFromStage(shaped, 'SingleRoundRobin')).toMatchObject({
      firstRoundConfrontations: 8,
      cupRoundCount: 3,
      thirdPlace: true,
    });
  });
});

describe('skeletonPayload heterogeneous groups', () => {
  it('sends groupCapacities and keeps uniform participantsPerGroup otherwise', () => {
    const uniform = {
      ...defaultSkeletonForm('Groups'),
      groupCount: 2,
      participantsPerGroup: 4,
    };
    expect(skeletonPayload(uniform)).toMatchObject({
      groupCount: 2,
      participantsPerGroup: 4,
      groupCapacities: null,
    });

    const heterogeneous = {
      ...defaultSkeletonForm('Groups'),
      groupCount: 3,
      heterogeneousGroupSizes: true,
      groupCapacities: [4, 4, 3],
    };
    expect(skeletonPayload(heterogeneous)).toMatchObject({
      groupCount: 3,
      participantsPerGroup: null,
      groupCapacities: [4, 4, 3],
    });
    expect(skeletonStepValid(heterogeneous)).toBe(true);
  });
});
