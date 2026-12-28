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

  it('falls back to natural string order for prefixed pair keys', () => {
    expect(compareNaturalStrings('PF-P2', 'PF-P10')).toBeLessThan(0);
  });

  it('distinguishes equal numeric runs with different leading zeros', () => {
    expect(compareNaturalStrings('A01B', 'A1B0')).not.toBe(0);
    expect(compareNaturalStrings('P0001', 'P1')).not.toBe(0);
  });

  it('returns zero only for identical strings', () => {
    expect(compareNaturalStrings('P10', 'P10')).toBe(0);
    expect(compareNaturalStrings('P010', 'P10')).not.toBe(0);
  });

  it('is case-sensitive for letter segments', () => {
    expect(compareNaturalStrings('p1', 'P1')).not.toBe(0);
  });

  it('treats only ASCII digits as numeric runs', () => {
    const fullwidthDigitOne = 'P\uFF11';
    expect(compareBracketPairKeys('P1', fullwidthDigitOne)).not.toBe(0);
    expect(compareBracketPairKeys('P2', fullwidthDigitOne)).not.toBe(0);
    expect(compareBracketPairKeys('P9', 'P10')).toBeLessThan(0);
    expect(compareBracketPairKeys('P10', 'P\u0662')).toBeLessThan(0);
    expect(compareBracketPairKeys('P\uFF12', 'P10')).toBeGreaterThan(0);
  });

  it('orders large digit runs without precision loss', () => {
    const fiftyNines = '9'.repeat(50);
    const oneAndZeros = `1${'0'.repeat(49)}`;
    expect(
      compareNaturalStrings(`N${fiftyNines}`, `N${oneAndZeros}`),
    ).toBeGreaterThan(0);
  });

  it('handles empty strings like null-safe ordinal order', () => {
    expect(compareNaturalStrings('', '')).toBe(0);
    expect(compareNaturalStrings('', 'P1')).toBeLessThan(0);
    expect(compareNaturalStrings('P1', '')).toBeGreaterThan(0);
  });
});
