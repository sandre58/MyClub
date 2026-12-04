/**
 * Culture-invariant natural order for structural keys (slot keys, pair keys, …).
 */
export function compareNaturalStrings(a: string, b: string): number {
  return a.localeCompare(b, undefined, { numeric: true, sensitivity: 'base' });
}

/** Natural order for {@link BracketPair} keys (`P1`, `P10`, `T2-P1`, …). */
export function compareBracketPairKeys(a: string, b: string): number {
  return compareNaturalStrings(a, b);
}
