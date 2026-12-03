import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import i18n from '../../../i18n';
import hostFixture from './fixtures/cup-schematic-8-4-draft.host.json';
import type { StageSchematic } from '../../../types';
import { PhaseSchematic } from './phaseSchematic';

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
      container.querySelector('.schematic-cup__third-place-label'),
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
      container.querySelector('.schematic-cup__third-place-label'),
    ).not.toBeNull();
    expect(
      container.querySelector(
        '.schematic-cup__pair-ordinal[data-production-state="materialized"]',
      )?.textContent,
    ).toContain('T4-P1');
  });
});
