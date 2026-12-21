import { describe, expect, it } from 'vitest';
import {
  GROUP_MINI_SCHEMATIC_MAX_SLOTS,
  groupMiniSchematicSlotCount,
} from './groupMiniSchematicDisplay';

describe('groupMiniSchematicSlotCount', () => {
  it('caps visible slots at eight and reports overflow', () => {
    expect(groupMiniSchematicSlotCount(5)).toEqual({
      visibleSlots: 5,
      overflow: 0,
    });
    expect(groupMiniSchematicSlotCount(8)).toEqual({
      visibleSlots: 8,
      overflow: 0,
    });
    expect(groupMiniSchematicSlotCount(12)).toEqual({
      visibleSlots: GROUP_MINI_SCHEMATIC_MAX_SLOTS,
      overflow: 4,
    });
  });
});
