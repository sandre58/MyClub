import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';

import type { StructureStageHubSummary } from '../../../types';
import { CompositionMeter } from './structurePhaseEntriesRail';

const t = (key: string) => key;

function stage(structureIssues: string[]): StructureStageHubSummary {
  return {
    stageId: 's1',
    name: 'Phase',
    status: 'Draft',
    formatKind: 'Championship',
    structureIssues,
  } as StructureStageHubSummary;
}

describe('CompositionMeter verdict', () => {
  it('words no gap the Host did not report', () => {
    render(<CompositionMeter entries={4} places={8} t={t} stage={stage([])} />);

    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });

  it.each([
    ['PopulationShortfall', 4, 'entries.meter.shortfall'],
    ['OverCapacityEdge', 10, 'entries.meter.surplus'],
  ])('words the Host verdict %s', (code, entries, message) => {
    render(
      <CompositionMeter
        entries={entries}
        places={8}
        t={t}
        stage={stage([code])}
      />,
    );

    expect(screen.getByRole('status')).toHaveTextContent(message);
  });
});
