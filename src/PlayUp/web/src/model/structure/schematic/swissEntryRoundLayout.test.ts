import { describe, expect, it } from 'vitest';

import type { SchematicCase, SchematicConnection } from '../../../types';
import { swissEntryRoundLayout } from './swissEntryRoundLayout';

function cupSlot(
  slotKey: string,
  overrides: Partial<SchematicCase['formPosition']> = {},
): SchematicCase {
  return {
    formPosition: {
      kind: 'CupSlot',
      slotKey,
      roundOrder: 0,
      roundName: '1',
      ...overrides,
    },
  };
}

function connection(
  slotA: string,
  slotB: string,
  pairKey: string,
): SchematicConnection {
  return {
    slotAKey: slotA,
    slotBKey: slotB,
    pairKey,
    roundOrder: 0,
    matchNumber: 1,
  };
}

describe('swissEntryRoundLayout', () => {
  it('builds pairs from connections and finds Exempt', () => {
    const cases = [
      cupSlot('S1'),
      cupSlot('S2'),
      cupSlot('S3', { roundName: 'Exempt', side: undefined }),
    ];
    const layout = swissEntryRoundLayout(cases, [connection('S1', 'S2', 'P1')]);
    expect(layout?.pairs).toHaveLength(1);
    expect(layout?.pairs[0]?.[0].formPosition.slotKey).toBe('S1');
    expect(layout?.exempt?.formPosition.slotKey).toBe('S3');
  });

  it('returns null when there are no cup slots', () => {
    expect(
      swissEntryRoundLayout(
        [{ formPosition: { kind: 'RosterPlace', index: 1 } }],
        [],
      ),
    ).toBeNull();
  });
});
