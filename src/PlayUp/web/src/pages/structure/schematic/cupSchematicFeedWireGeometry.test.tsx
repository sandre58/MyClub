import { render } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import i18n from '../../../i18n';
import hostFixture from './fixtures/cup-schematic-8-4-draft.host.json';
import type { StageSchematic } from '../../../types';
import {
  cupSlotLeftX,
  isPointInsideSlotColumn,
} from './cupSchematicFeedWireGeometry';
import { PhaseSchematic } from './phaseSchematic';

await i18n.changeLanguage('fr');

const m = {
  slotH: 48,
  pairGap: 6,
  groupGap: 16,
  colGap: 76,
  slotColW: 148,
};

describe('cupSchematicFeedWireGeometry', () => {
  it('renders feed wire endpoints on slot column edges, not inside slots', () => {
    const schematic = hostFixture as StageSchematic;
    const { container } = render(
      <PhaseSchematic schematic={schematic} terminal />,
    );
    const paths = container.querySelectorAll('.schematic-cup__feed-wire');
    expect(paths.length).toBeGreaterThan(0);
    const slotLefts = [1, 2, 3].map((col) => cupSlotLeftX(col, m));
    for (const path of paths) {
      const d = path.getAttribute('d') ?? '';
      const end = d.match(/([\d.]+)\s+([\d.]+)\s*$/);
      expect(end).not.toBeNull();
      const x = Number(end![1]);
      expect(slotLefts).toContain(x);
      for (const col of [1, 2, 3]) {
        expect(isPointInsideSlotColumn(x, col, m)).toBe(false);
      }
    }
  });
});
