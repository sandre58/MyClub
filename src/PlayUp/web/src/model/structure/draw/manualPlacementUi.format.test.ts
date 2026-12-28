import { describe, expect, it } from 'vitest';

import type { SchematicCase } from '../../../types';
import {
  resolveManualPlaceMode,
  resolveManualPlaceModeForFormat,
} from './manualPlacementUi';

const place = {
  formPosition: { kind: 'CupSlot', slotKey: 'S1' },
  placeable: true,
  feedOrigin: { kind: 'Qualification', sourceStageId: 'source' },
} as SchematicCase;

const completed = [{ stageId: 'source', status: 'Completed' }];

describe('manual placement format', () => {
  it('opens a completed qualification feed on Cup and when the format is omitted', () => {
    expect(resolveManualPlaceMode(place, completed)).toBe('editable');
    expect(resolveManualPlaceMode(place, completed, 'Cup')).toBe('editable');
  });

  it('opens a Swiss qualification feed when the source is completed', () => {
    expect(
      resolveManualPlaceModeForFormat(place, completed, {
        formatKind: 'Swiss',
      }),
    ).toBe('editable');
  });
});
