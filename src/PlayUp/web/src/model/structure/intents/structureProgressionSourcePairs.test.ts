import { describe, expect, it } from 'vitest';
import type { StageBracketPair } from '../../../types';
import { progressionSourcePairs } from './structureProgressionSourcePairs';

function pair(
  pairKey: string,
  roundNumber: number,
  isThirdPlace = false,
): StageBracketPair {
  return {
    pairKey,
    slotAKey: `${pairKey}-A`,
    slotBKey: `${pairKey}-B`,
    roundNumber,
    isThirdPlace,
  };
}

const pairs = [
  pair('P1', 1),
  pair('P2', 1),
  pair('P3', 2),
  pair('PF-P1', 2, true),
];

function keys(hasCupShape: boolean, cupTreeRoundNumber: number | null) {
  return progressionSourcePairs(pairs, hasCupShape, cupTreeRoundNumber).map(
    (p) => p.pairKey,
  );
}

describe('progressionSourcePairs', () => {
  it('keeps the pairs of the round on a cup tree', () => {
    expect(keys(true, 1)).toEqual(['P1', 'P2']);
    expect(keys(true, 2)).toEqual(['P3']);
  });

  it('gives the third-place pair to the third-place round only', () => {
    expect(keys(true, 0)).toEqual(['PF-P1']);
  });

  it('keeps nothing when the round is unknown', () => {
    expect(keys(true, null)).toEqual([]);
  });

  it('keeps every pair without a cup tree', () => {
    expect(keys(false, null)).toEqual(['P1', 'P2', 'P3', 'PF-P1']);
  });
});
