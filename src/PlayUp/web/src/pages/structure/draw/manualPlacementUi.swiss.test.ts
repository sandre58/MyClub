import { describe, expect, it } from 'vitest';
import type { SchematicCase } from '../../../types';
import { resolveManualPlaceMode } from './manualPlacementUi';

function swissCase(
  slotKey: string,
  kind: 'Qualification' | 'Progression',
): SchematicCase {
  return {
    formPosition: { kind: 'CupSlot', slotKey },
    feedOrigin: { kind, sourceStageId: 'source' },
  };
}

describe('Swiss manual placement sealing', () => {
  it('seals progression even when the source is completed', () => {
    const progression = swissCase('S2', 'Progression');
    expect(
      resolveManualPlaceMode(
        progression,
        [{ stageId: 'source', status: 'Completed' }],
        'Swiss',
      ),
    ).toBe('qualProg');
  });

  it('opens a qualification feed when the source is completed or missing', () => {
    const qualification = swissCase('S1', 'Qualification');
    expect(
      resolveManualPlaceMode(
        qualification,
        [{ stageId: 'source', status: 'Completed' }],
        'Swiss',
      ),
    ).toBe('editable');
    expect(
      resolveManualPlaceMode(
        qualification,
        [{ stageId: 'other', status: 'Running' }],
        'Swiss',
      ),
    ).toBe('editable');
    expect(
      resolveManualPlaceMode(
        qualification,
        [{ stageId: 'source', status: 'Running' }],
        'Swiss',
      ),
    ).toBe('qualProg');
  });

  it('matches Cup qualification sealing when the format is omitted', () => {
    const place = swissCase('S4', 'Qualification');
    expect(
      resolveManualPlaceMode(place, [
        { stageId: 'source', status: 'Completed' },
      ]),
    ).toBe('editable');
    expect(
      resolveManualPlaceMode(place, [{ stageId: 'other', status: 'Running' }]),
    ).toBe('editable');
    expect(
      resolveManualPlaceMode(
        place,
        [{ stageId: 'source', status: 'Running' }],
        'Cup',
      ),
    ).toBe('qualProg');
  });
});
