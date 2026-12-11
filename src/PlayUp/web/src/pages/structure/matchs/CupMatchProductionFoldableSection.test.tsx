import { fireEvent, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';

import type { StructureStageHubSummary } from '../../../types';
import { renderWithI18n } from '../../../test/renderWithI18n';
import { CupMatchProductionFoldableSection } from './CupMatchProductionFoldableSection';

const tieFormat = {
  numberOfLegs: 1,
  aggregateScoring: false,
  hasAwayGoalsRule: false,
  hasTieExtraTime: false,
  hasTiePenaltyShootout: false,
};

function cupStage(
  partial: Partial<StructureStageHubSummary> = {},
): StructureStageHubSummary {
  return {
    stageId: 'stage',
    name: 'Cup',
    status: 'Ready',
    teamCount: 8,
    matchCount: 0,
    numberOfPeriods: 2,
    durationPerPeriod: 45,
    hasExtraTime: false,
    hasPenaltyShootout: false,
    hasDrawRules: false,
    hasQualificationRules: false,
    qualificationPathCount: 0,
    hasProgressionRules: false,
    progressionPathCount: 0,
    hasTieFormat: false,
    formatKind: 'Cup',
    ...partial,
  };
}

const multiRoundCupTree = cupStage({
  cupTreeRounds: [
    {
      cupTreeRoundNumber: 1,
      roundId: 'r1',
      name: 'Huitièmes',
      tieFormat,
      materializeEligibleCount: 4,
      materializeCommandEnabled: true,
      matchSlotCapacity: 4,
      materializedMatchSlotCount: 2,
    },
    {
      cupTreeRoundNumber: 2,
      roundId: 'r2',
      name: 'Quarts',
      tieFormat,
      materializeEligibleCount: 0,
      materializeCommandEnabled: false,
      matchSlotCapacity: 2,
      materializedMatchSlotCount: 0,
    },
  ],
});

describe('CupMatchProductionFoldableSection', () => {
  it('renders gauge only without a fold header for a single-round cup', () => {
    const { container } = renderWithI18n(
      <CupMatchProductionFoldableSection
        stage={cupStage({
          cupTreeRounds: [
            {
              cupTreeRoundNumber: 1,
              roundId: 'r1',
              name: 'Tour 1',
              tieFormat,
              materializeEligibleCount: 4,
              materializeCommandEnabled: true,
              matchSlotCapacity: 4,
              materializedMatchSlotCount: 0,
            },
          ],
        })}
        gauge={<span data-testid="gauge-slot">gauge</span>}
      />,
    );
    expect(screen.getByTestId('gauge-slot')).toBeTruthy();
    expect(
      container.querySelector('[data-testid="cup-match-production-foldable"]'),
    ).toBeNull();
    expect(screen.queryByRole('button')).toBeNull();
  });

  it('keeps per-round detail collapsed by default and toggles aria-expanded on click', () => {
    renderWithI18n(
      <CupMatchProductionFoldableSection
        stage={multiRoundCupTree}
        gauge={<span data-testid="gauge-slot">gauge</span>}
      />,
    );
    const header = screen.getByRole('button', {
      name: /détail par tour des matchs créés/i,
    });
    expect(header.getAttribute('aria-expanded')).toBe('false');
    const panel = screen.getByTestId('cup-match-production-round-panel');
    expect(panel.hasAttribute('hidden')).toBe(true);
    expect(screen.getByTestId('gauge-slot')).toBeTruthy();

    fireEvent.click(header);
    expect(header.getAttribute('aria-expanded')).toBe('true');
    expect(screen.getByTestId('cup-match-production-round-panel')).toBeTruthy();
    expect(screen.getByText('Huitièmes')).toBeTruthy();
    expect(screen.getByText('2 / 4 matchs créés')).toBeTruthy();

    fireEvent.click(header);
    expect(header.getAttribute('aria-expanded')).toBe('false');
    expect(
      screen
        .getByTestId('cup-match-production-round-panel')
        .hasAttribute('hidden'),
    ).toBe(true);
  });

  it('toggles aria-expanded with keyboard Enter and Space', async () => {
    const user = userEvent.setup();
    renderWithI18n(
      <CupMatchProductionFoldableSection
        stage={multiRoundCupTree}
        gauge={<span>gauge</span>}
      />,
    );
    const header = screen.getByRole('button', {
      name: /détail par tour des matchs créés/i,
    });
    header.focus();
    await user.keyboard('{Enter}');
    expect(header.getAttribute('aria-expanded')).toBe('true');
    await user.keyboard(' ');
    expect(header.getAttribute('aria-expanded')).toBe('false');
  });
});
