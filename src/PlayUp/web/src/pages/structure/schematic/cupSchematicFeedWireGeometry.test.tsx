import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { render } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import i18n from '../../../i18n';
import hostFixture from './fixtures/cup-schematic-8-4-draft.host.json';
import type { StageSchematic } from '../../../types';
import {
  countHorizontalSegmentsToX,
  cupJunctionX,
  cupPairOrdinalAnchorX,
  cupPairOrdinalFitsLeftOfJunction,
  cupPairOrdinalLeftOfJunctionX,
  CUP_PAIR_ORDINAL_JUNCTION_MARGIN,
  cupPairWireExitEndX,
  cupSlotLeftX,
  cupSlotWireStartX,
  CUP_SLOT_WIRE_INSET,
  estimatePairOrdinalHalfWidth,
  hasHorizontalInsideSlotColumn,
  hasHorizontalLeftOfJunction,
  isPointInsideSlotColumn,
  lastHorizontalWireSegment,
  parseWirePath,
} from './cupSchematicFeedWireGeometry';
import { PhaseSchematic } from './phaseSchematic';

await i18n.changeLanguage('fr');

const phaseSchematicCss = readFileSync(
  join(fileURLToPath(import.meta.url), '../../phase-schematic.css'),
  'utf8',
);

const m = {
  slotH: 48,
  pairGap: 6,
  groupGap: 16,
  colGap: 88,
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
    const slotLefts = [1, 2, 3].map(
      (col) => cupSlotLeftX(col, m) - CUP_SLOT_WIRE_INSET,
    );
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
      expect(countHorizontalSegmentsToX(feedDs, left)).toBe(0);
      expect(
        countHorizontalSegmentsToX(feedDs, left - CUP_SLOT_WIRE_INSET),
      ).toBeGreaterThan(0);
    }
    const ds = new Set([...feedDs, ...wireDs]);
    expect(ds.size).toBe(feedDs.length + wireDs.length);
  });

  it('places pair ordinals left of the junction bar at outgoing wire height', () => {
    expect(phaseSchematicCss).not.toMatch(/\.schematic-cup__pair-ordinal-bg/);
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
      const wire = text.parentElement
        ?.querySelector('.schematic-cup__wire-line')
        ?.getAttribute('d');
      expect(wire).toBeTruthy();
      const outgoing = lastHorizontalWireSegment(wire!);
      expect(outgoing).not.toBeNull();
      const junctionMatch = wire!.match(/M\s+([\d.]+)\s+[\d.]+\s+V/);
      expect(junctionMatch).toBeTruthy();
      const junctionX = Number(junctionMatch![1]);
      const labelX = Number(text.getAttribute('x'));
      const labelY = Number(text.getAttribute('y'));
      expect(text.getAttribute('text-anchor')).toBe('end');
      const wireStart = parseWirePath(wire!).find((seg) => seg.kind === 'M')?.x;
      expect(wireStart).toBeDefined();
      const half = estimatePairOrdinalHalfWidth(content, 'full');
      expect(labelX - half * 2).toBeGreaterThanOrEqual(wireStart!);
      if (labelX <= junctionX) {
        expect(labelX).toBeCloseTo(cupPairOrdinalLeftOfJunctionX(junctionX), 0);
      }
      expect(labelY).toBeCloseTo(outgoing!.y, 0);
      expect(text.getAttribute('dominant-baseline')).toBe('middle');
      expect(
        container.querySelector('.schematic-cup__pair-ordinal-bg'),
      ).toBeNull();
      checked += 1;
    }
    expect(checked).toBeGreaterThan(0);
  });

  it('draws an outgoing horizontal for first-round pairs without a downstream column', () => {
    const schematic = structuredClone(hostFixture) as StageSchematic;
    schematic.cupShape = {
      ...schematic.cupShape!,
      roundCount: 1,
      thirdPlace: false,
    };
    schematic.cases = schematic.cases.filter(
      (c) => (c.formPosition.roundOrder ?? 0) === 0,
    );
    schematic.connections = schematic.connections.filter(
      (c) => c.roundOrder === 0,
    );
    schematic.feedWires = [];
    const { container } = render(
      <PhaseSchematic schematic={schematic} terminal={false} />,
    );
    const exitX = cupPairWireExitEndX(0, 0, m, false);
    const wires = [
      ...container.querySelectorAll('.schematic-cup__wire-line'),
    ].map((el) => el.getAttribute('d') ?? '');
    expect(wires.length).toBeGreaterThan(0);
    for (const d of wires) {
      const outgoing = lastHorizontalWireSegment(d);
      expect(outgoing).not.toBeNull();
      expect(outgoing!.x2).toBeCloseTo(exitX, 0);
    }
    const firstWireStart = parseWirePath(wires[0]!)[0];
    expect(firstWireStart?.kind).toBe('M');
    if (firstWireStart?.kind === 'M') {
      expect(firstWireStart.x).toBe(cupSlotWireStartX(0, m));
    }
  });

  it('fits pair ordinals left of the junction at full, crest and compact metrics', () => {
    const densities = [
      { metrics: m, density: 'full' as const },
      { metrics: mCompact, density: 'crest' as const },
      { metrics: mCompact, density: 'compact' as const },
    ];
    for (const { metrics, density } of densities) {
      const junction = cupJunctionX(0, metrics);
      const wireStart = cupSlotWireStartX(0, metrics);
      for (const pairKey of ['P1', 'T2-P1', 'T4-P1'] as const) {
        expect(
          cupPairOrdinalFitsLeftOfJunction(
            junction,
            wireStart,
            pairKey,
            density,
          ),
        ).toBe(true);
      }
    }
  });

  it('anchors compact pair ordinals against the junction with margin', () => {
    const junction = cupJunctionX(0, mCompact);
    const wireStart = cupSlotWireStartX(0, mCompact);
    const labelX = cupPairOrdinalAnchorX(junction, wireStart, 'P1', 'compact');
    expect(labelX).toBeLessThanOrEqual(
      cupPairOrdinalLeftOfJunctionX(junction, CUP_PAIR_ORDINAL_JUNCTION_MARGIN),
    );
    const half = estimatePairOrdinalHalfWidth('P1', 'compact');
    expect(labelX - half * 2).toBeGreaterThanOrEqual(wireStart);
  });
});
