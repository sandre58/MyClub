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
  cupPairExitWireLength,
  cupPairExitWireSpan,
  cupPairJunctionX,
  cupPairOrdinalAnchorX,
  cupPairOrdinalFitsLeftOfJunction,
  cupPairOrdinalHookTextMaxWidth,
  cupPairOrdinalLeftOfJunctionX,
  cupPairOrdinalTextWidthPx,
  CUP_PAIR_ORDINAL_JUNCTION_MARGIN,
  cupPairWireExitEndX,
  cupPairOrdinalFontTier,
  cupSchematicPairOrdinalShortLabel,
  cupSlotLeftX,
  cupSlotWireStartX,
  CUP_SLOT_WIRE_INSET,
  estimatePairOrdinalHalfWidth,
  hasHorizontalInsideSlotColumn,
  hasHorizontalLeftOfJunction,
  isPointInsideSlotColumn,
  lastHorizontalWireSegment,
  parseWirePath,
} from '../../../model/structure/schematic/cupSchematicFeedWireGeometry';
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

const mCrest = {
  slotH: 34,
  pairGap: 5,
  groupGap: 12,
  colGap: 64,
  slotColW: 112,
};

const mCompact = {
  slotH: 28,
  pairGap: 4,
  groupGap: 10,
  colGap: 52,
  slotColW: 88,
};

