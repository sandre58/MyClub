import { render } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import i18n from '../../../i18n';
import hostFixture from './fixtures/cup-schematic-8-4-draft.host.json';
import type { StageSchematic } from '../../../types';
import {
  cupJunctionX,
  cupSlotLeftX,
  hasHorizontalInsideSlotColumn,
  hasHorizontalLeftOfJunction,
  isPointInsideSlotColumn,
  parseWirePath,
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
      expect(d).not.toMatch(/\bC\b/);
      let x = 0;
      for (const seg of parseWirePath(d)) {
        if (seg.kind === 'M') {
          x = seg.x;
        } else if (seg.kind === 'H') {
          x = seg.x2;
        } else if (seg.kind === 'V') {
          /* keep path cursor in sync */
        }
      }
      expect(slotLefts).toContain(x);
      for (const col of [1, 2, 3]) {
        expect(isPointInsideSlotColumn(x, col, m)).toBe(false);
      }
    }
  });

  it('does not draw orphan stubs or slot-interior horizontals on 8-4 draft', () => {
    const schematic = hostFixture as StageSchematic;
    const { container } = render(
      <PhaseSchematic schematic={schematic} terminal />,
    );
    const paths = [
      ...container.querySelectorAll('.schematic-cup__feed-wire'),
      ...container.querySelectorAll('.schematic-cup__wire-line'),
    ];
    expect(paths.length).toBeGreaterThan(0);
    const junctions = [0, 1, 2, 3].map((col) => cupJunctionX(col, m));
    for (const path of paths) {
      const d = path.getAttribute('d') ?? '';
      for (const junctionX of junctions) {
        expect(hasHorizontalLeftOfJunction(d, junctionX)).toBe(false);
      }
      for (const col of [0, 1, 2, 3]) {
        expect(hasHorizontalInsideSlotColumn(d, col, m)).toBe(false);
      }
    }
  });

  it('has at most one orthogonal trace per feed wire key', () => {
    const schematic = hostFixture as StageSchematic;
    const { container } = render(
      <PhaseSchematic schematic={schematic} terminal />,
    );
    const winners = (schematic.feedWires ?? []).filter(
      (w) => w.outcome !== 'Loser',
    );
    const rendered = container.querySelectorAll('.schematic-cup__feed-wire');
    expect(rendered.length).toBe(winners.length);
    const ds = new Set<string>();
    for (const el of rendered) {
      const d = el.getAttribute('d') ?? '';
      expect(parseWirePath(d).length).toBeGreaterThan(0);
      expect(ds.has(d)).toBe(false);
      ds.add(d);
    }
  });
});
