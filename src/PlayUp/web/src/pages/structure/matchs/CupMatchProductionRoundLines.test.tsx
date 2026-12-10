import { fireEvent, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';

import type { StructureStageHubSummary } from '../../../types';
import { renderWithI18n } from '../../../test/renderWithI18n';
import { CupMatchProductionRoundLines } from './CupMatchProductionRoundLines';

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

describe('CupMatchProductionRoundLines', () => {
  it('renders nothing when the cup tree has a single round', () => {
    const { container } = renderWithI18n(
      <CupMatchProductionRoundLines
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
      />,
    );
    expect(container.firstChild).toBeNull();
  });

  it('keeps per-round detail collapsed by default and expands on summary activation', () => {
    renderWithI18n(<CupMatchProductionRoundLines stage={multiRoundCupTree} />);
    const details = screen.getByTestId(
      'cup-match-production-round-details',
    ) as HTMLDetailsElement;
    expect(details.open).toBe(false);
    fireEvent.click(screen.getByText('Détail par tour'));
    expect(details.open).toBe(true);
    expect(screen.getByText('Huitièmes')).toBeTruthy();
    expect(screen.getByText('Quarts')).toBeTruthy();
  });

  it('renders one gauge row per cup round when multiple rounds exist', () => {
    renderWithI18n(<CupMatchProductionRoundLines stage={multiRoundCupTree} />);
    fireEvent.click(screen.getByText('Détail par tour'));
    expect(screen.getByRole('list')).toBeTruthy();
    expect(screen.getByText('Huitièmes')).toBeTruthy();
    expect(screen.getByText('Quarts')).toBeTruthy();
  });
});
