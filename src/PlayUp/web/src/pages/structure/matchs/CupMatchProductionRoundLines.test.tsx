import { screen, within } from '@testing-library/react';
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

  it('renders round name on the left and neutral match count message without pool tone on the right', () => {
    renderWithI18n(<CupMatchProductionRoundLines stage={multiRoundCupTree} />);
    expect(screen.getByRole('list')).toBeTruthy();

    const huitiemesStatus = screen.getByLabelText(
      'Tour Huitièmes — matchs créés',
    );
    const huitiemesLine = huitiemesStatus.closest(
      '.structure-phase-match-tile__cup-round-line',
    ) as HTMLElement;
    expect(huitiemesLine).toBeTruthy();
    const huitiemesName = within(huitiemesLine).getByText('Huitièmes');
    expect(
      huitiemesName.classList.contains('ds-ratio-message-gauge__ratio-caption'),
    ).toBe(true);
    expect(within(huitiemesLine).getByText('2 / 4 matchs créés')).toBeTruthy();
    const huitiemesMessage = within(huitiemesLine)
      .getByText('2 / 4 matchs créés')
      .closest('.structure-phase-match-tile__cup-round-line-message');
    expect(huitiemesMessage?.getAttribute('data-kind')).toBe('info');
    expect(huitiemesMessage?.getAttribute('data-pool-tone')).toBeNull();
    const huitiemesMessageText = huitiemesMessage?.querySelector(
      '.ds-ratio-message-gauge__message-text',
    ) as HTMLElement;
    expect(huitiemesMessageText).toBeTruthy();
    expect(getComputedStyle(huitiemesMessageText).fontWeight).not.toBe('600');
    expect(getComputedStyle(huitiemesMessageText).fontWeight).not.toBe('700');

    const quartsStatus = screen.getByLabelText('Tour Quarts — matchs créés');
    const quartsLine = quartsStatus.closest(
      '.structure-phase-match-tile__cup-round-line',
    ) as HTMLElement;
    const quartsName = quartsLine.querySelector(
      '.structure-phase-match-tile__cup-round-name',
    );
    expect(quartsName?.textContent).toBe('Quarts');
    expect(
      quartsName?.classList.contains('ds-ratio-message-gauge__ratio-caption'),
    ).toBe(true);
    expect(quartsLine.textContent).toContain('0 / 2 matchs créés');
    const quartsMessage = quartsLine.querySelector(
      '.structure-phase-match-tile__cup-round-line-message',
    );
    expect(quartsMessage?.getAttribute('data-kind')).toBe('info');
    expect(quartsMessage?.getAttribute('data-pool-tone')).toBeNull();
    const quartsMessageText = quartsMessage?.querySelector(
      '.ds-ratio-message-gauge__message-text',
    ) as HTMLElement;
    expect(quartsMessageText).toBeTruthy();
    expect(getComputedStyle(quartsMessageText).fontWeight).not.toBe('600');
    expect(getComputedStyle(quartsMessageText).fontWeight).not.toBe('700');
  });
});
