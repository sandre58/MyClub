import { render, waitFor } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import i18n from '../../../i18n';
import type { SchematicConnection, StageSchematic } from '../../../types';
import { measureCupSchematicLayoutWidth } from '../../../model/structure/schematic/cupSchematicLayoutWidth';
import { PhaseSchematic } from './phaseSchematic';

await i18n.changeLanguage('fr');

const PIXEL_7_VIEWPORT_WIDTH = 412;

const fullMetrics = {
  slotH: 48,
  pairGap: 6,
  groupGap: 16,
  colGap: 88,
  slotColW: 148,
};

function cupSlot(key: string, roundOrder = 0) {
  return {
    formPosition: {
      kind: 'CupSlot' as const,
      slotKey: key,
      roundOrder,
    },
    entry: { entryId: key, displayName: key },
    assignment: null,
  };
}

function cupConnection(
  roundOrder: number,
  a: string,
  b: string,
  pairKey: string,
): SchematicConnection {
  return {
    roundOrder,
    slotAKey: a,
    slotBKey: b,
    matchNumber: 0,
    pairKey,
  };
}

describe('cupSchematicDensity', () => {
  it('measures one-round width as a single column plus junction gap only', () => {
    const width = measureCupSchematicLayoutWidth(1, false, fullMetrics);
    expect(width).toBe(fullMetrics.slotColW + fullMetrics.colGap);
    expect(width).toBeLessThan(PIXEL_7_VIEWPORT_WIDTH);
  });

  it('keeps heritage two-pair one-round cup on full density at Pixel 7 width', async () => {
    const cases = [cupSlot('S1'), cupSlot('S2'), cupSlot('S3'), cupSlot('S4')];
    const schematic: StageSchematic = {
      stageId: 'h',
      competitionId: 'c',
      name: 'Tableau',
      status: 'Draft',
      formatKind: 'Cup',
      cases,
      connections: [
        cupConnection(0, 'S1', 'S2', 'P1'),
        cupConnection(0, 'S3', 'S4', 'P2'),
      ],
      feedWires: [],
      cupRoundCount: 1,
    };

    const { container } = render(
      <div style={{ width: PIXEL_7_VIEWPORT_WIDTH }}>
        <PhaseSchematic schematic={schematic} terminal />
      </div>,
    );
    const fit = container.querySelector('.schematic-cup-fit');

    await waitFor(() => {
      expect(fit?.getAttribute('data-cup-density')).toBe('full');
    });
    expect(
      container.querySelector('.schematic-slot--full .schematic-slot__primary'),
    ).not.toBeNull();
  });
});
