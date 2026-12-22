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
  it('never opens a fed Swiss case, even when the source is completed or missing', () => {
    const qualification = swissCase('S1', 'Qualification');
    const progression = swissCase('S2', 'Progression');
    expect(
      resolveManualPlaceMode(
        qualification,
        [{ stageId: 'source', status: 'Completed' }],
        'Swiss',
      ),
    ).toBe('qualProg');
    expect(
      resolveManualPlaceMode(
        qualification,
        [{ stageId: 'other', status: 'Running' }],
        'Swiss',
      ),
    ).toBe('qualProg');
    expect(
      resolveManualPlaceMode(
        progression,
        [{ stageId: 'source', status: 'Completed' }],
        'Swiss',
      ),
    ).toBe('qualProg');
  });

  it('seals a Cup qualification feed even when the source is completed or missing', () => {
    const place = swissCase('S4', 'Qualification');
    expect(
      resolveManualPlaceMode(place, [
        { stageId: 'source', status: 'Completed' },
      ]),
    ).toBe('qualProg');
    expect(
      resolveManualPlaceMode(place, [{ stageId: 'other', status: 'Running' }]),
    ).toBe('qualProg');
    expect(
      resolveManualPlaceMode(
        place,
        [{ stageId: 'source', status: 'Running' }],
        'Cup',
      ),
    ).toBe('qualProg');
  });
});
