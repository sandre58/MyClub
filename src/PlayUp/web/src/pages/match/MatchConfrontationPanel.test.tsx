import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import type { MatchConfrontation } from '../../types';
import { MatchConfrontationPanel } from './MatchConfrontationPanel';

function confrontation(
  overrides: Partial<MatchConfrontation> = {},
): MatchConfrontation {
  return {
    viewingLegIndex: 2,
    legs: [
      {
        legIndex: 1,
        matchId: 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa',
        score: null,
        resultType: null,
        extraTimePlayed: false,
        shootout: null,
      },
      {
        legIndex: 2,
        matchId: 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb',
        score: { homeGoals: 1, awayGoals: 0 },
        resultType: 'Played',
        extraTimePlayed: false,
        shootout: null,
      },
    ],
    aggregate: {
      firstEntryId: 'home',
      secondEntryId: 'away',
      firstEntryDisplayName: 'Alpha',
      secondEntryDisplayName: 'Beta',
      firstEntryGoals: 1,
      secondEntryGoals: 0,
      completedLegCount: 1,
      firstEntryAwayGoals: null,
      secondEntryAwayGoals: null,
      tie: null,
    },
    ...overrides,
  };
}

describe('MatchConfrontationPanel', () => {
  it('uses Aller and Retour row labels instead of Manche N', () => {
    render(
      <MatchConfrontationPanel
        confrontation={confrontation({
          legs: [
            {
              legIndex: 1,
              matchId: 'a',
              score: { homeGoals: 2, awayGoals: 0 },
              resultType: 'Played',
              extraTimePlayed: false,
              shootout: null,
            },
            {
              legIndex: 2,
              matchId: 'b',
              score: null,
              resultType: null,
              extraTimePlayed: false,
              shootout: null,
            },
          ],
        })}
      />,
    );

    expect(screen.getByText('Aller')).toBeInTheDocument();
    expect(screen.getByText('Retour')).toBeInTheDocument();
    expect(screen.queryByText('Manche 1')).not.toBeInTheDocument();
    expect(screen.queryByText('Manche 2')).not.toBeInTheDocument();
  });

  it('shows after-leg copy for the highest finished leg index', () => {
    render(<MatchConfrontationPanel confrontation={confrontation()} />);

    expect(screen.getByText(/Après la manche 2/)).toBeInTheDocument();
    expect(screen.queryByText(/Après la manche 1/)).not.toBeInTheDocument();
  });
});