function cupOrdinalVisibleText(el: Element): string {
  return [...el.childNodes]
    .filter((node) => node.nodeType === Node.TEXT_NODE)
    .map((node) => node.textContent ?? '')
    .join('')
    .trim();
}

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
    for (const path of paths) {
      const d = path.getAttribute('d') ?? '';
      const isFeedWire = path.classList.contains('schematic-cup__feed-wire');
      if (!isFeedWire) {
        for (const match of d.matchAll(/M\s+([\d.]+)\s+[\d.]+\s+V/g)) {
          const junctionX = Number(match[1]);
          expect(hasHorizontalLeftOfJunction(d, junctionX)).toBe(false);
        }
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

  it('shortens schematic wire ordinals to the within-round Pn label', () => {
    expect(cupSchematicPairOrdinalShortLabel('P4')).toBe('P4');
    expect(cupSchematicPairOrdinalShortLabel('T2-P1')).toBe('P1');
    expect(cupSchematicPairOrdinalShortLabel('T4-P1')).toBe('P1');
    expect(cupSchematicPairOrdinalShortLabel('PF-P1')).toBe('P1');
  });

  it('places every pair ordinal left of the junction bar at outgoing wire height', () => {
    expect(phaseSchematicCss).not.toMatch(/\.schematic-cup__pair-ordinal-bg/);
    const schematic = hostFixture as StageSchematic;
    const { container } = render(
      <PhaseSchematic schematic={schematic} terminal />,
    );
    const ordinals = container.querySelectorAll('.schematic-cup__pair-ordinal');
    expect(ordinals.length).toBeGreaterThan(0);
    for (const text of ordinals) {
      const shortLabel = cupOrdinalVisibleText(text);
      expect(shortLabel).toMatch(/^P\d+$/);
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
      const compactTight = text.classList.contains(
        'schematic-cup__pair-ordinal--compact-tight',
      );
      const density = (container
        .querySelector('.schematic-cup--multi')
        ?.getAttribute('data-cup-density') ?? 'full') as
        'full' | 'crest' | 'compact';
      const tier = compactTight
        ? 'compactTight'
        : density === 'compact'
          ? 'compact'
          : density;
      const half = estimatePairOrdinalHalfWidth(shortLabel, tier);
      expect(labelX).toBeCloseTo(cupPairOrdinalAnchorX(junctionX), 0);
      expect(labelX).toBeLessThanOrEqual(
        junctionX - CUP_PAIR_ORDINAL_JUNCTION_MARGIN,
      );
      expect(labelX - half * 2).toBeGreaterThanOrEqual(wireStart!);
      expect(labelY).toBeCloseTo(outgoing!.y, 0);
      expect(text.getAttribute('dominant-baseline')).toBe('middle');
      const fullKey = text.querySelector('title')?.textContent?.trim();
      expect(fullKey?.length).toBeGreaterThan(0);
      expect(text.getAttribute('aria-label')).toBe(fullKey);
    }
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

  it('uses proportional exit wire length per density (6px inset included)', () => {
    const lastCol = 3;
    const cases = [
      { metrics: m, expected: 14 },
      { metrics: mCrest, expected: 10 },
      { metrics: mCompact, expected: 8 },
    ];
    for (const { metrics, expected } of cases) {
      expect(cupPairExitWireLength(metrics)).toBe(expected);
      for (const col of [0, 1, 2]) {
        expect(cupPairExitWireSpan(col, lastCol, metrics, false)).toBeCloseTo(
          expected,
          0,
        );
        const junction = cupPairJunctionX(col, lastCol, metrics, false);
        const exitEnd = cupPairWireExitEndX(col, lastCol, metrics, false);
        expect(exitEnd - junction).toBeCloseTo(expected, 0);
      }
    }
    const stubCol = 0;
    const stubLastCol = 0;
    expect(cupPairExitWireSpan(stubCol, stubLastCol, m, false)).toBeCloseTo(
      14,
      0,
    );
  });

  it('fits short ordinals left of the junction at full, crest and compact metrics', () => {
    const lastCol = 3;
    const densities = [
      { metrics: m, density: 'full' as const },
      { metrics: mCrest, density: 'crest' as const },
      { metrics: mCompact, density: 'compact' as const },
    ];
    for (const { metrics, density } of densities) {
      const junction = cupJunctionX(0, metrics, lastCol);
      const wireStart = cupSlotWireStartX(0, metrics);
      for (const shortLabel of ['P1', 'P2', 'P4'] as const) {
        const tier = density === 'compact' ? 'compact' : density;
        expect(
          cupPairOrdinalFitsLeftOfJunction(
            junction,
            wireStart,
            shortLabel,
            tier,
          ),
        ).toBe(true);
      }
    }
  });

  it('fits P9, P10 and P16 within the hook at applied compact and crest sizes', () => {
    const cases = [
      { metrics: mCompact, tier: 'compact' as const },
      { metrics: mCrest, tier: 'crest' as const },
    ];
    const lastCol = 3;
    for (const { metrics, tier } of cases) {
      const junction = cupJunctionX(0, metrics, lastCol);
      const wireStart = cupSlotWireStartX(0, metrics);
      const maxWidth = cupPairOrdinalHookTextMaxWidth(junction, wireStart);
      for (const label of ['P9', 'P10', 'P16'] as const) {
        const appliedTier =
          tier === 'compact'
            ? cupPairOrdinalFontTier('compact', label, junction, wireStart)
            : tier;
        if (tier === 'compact') {
          expect(appliedTier, `${label} compact tier`).toBe('compact');
        }
        expect(
          cupPairOrdinalTextWidthPx(label, appliedTier),
          `${label} ${appliedTier} width`,
        ).toBeLessThanOrEqual(maxWidth);
        expect(
          cupPairOrdinalFitsLeftOfJunction(
            junction,
            wireStart,
            label,
            appliedTier,
          ),
          `${label} ${appliedTier} fit`,
        ).toBe(true);
      }
    }
  });

  it('uses 8px compact-tight only when 9px compact cannot fit', () => {
    const junction = cupJunctionX(0, mCompact, 3);
    const wireStart = cupSlotWireStartX(0, mCompact);
    expect(cupPairOrdinalFontTier('compact', 'P99', junction, wireStart)).toBe(
      'compact',
    );
    const narrowJunction = 30;
    const narrowWireStart = 10;
    expect(
      cupPairOrdinalFontTier(
        'compact',
        'P100',
        narrowJunction,
        narrowWireStart,
      ),
    ).toBe('compactTight');
    expect(
      cupPairOrdinalFitsLeftOfJunction(
        narrowJunction,
        narrowWireStart,
        'P100',
        'compactTight',
      ),
    ).toBe(true);
  });

  it('reports when an ordinal cannot fit the hook opening', () => {
    expect(cupPairOrdinalFitsLeftOfJunction(30, 10, 'P999', 'full')).toBe(
      false,
    );
    const junction = cupJunctionX(0, m, 3);
    const wireStart = cupSlotWireStartX(0, m);
    expect(
      cupPairOrdinalFitsLeftOfJunction(junction, wireStart, 'P1', 'full'),
    ).toBe(true);
  });

  it('anchors compact pair ordinals on the junction without shifting right', () => {
    const junction = cupJunctionX(0, mCompact, 3);
    const wireStart = cupSlotWireStartX(0, mCompact);
    const labelX = cupPairOrdinalAnchorX(junction);
    expect(labelX).toBeCloseTo(
      cupPairOrdinalLeftOfJunctionX(junction, CUP_PAIR_ORDINAL_JUNCTION_MARGIN),
      0,
    );
    const half = estimatePairOrdinalHalfWidth('P1', 'compact');
    expect(labelX - half * 2).toBeGreaterThanOrEqual(wireStart);
  });
});
