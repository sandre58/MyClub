import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';

import type { StructureStageHubSummary } from '../../../types';
import { StructureSwissGenerateNextRoundBlock } from './StructureSwissGenerateNextRoundBlock';

const baseStage = {
  stageId: 'stage-1',
  name: 'Swiss',
  status: 'Running',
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
  formatKind: 'Swiss',
  swissGenerateNextRound: {
    ready: true,
    blockerCodes: [],
    nextRoundIndex: 1,
    generatedRoundCount: 0,
    plannedRoundCount: 3,
  },
} as StructureStageHubSummary;

describe('StructureSwissGenerateNextRoundBlock', () => {
  it('shows generate button when server reports ready', async () => {
    const onOpenPreview = vi.fn();
    const user = userEvent.setup();
    render(
      <StructureSwissGenerateNextRoundBlock
        stage={baseStage}
        onOpenPreview={onOpenPreview}
      />,
    );

    expect(screen.queryByText(/tours générés|rounds generated/)).toBeNull();
    expect(
      document.querySelector(
        '.structure-operational-strip__materialize-action-wrap',
      ),
    ).toBeInTheDocument();
    const button = screen.getByRole('button', {
      name: /Générer le tour 1 \/ 3|Generate round 1 \/ 3/i,
    });
    await user.click(button);
    expect(onOpenPreview).toHaveBeenCalled();
  });

  it('shows disabled generate button and blocker copy when not ready', () => {
    const { container } = render(
      <StructureSwissGenerateNextRoundBlock
        stage={{
          ...baseStage,
          swissGenerateNextRound: {
            ready: false,
            blockerCodes: ['SwissPhaseRosterIncomplete'],
            nextRoundIndex: 2,
            generatedRoundCount: 1,
            plannedRoundCount: 3,
          },
        }}
        onOpenPreview={vi.fn()}
      />,
    );

    expect(
      screen.getByText(
        /Composition de phase incomplète|Phase roster incomplete/i,
      ),
    ).toBeInTheDocument();
    const button = screen.getByRole('button', {
      name: /Générer le tour 2 \/ 3|Generate round 2 \/ 3/i,
    });
    expect(button).toBeDisabled();
    const describedBy = button.getAttribute('aria-describedby');
    expect(describedBy).toBeTruthy();
    expect(container.querySelector(`#${CSS.escape(describedBy!)}`)).toHaveClass(
      'structure-operational-strip__message-stack',
    );
  });

  it('omits awaiting-results copy when legend is on the gauge', () => {
    render(
      <StructureSwissGenerateNextRoundBlock
        stage={{
          ...baseStage,
          swissGenerateNextRound: {
            ready: false,
            blockerCodes: ['SwissAwaitingRoundResults'],
            nextRoundIndex: 2,
            generatedRoundCount: 1,
            plannedRoundCount: 3,
          },
        }}
        onOpenPreview={vi.fn()}
        omitBlockerCodes={['SwissAwaitingRoundResults']}
        disabledButtonDescribedBy="gauge-legend-id"
      />,
    );

    expect(
      screen.queryByText(/résultats du tour en cours|current Swiss round/i),
    ).not.toBeInTheDocument();
    const button = screen.getByRole('button', {
      name: /Générer le tour 2 \/ 3|Generate round 2 \/ 3/i,
    });
    expect(button).toHaveAttribute('aria-describedby', 'gauge-legend-id');
  });

  it('omits generate button when all planned rounds are generated', () => {
    render(
      <StructureSwissGenerateNextRoundBlock
        stage={{
          ...baseStage,
          swissGenerateNextRound: {
            ready: false,
            blockerCodes: ['SwissRoundsComplete'],
            nextRoundIndex: 4,
            generatedRoundCount: 3,
            plannedRoundCount: 3,
          },
        }}
        onOpenPreview={vi.fn()}
      />,
    );

    expect(screen.queryByRole('button')).toBeNull();
    expect(
      screen.getByText(/tours planifiés|planned Swiss rounds/i),
    ).toBeInTheDocument();
  });
});
