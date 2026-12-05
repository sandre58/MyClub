import { describe, expect, it } from 'vitest';
import { countSchematicOccupiedPlaces } from './structurePlaceOccupancy';
import type { SchematicCase } from '../../../types';

function cupCase(
  slotKey: string,
  roundOrder: number,
  entryId?: string,
): SchematicCase {
  return {
    formPosition: {
      kind: 'CupSlot',
      slotKey,
      roundOrder,
    },
    entry: entryId ? { entryId, displayName: 'Team' } : null,
  };
}

describe('countSchematicOccupiedPlaces', () => {
  it('counts placeable cup occupants only (ignores T2+ via placeable)', () => {
    const cases = [
      cupCase('S1', 0, 'e1'),
      cupCase('S2', 0),
      {
        ...cupCase('T2-P1-A', 1, 'e3'),
        placeable: false,
      },
    ];
    expect(countSchematicOccupiedPlaces(cases, 'Cup', 8)).toBe(1);
  });

  it('returns null when places N is unknown', () => {
    expect(countSchematicOccupiedPlaces([], 'Cup', null)).toBeNull();
  });

  it('counts Qual/Prog feed as occupied without resolved team', () => {
    const cases: SchematicCase[] = [
      {
        formPosition: { kind: 'GroupPlace', groupId: 'g1', index: 1 },
        feedOrigin: {
          kind: 'Qualification',
          selectionMode: 'Position',
          selectionValue: 1,
        },
      },
      {
        formPosition: { kind: 'GroupPlace', groupId: 'g1', index: 2 },
      },
    ];
    expect(countSchematicOccupiedPlaces(cases, 'Groups', 4)).toBe(1);
  });

  it('counts Championship roster feed or entry as structural occupancy', () => {
    const cases: SchematicCase[] = [
      {
        formPosition: { kind: 'RosterPlace', index: 1 },
        entry: { entryId: 'e1', displayName: 'A' },
      },
      {
        formPosition: { kind: 'RosterPlace', index: 2 },
        feedOrigin: {
          kind: 'Qualification',
          selectionMode: 'Position',
          selectionValue: 1,
        },
      },
      {
        formPosition: { kind: 'RosterPlace', index: 3 },
      },
    ];
    expect(countSchematicOccupiedPlaces(cases, 'Championship', 6)).toBe(2);
  });
});
