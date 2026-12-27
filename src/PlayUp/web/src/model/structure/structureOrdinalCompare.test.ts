import { describe, expect, it } from 'vitest';
import type { StageBracketPair } from '../../types';
import { orderBracketPairsForProgressionExpand } from './structureOrdinalCompare';

function pair(key: string): StageBracketPair {
  return { pairKey: key, slotAKey: `${key}-A`, slotBKey: `${key}-B` };
}

describe('orderBracketPairsForProgressionExpand', () => {
  it('orders expand keys like .NET StringComparer.Ordinal (mixed case)', () => {
    const keys = ['P10', 'p1', 'P2', 'P1'];
    expect(
      orderBracketPairsForProgressionExpand(keys.map((key) => pair(key))).map(
        (row) => row.pairKey,
      ),
    ).toEqual(['P1', 'P10', 'P2', 'p1']);
  });

  it('orders bracket pairs for progression expand like ProgressionPathExpander', () => {
    const ordered = orderBracketPairsForProgressionExpand([
      pair('P10'),
      pair('p1'),
      pair('P2'),
      pair('P1'),
    ]);
    expect(ordered.map((row) => row.pairKey)).toEqual([
      'P1',
      'P10',
      'P2',
      'p1',
    ]);
  });
});
