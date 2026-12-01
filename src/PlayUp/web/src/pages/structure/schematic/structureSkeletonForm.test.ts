import { describe, expect, it } from 'vitest';
import {
  defaultSkeletonForm,
  skeletonPayload,
  skeletonStepValid,
} from './structureSkeletonForm';

describe('skeletonPayload cup tree', () => {
  it('sends shape fields on tree birth', () => {
    const state = {
      ...defaultSkeletonForm('Cup'),
      cupBirthMode: 'tree' as const,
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

  it('keeps legacy bracket size path', () => {
    const state = {
      ...defaultSkeletonForm('Cup'),
      cupBirthMode: 'legacy' as const,
      bracketSize: 16,
    };
    expect(skeletonPayload(state)).toMatchObject({
      bracketSize: 16,
      firstRoundConfrontations: null,
      roundCount: null,
    });
  });
});

describe('skeletonStepValid cup tree', () => {
  it('accepts default tree shape', () => {
    expect(skeletonStepValid(defaultSkeletonForm('Cup'))).toBe(true);
  });
});
