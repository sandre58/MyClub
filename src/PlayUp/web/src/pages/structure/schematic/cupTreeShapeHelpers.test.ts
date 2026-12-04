import { describe, expect, it } from 'vitest';
import {
  computeMaxCompetitiveRoundCount,
  cupRoundPreviewChain,
  defaultCupRoundCount,
  isValidCupTreeShape,
  thirdPlaceIsAvailable,
} from './cupTreeShapeHelpers';

describe('computeMaxCompetitiveRoundCount', () => {
  it('matches Domain halving prefix', () => {
    expect(computeMaxCompetitiveRoundCount(8)).toBe(4);
    expect(computeMaxCompetitiveRoundCount(12)).toBe(3);
    expect(computeMaxCompetitiveRoundCount(1)).toBe(1);
    expect(computeMaxCompetitiveRoundCount(6)).toBe(2);
    expect(computeMaxCompetitiveRoundCount(48)).toBe(5);
  });
});

describe('thirdPlaceIsAvailable', () => {
  it('requires final from two semis', () => {
    expect(thirdPlaceIsAvailable(8, 4)).toBe(true);
    expect(thirdPlaceIsAvailable(8, 3)).toBe(false);
    expect(thirdPlaceIsAvailable(12, 3)).toBe(false);
  });
});

describe('cupRoundPreviewChain', () => {
  it('lists confrontations per competitive round', () => {
    expect(cupRoundPreviewChain(8, 4)).toEqual([8, 4, 2, 1]);
    expect(cupRoundPreviewChain(12, 3)).toEqual([12, 6, 3]);
  });
});

describe('isValidCupTreeShape', () => {
  it('accepts default max rounds', () => {
    expect(isValidCupTreeShape(8, defaultCupRoundCount(8), false)).toBe(true);
  });

  it('rejects third place when structurally invalid', () => {
    expect(isValidCupTreeShape(8, 3, true)).toBe(false);
  });

  it('accepts confrontations up to supported max when halving math works', () => {
    expect(
      isValidCupTreeShape(48, computeMaxCompetitiveRoundCount(48), false),
    ).toBe(true);
    expect(
      isValidCupTreeShape(128, computeMaxCompetitiveRoundCount(128), false),
    ).toBe(true);
  });

  it('rejects confrontations above supported max', () => {
    expect(isValidCupTreeShape(129, 1, false)).toBe(false);
  });
});
