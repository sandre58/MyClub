import { render } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import i18n from '../../../i18n';
import hostFixture from './fixtures/cup-schematic-8-4-draft.host.json';
import type { StageSchematic } from '../../../types';
import {
  countHorizontalSegmentsToX,
  cupJunctionX,
  cupPairOrdinalLabelX,
  cupSlotLeftX,
  estimatePairOrdinalHalfWidth,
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

const mCompact = {
  slotH: 34,
  pairGap: 5,
  groupGap: 12,
  colGap: 64,
  slotColW: 112,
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

  it('does not duplicate inter-column horizontals between pair wires and feeds', () => {
    const schematic = hostFixture as StageSchematic;
    const { container } = render(
      <PhaseSchematic schematic={schematic} terminal />,
    );
    const feedDs = [
      ...container.querySelectorAll('.schematic-cup__feed-wire'),
    ].map((el) => el.getAttribute('d') ?? '');
    const wireDs = [
      ...container.querySelectorAll('.schematic-cup__wire-line'),
    ].map((el) => el.getAttribute('d') ?? '');
    const winners = (schematic.feedWires ?? []).filter(
      (w) => w.outcome !== 'Loser',
    );
    expect(feedDs.length).toBe(winners.length);
    for (let col = 1; col <= 3; col += 1) {
      const left = cupSlotLeftX(col, m);
      expect(countHorizontalSegmentsToX(wireDs, left)).toBe(0);
      expect(countHorizontalSegmentsToX(feedDs, left)).toBeGreaterThan(0);
    }
    const ds = new Set([...feedDs, ...wireDs]);
    expect(ds.size).toBe(feedDs.length + wireDs.length);
  });

  it('keeps pair ordinal labels at least 8px before the next column', () => {
    const schematic = hostFixture as StageSchematic;
    const { container } = render(
      <PhaseSchematic schematic={schematic} terminal />,
    );
    let checked = 0;
    for (const text of container.querySelectorAll(
      '.schematic-cup__pair-ordinal',
    )) {
      const content = text.textContent ?? '';
      if (!/^T[23]-P\d+$/.test(content) && content !== 'PF-P1') {
        continue;
      }
      const x = Number(text.getAttribute('x'));
      const col = content.startsWith('T2-')
        ? 2
        : content.startsWith('T3-')
          ? 3
          : null;
      if (col != null) {
        checked += 1;
        const half = estimatePairOrdinalHalfWidth(content, 'full');
        const junction = cupJunctionX(col - 1, m);
        const nextLeft = cupSlotLeftX(col, m);
        expect(x).toBe(cupPairOrdinalLabelX(junction, nextLeft, 8, half));
        expect(x + half).toBeLessThanOrEqual(nextLeft - 8);
        const minCenter = junction + 8 + half;
        const maxCenter = nextLeft - 8 - half;
        if (maxCenter >= minCenter) {
          expect(x - half).toBeGreaterThanOrEqual(junction + 8);
        }
      }
      if (content === 'PF-P1') {
        checked += 1;
        const pfColLeft = cupSlotLeftX(3, m);
        const junction = pfColLeft + m.slotColW + m.colGap / 2;
        const toward = pfColLeft + m.slotColW + m.colGap;
        const half = estimatePairOrdinalHalfWidth('PF-P1', 'full');
        expect(text.getAttribute('text-anchor')).toBe('middle');
        expect(x).toBe(cupPairOrdinalLabelX(junction, toward, 8, half));
        const wire = text
          .closest('g')
          ?.querySelector('.schematic-cup__wire-line')
          ?.getAttribute('d');
        expect(wire).toBeTruthy();
        const ordinals: number[] = [];
        for (const seg of parseWirePath(wire!)) {
          if (seg.kind === 'M') {
            ordinals.push(seg.y);
          }
          if (seg.kind === 'H') {
            ordinals.push(seg.y);
          }
          if (seg.kind === 'V') {
            ordinals.push(seg.y1, seg.y2);
          }
        }
        const labelY = Number(text.getAttribute('y'));
        const wireTop = Math.min(...ordinals);
        expect(labelY).toBeLessThan(wireTop - 4);
      }
    }
    expect(checked).toBeGreaterThan(0);
  });

  it('enforces 8px pair-ordinal margins under compact column metrics', () => {
    const junction = cupJunctionX(0, mCompact);
    const nextLeft = cupSlotLeftX(1, mCompact);
    const half = estimatePairOrdinalHalfWidth('P1', 'compact');
    const labelX = cupPairOrdinalLabelX(junction, nextLeft, 8, half);
    expect(labelX + half).toBeLessThanOrEqual(nextLeft - 8);
    expect(labelX).toBeGreaterThanOrEqual(junction + 8 - half);
  });
});
