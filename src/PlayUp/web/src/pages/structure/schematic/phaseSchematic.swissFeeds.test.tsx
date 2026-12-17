import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';

import type { StageSchematic } from '../../../types';
import { PhaseSchematic } from './phaseSchematic';

function swiss(): StageSchematic {
  return {
    stageId: 'swiss',
    competitionId: 'c',
    name: 'Suisse',
    status: 'Draft',
    formatKind: 'Swiss',
    swissRoundCount: 3,
    connections: [],
    cases: [
      {
        formPosition: { kind: 'CupSlot', slotKey: 'S1', roundName: 'Tour 1' },
        placeable: false,
        feedOrigin: {
          kind: 'Qualification',
          selectionMode: 'Position',
          selectionValue: 1,
          groupName: 'A',
        },
      },
      {
        formPosition: { kind: 'CupSlot', slotKey: 'S2', roundName: 'Tour 1' },
        placeable: false,
        assignment: { entryId: 'alpha', displayName: 'Alpha' },
        feedOrigin: { kind: 'Qualification', selectionValue: 1 },
      },
      {
        formPosition: { kind: 'CupSlot', slotKey: 'S3', roundName: 'Exempt' },
      },
    ],
    expectedFormParticipants: {
      resolved: [
        { entry: { entryId: 'alpha', displayName: 'Alpha' } },
        { entry: { entryId: 'gamma', displayName: 'Gamma' } },
      ],
      pending: [
        {
          kind: 'Qualification',
          selectionMode: 'Position',
          selectionValue: 2,
          rankingScope: 'Overall',
        },
      ],
    },
  };
}

describe('Swiss schematic feeds', () => {
  it('shows the feed on a fed case, the team once, and pending form teams', () => {
    const { container } = render(<PhaseSchematic schematic={swiss()} />);

    expect(screen.getByText('1er du groupe A')).toBeInTheDocument();
    expect(
      screen.queryByText(/Se remplit par la progression de l.arbre/),
    ).toBeNull();
    expect(screen.getAllByText('Alpha')).toHaveLength(1);
    expect(screen.getByText('Équipes attendues')).toBeInTheDocument();
    expect(screen.getByText('Gamma')).toBeInTheDocument();
    expect(screen.getByText('2e du classement')).toBeInTheDocument();
    const fed = container.querySelector('[data-slot-key="S1"]');
    expect(fed).not.toBeNull();
    expect(fed).not.toHaveClass('schematic-slot--interactive');
  });
});
