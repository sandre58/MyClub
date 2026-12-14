import { describe, expect, it } from 'vitest';

import {
  enumerateSwissCaseKeys,
  findSwissEntryCaseKey,
  projectSwissDrawToGrid,
} from './swissDrawUi';

const t = ((key: string, params?: Record<string, unknown>) => {
  if (params && 'match' in params) {
    return `${key}:${params.match}`;
  }
  return key;
}) as never;

describe('enumerateSwissCaseKeys', () => {
  it('returns pairs and bye for odd counts', () => {
    expect(enumerateSwissCaseKeys(5)).toEqual([
      'M1-H',
      'M1-A',
      'M2-H',
      'M2-A',
      'BYE',
    ]);
  });

  it('returns pairs only for even counts', () => {
    expect(enumerateSwissCaseKeys(4)).toEqual(['M1-H', 'M1-A', 'M2-H', 'M2-A']);
  });
});

describe('projectSwissDrawToGrid', () => {
  it('builds confrontation rows from placements', () => {
    const { rows, unpaired } = projectSwissDrawToGrid(
      4,
      [
        { caseKey: 'M1-H', entryId: 'e1', displayName: 'A' },
        { caseKey: 'M1-A', entryId: 'e2', displayName: 'B' },
        { caseKey: 'M2-H', entryId: 'e3', displayName: 'C' },
        { caseKey: 'M2-A', entryId: 'e4', displayName: 'D' },
      ],
      { t, unknownEntry: '?', emptyCase: '—' },
    );
    expect(rows).toHaveLength(2);
    expect(rows[0]?.sideA.entryId).toBe('e1');
    expect(unpaired).toHaveLength(0);
  });
});

describe('findSwissEntryCaseKey', () => {
  it('finds the case holding an entry', () => {
    expect(
      findSwissEntryCaseKey(
        [{ caseKey: 'M1-A', entryId: 'e9', displayName: 'X' }],
        'e9',
      ),
    ).toBe('M1-A');
  });
});
