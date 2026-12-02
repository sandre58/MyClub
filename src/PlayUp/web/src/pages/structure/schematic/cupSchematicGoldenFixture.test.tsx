import { render } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import i18n from '../../../i18n';
import hostFixture from './fixtures/cup-schematic-8-4-draft.host.json';
import type { StageSchematic } from '../../../types';
import { PhaseSchematic } from './phaseSchematic';

await i18n.changeLanguage('fr');

describe('cup schematic golden host fixture', () => {
  it('renders inter-round feed wires for real 8-4 draft API payload', () => {
    const schematic = hostFixture as StageSchematic;
    const { container } = render(<PhaseSchematic schematic={schematic} />);

    expect(container.querySelector('.schematic-cup--multi')).not.toBeNull();
    const feedWires = schematic.feedWires?.length ?? 0;
    expect(feedWires).toBeGreaterThan(0);
    expect(
      container.querySelectorAll('.schematic-cup__feed-wire'),
    ).toHaveLength(feedWires);
    expect(
      container.querySelectorAll('.schematic-cup__wire-line').length,
    ).toBeGreaterThan(0);
  });
});
