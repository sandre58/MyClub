import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';

import { StructureMatchPhaseProgressGauge } from './StructureMatchPhaseProgressGauge';

describe('StructureMatchPhaseProgressGauge', () => {
  it('uses info legend from enums when exploitationEnumsLegend is set', () => {
    const { container } = render(
      <StructureMatchPhaseProgressGauge
        finished={1}
        total={4}
        open={2}
        cancelled={0}
        layout="finishedTotal"
        phaseStatus="Running"
        exploitationEnumsLegend={{
          id: 'swiss-awaiting-legend',
          codes: ['SwissAwaitingRoundResults'],
        }}
      />,
    );

    expect(
      screen.getByText(/résultats du tour en cours|current Swiss round/i),
    ).toBeInTheDocument();
    const legend = container.querySelector('#swiss-awaiting-legend');
    expect(legend).toBeTruthy();
    expect(
      legend?.querySelector(
        '.structure-operational-strip__message[data-kind="info"]',
      ),
    ).toBeTruthy();
    expect(
      container.querySelector('.structure-operational-strip__aside'),
    ).toHaveAttribute('data-pool-tone', 'brand');
  });

  it('renders multiple enum legends stacked', () => {
    render(
      <StructureMatchPhaseProgressGauge
        finished={0}
        total={2}
        open={2}
        cancelled={0}
        layout="finishedTotal"
        phaseStatus="Ready"
        exploitationEnumsLegend={{
          id: 'swiss-legend',
          codes: ['SwissStartPhaseForNextRound', 'SwissAwaitingRoundResults'],
        }}
      />,
    );

    const legends = document.querySelectorAll(
      '.structure-operational-strip__message[data-kind="info"]',
    );
    expect(legends).toHaveLength(2);
  });
});
