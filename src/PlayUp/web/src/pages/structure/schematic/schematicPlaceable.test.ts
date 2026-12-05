import { describe, expect, it } from 'vitest';
import type { SchematicCase } from '../../../types';
import {
  filterPlaceableCupSchematicCases,
  isSchematicPlacePlaceable,
} from './schematicPlaceable';

function cupSlot(slotKey: string, placeable?: boolean | null): SchematicCase {
  return {
    formPosition: { kind: 'CupSlot', slotKey },
    ...(placeable === false ? { placeable: false } : {}),
  };
}

describe('schematicPlaceable', () => {
  it('treats omitted or true as placeable', () => {
    expect(isSchematicPlacePlaceable(cupSlot('S1'))).toBe(true);
    expect(
      isSchematicPlacePlaceable({ ...cupSlot('S2'), placeable: true }),
    ).toBe(true);
  });

  it('treats explicit false as not placeable', () => {
    expect(isSchematicPlacePlaceable(cupSlot('T2-P1-A', false))).toBe(false);
  });

  it('filterPlaceableCupSchematicCases keeps tour 1 keys on a 4/2/1 tree', () => {
    const cases: SchematicCase[] = [
      ...Array.from({ length: 8 }, (_, index) => cupSlot(`S${index + 1}`)),
      cupSlot('T2-P1-A', false),
      cupSlot('T3-P1-A', false),
      cupSlot('PF-P1-A', false),
    ];
    expect(
      filterPlaceableCupSchematicCases(cases).map(
        (c) => c.formPosition.slotKey,
      ),
    ).toEqual(['S1', 'S2', 'S3', 'S4', 'S5', 'S6', 'S7', 'S8']);
  });
});
