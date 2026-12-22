import { describe, expect, it } from 'vitest';
import type { SchematicCase } from '../../../types';
import {
  listCupManualPlaces,
  occupiedEntryIds,
  resolveManualPlaceMode,
} from './manualPlacementUi';

function cupCase(
  slotKey: string,
  overrides: Partial<SchematicCase> = {},
): SchematicCase {
  return {
    formPosition: { kind: 'CupSlot', slotKey },
    ...overrides,
  };
}

describe('resolveManualPlaceMode', () => {
  it('marks empty Cup place editable', () => {
    expect(resolveManualPlaceMode(cupCase('S1'))).toBe('editable');
  });

  it('marks Direct place editable', () => {
    expect(
      resolveManualPlaceMode(
        cupCase('S1', {
          feedOrigin: { kind: 'Direct', configuredEntryId: 'e1' },
          entry: { entryId: 'e1', displayName: 'A' },
        }),
      ),
    ).toBe('editable');
  });

  it('marks Swiss tour-1 case with Direct feed editable when occupied', () => {
    expect(
      resolveManualPlaceMode(
        cupCase('S3', {
          feedOrigin: { kind: 'Direct', configuredEntryId: 'e2' },
          entry: { entryId: 'e2', displayName: 'Bravo' },
        }),
        [{ stageId: 'swiss-1', status: 'Ready' }],
      ),
    ).toBe('editable');
  });

  it('blocks progression feeds and active qualification feeds', () => {
    expect(
      resolveManualPlaceMode(
        cupCase('S1', {
          feedOrigin: { kind: 'Progression', sourceStageId: 'g' },
        }),
        [{ stageId: 'g', status: 'Completed' }],
      ),
    ).toBe('qualProg');
    expect(
      resolveManualPlaceMode(
        cupCase('S1', {
          feedOrigin: { kind: 'Qualification', sourceStageId: 'g' },
        }),
      ),
    ).toBe('qualProg');
  });

  it('blocks Draw feeds', () => {
    expect(
      resolveManualPlaceMode(
        cupCase('S1', {
          feedOrigin: { kind: 'Draw', drawId: 'd1' },
          entry: { entryId: 'e1' },
        }),
      ),
    ).toBe('draw');
  });

  it('opens a completed or deleted qualification source and keeps running sources sealed', () => {
    const place = cupCase('S4', {
      feedOrigin: { kind: 'Qualification', sourceStageId: 'league' },
    });
    expect(
      resolveManualPlaceMode(place, [
        { stageId: 'league', status: 'Completed' },
      ]),
    ).toBe('editable');
    expect(
      resolveManualPlaceMode(place, [{ stageId: 'cup', status: 'Running' }]),
    ).toBe('editable');
    expect(
      resolveManualPlaceMode(place, [{ stageId: 'league', status: 'Running' }]),
    ).toBe('qualProg');
    expect(
      resolveManualPlaceMode(place, [{ stageId: 'league', status: 'Draft' }]),
    ).toBe('qualProg');
  });

  it('blocks occupied places without Direct', () => {
    expect(
      resolveManualPlaceMode(cupCase('S1', { entry: { entryId: 'e1' } })),
    ).toBe('unavailable');
  });

  it('blocks non-placeable slots even when empty and without feed', () => {
    expect(
      resolveManualPlaceMode(
        cupCase('T2-P1-A', { placeable: false, feedOrigin: null }),
      ),
    ).toBe('unavailable');
  });

  it('blocks non-placeable occupied tour 2 occupants from manual mode', () => {
    expect(
      resolveManualPlaceMode(
        cupCase('T2-P1-A', {
          placeable: false,
          entry: { entryId: 'e9', displayName: 'Advancer' },
        }),
      ),
    ).toBe('unavailable');
  });
});

describe('listCupManualPlaces / occupiedEntryIds', () => {
  it('lists Cup slots and skips other kinds', () => {
    const places = listCupManualPlaces([
      cupCase('S1'),
      {
        formPosition: { kind: 'GroupPlace', groupId: 'g', index: 0 },
      },
    ]);
    expect(places).toHaveLength(1);
    expect(places[0]?.slotKey).toBe('S1');
  });

  it('lists only placeable tour-1 slots on a 4/2/1 tree', () => {
    const cases: SchematicCase[] = [
      ...Array.from({ length: 8 }, (_, index) => cupCase(`S${index + 1}`)),
      cupCase('T2-P1-A', { placeable: false }),
      cupCase('PF-P1-A', { placeable: false }),
      {
        formPosition: { kind: 'CupSlot', slotKey: 'T2-P1-B' },
        placeable: false,
        entry: { entryId: 'adv', displayName: 'Already in T2' },
      },
    ];
    const places = listCupManualPlaces(cases);
    expect(places).toHaveLength(8);
    expect(places.map((p) => p.slotKey)).not.toContain('T2-P1-A');
    expect(places.map((p) => p.entryId)).not.toContain('adv');
  });

  it('excludes current slot from occupied set', () => {
    const places = listCupManualPlaces([
      cupCase('S1', {
        feedOrigin: { kind: 'Direct' },
        entry: { entryId: 'e1' },
      }),
      cupCase('S2', {
        feedOrigin: { kind: 'Direct' },
        entry: { entryId: 'e2' },
      }),
    ]);
    expect([...occupiedEntryIds(places, 'S1')]).toEqual(['e2']);
  });
});
