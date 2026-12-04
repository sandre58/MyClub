import { render } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import i18n from '../../../i18n';
import type { SchematicConnection, StageSchematic } from '../../../types';
import { PhaseSchematic } from './phaseSchematic';

await i18n.changeLanguage('fr');

const RENDER_BUDGET_MS = 2_500;

function buildLargeCupSchematic(
  confrontations: number,
  roundCount: number,
): StageSchematic {
  const firstRoundSlots = confrontations * 2;
  const slotTotal = 2 * firstRoundSlots - 2;
  const cases = Array.from({ length: slotTotal }, (_, i) => ({
    formPosition: {
      kind: 'CupSlot' as const,
      slotKey: `S${i + 1}`,
    },
    entry: null,
    assignment: null,
  }));
  const connections: SchematicConnection[] = Array.from(
    { length: confrontations },
    (_, i) => ({
      roundOrder: 1,
      matchNumber: i + 1,
      pairKey: `P${i + 1}`,
      slotAKey: `S${i * 2 + 1}`,
      slotBKey: `S${i * 2 + 2}`,
    }),
  );
  return {
    stageId: 'perf',
    competitionId: 'c1',
    name: 'Perf',
    status: 'Draft',
    formatKind: 'Cup',
    cases,
    connections,
    feedWires: [],
    cupShape: {
      firstRoundConfrontations: confrontations,
      roundCount,
      thirdPlace: false,
    },
    cupRoundCount: roundCount,
  };
}

describe('cupSchematicRenderPerf', () => {
  it('renders 128 confrontations × 8 rounds within budget', () => {
    const schematic = buildLargeCupSchematic(128, 8);
    const start = performance.now();
    const { container } = render(
      <PhaseSchematic schematic={schematic} terminal />,
    );
    const elapsed = performance.now() - start;
    expect(container.querySelector('.schematic-cup--multi')).not.toBeNull();
    expect(container.querySelectorAll('.schematic-cup__round').length).toBe(8);
    expect(elapsed).toBeLessThan(RENDER_BUDGET_MS);
  });
});
