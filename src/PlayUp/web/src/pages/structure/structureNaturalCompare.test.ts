import { describe, expect, it } from 'vitest';
import {
  compareBracketPairKeys,
  compareNaturalStrings,
} from './structureNaturalCompare';

describe('compareNaturalStrings', () => {
  it('orders bracket pair keys with numeric segments', () => {
    expect(compareBracketPairKeys('P2', 'P10')).toBeLessThan(0);
    expect(compareBracketPairKeys('P9', 'P10')).toBeLessThan(0);
    expect(compareBracketPairKeys('P10', 'P11')).toBeLessThan(0);
  });

  it('orders P1 through P128', () => {
    const keys = Array.from({ length: 128 }, (_, i) => `P${i + 1}`);
    const shuffled = [...keys].sort(() => (Math.random() > 0.5 ? 1 : -1));
    const sorted = [...shuffled].sort(compareBracketPairKeys);
    expect(sorted).toEqual(keys);
  });

  it('falls back to natural string order for non-pair keys', () => {
    expect(compareNaturalStrings('PF-P2', 'PF-P10')).toBeLessThan(0);
  });
});
