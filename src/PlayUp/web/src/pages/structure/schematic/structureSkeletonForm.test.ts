import { describe, expect, it } from 'vitest';
import {
  defaultSkeletonForm,
  skeletonPayload,
  skeletonStepValid,
} from './structureSkeletonForm';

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
