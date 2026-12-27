import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import i18n from '../../../i18n';
import hostFixture from './fixtures/cup-schematic-8-4-draft.host.json';
import type { StageSchematic } from '../../../types';
import {
  cupTerminalWireEndX,
  lastHorizontalWireSegment,
  pathHasHorizontalToX,
} from '../../../model/structure/schematic/cupSchematicFeedWireGeometry';
import { PhaseSchematic } from './phaseSchematic';

const m = {
  slotH: 48,
  pairGap: 6,
  groupGap: 16,
  colGap: 88,
  slotColW: 148,
};

await i18n.changeLanguage('fr');

describe('cup schematic golden host fixture', () => {
  it('renders inter-round feed wires for real 8-4 draft API payload', () => {
    const schematic = hostFixture as StageSchematic;
    const { container } = render(
      <PhaseSchematic schematic={schematic} terminal />,
    );

    expect(container.querySelector('.schematic-cup--multi')).not.toBeNull();
    const feedWires = schematic.feedWires ?? [];
    const winnerWires = feedWires.filter((wire) => wire.outcome !== 'Loser');
    expect(winnerWires.length).toBeGreaterThan(0);
    expect(
      container.querySelectorAll('.schematic-cup__feed-wire'),
    ).toHaveLength(winnerWires.length);
    expect(schematic.cupShape?.roundCount).toBe(4);
    expect(container.querySelectorAll('.schematic-cup__round')).toHaveLength(4);
    expect(
      container.querySelector('.schematic-cup__round-header--third-place'),
    ).not.toBeNull();
    expect(screen.getByText('Petite finale')).toBeInTheDocument();
    expect(
      container.querySelectorAll('.schematic-slot[data-slot-key^="T4-"]')
        .length,
    ).toBeGreaterThanOrEqual(2);
    expect(
      container.querySelectorAll('.schematic-slot[data-slot-key^="PF-"]')
        .length,
    ).toBe(2);
    expect(container.querySelector('.schematic-cup__trophy')).not.toBeNull();
    expect(
      container.querySelectorAll(
        '.schematic-cup__feed-wire[data-feed-outcome="Loser"]',
      ),
    ).toHaveLength(0);
    expect(
      container.querySelectorAll('.schematic-cup__wire-line').length,
    ).toBeGreaterThan(0);
  });

  it('draws a terminal wire from the T4 junction toward the trophy', () => {
    const schematic = hostFixture as StageSchematic;
    const terminalX = cupTerminalWireEndX(3, m);
    const { container } = render(
      <PhaseSchematic schematic={schematic} terminal />,
    );
    const lines = container.querySelectorAll('.schematic-cup__wire-line');
    expect(
      [...lines].some((el) =>
        pathHasHorizontalToX(el.getAttribute('d') ?? '', terminalX),
      ),
    ).toBe(true);
    const finalOrdinal = document.querySelector(
      '.schematic-cup__pair-ordinal[aria-label="T4-P1"]',
    );
    expect(finalOrdinal).not.toBeNull();
    expect(
      [...finalOrdinal!.childNodes]
        .filter((node) => node.nodeType === Node.TEXT_NODE)
        .map((node) => node.textContent ?? '')
        .join('')
        .trim(),
    ).toBe('P1');
    expect(finalOrdinal!.getAttribute('text-anchor')).toBe('end');
    const finalWire = finalOrdinal!.parentElement?.querySelector(
      '.schematic-cup__wire-line',
    );
    const outgoing = lastHorizontalWireSegment(
      finalWire?.getAttribute('d') ?? '',
    );
    expect(outgoing).not.toBeNull();
    expect(outgoing!.x2).toBeCloseTo(terminalX, 0);
  });

  it('draws a terminal wire for 8-4 terminal cup without third place', () => {
    const schematic = structuredClone(hostFixture) as StageSchematic;
    schematic.cupShape = {
      ...schematic.cupShape!,
      thirdPlace: false,
    };
    schematic.cases = schematic.cases.filter(
      (c) => !c.formPosition.slotKey?.startsWith('PF-'),
    );
    schematic.connections = schematic.connections.filter(
      (c) => !c.pairKey?.startsWith('PF-'),
    );
    schematic.feedWires = (schematic.feedWires ?? []).filter(
      (w) => !w.targetSlotKey.startsWith('PF-'),
    );
    const terminalX = cupTerminalWireEndX(3, m);
    const { container } = render(
      <PhaseSchematic schematic={schematic} terminal />,
    );
    expect(
      container.querySelector('.schematic-cup__round-header--third-place'),
    ).toBeNull();
    const lines = container.querySelectorAll('.schematic-cup__wire-line');
    expect(
      [...lines].some((el) =>
        pathHasHorizontalToX(el.getAttribute('d') ?? '', terminalX),
      ),
    ).toBe(true);
  });

  it('renders competitive final slots when third-place fixture is materialized', () => {
    const schematic = structuredClone(hostFixture) as StageSchematic;
    schematic.status = 'Ready';
    const finalConn = schematic.connections.find((c) => c.pairKey === 'T4-P1');
    expect(finalConn).toBeDefined();
    finalConn!.fixtureId = 'f-final';
    const pfConn = schematic.connections.find((c) => c.pairKey === 'PF-P1');
    pfConn!.fixtureId = 'f-pf';
    for (const c of schematic.cases) {
      if (
        c.formPosition.slotKey === 'T4-S1' ||
        c.formPosition.slotKey === 'T4-S2'
      ) {
        c.formPosition.fixtureId = 'f-final';
      }
      if (
        c.formPosition.slotKey === 'PF-S1' ||
        c.formPosition.slotKey === 'PF-S2'
      ) {
        c.formPosition.fixtureId = 'f-pf';
      }
    }
    const { container } = render(
      <PhaseSchematic schematic={schematic} terminal />,
    );
    expect(container.querySelectorAll('.schematic-cup__round')).toHaveLength(4);
    expect(
      container.querySelector('.schematic-cup__round-header--third-place'),
    ).not.toBeNull();
    expect(
      container.querySelector(
        '.schematic-cup__pair-ordinal[data-production-state="materialized"]',
      ),
    ).toHaveAttribute('aria-label', 'T4-P1');
  });
});
