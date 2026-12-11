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

  it('shows server blocker copy when not ready', () => {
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
      />,
    );

    expect(
      screen.getByText(/résultats du tour en cours|current Swiss round/i),
    ).toBeInTheDocument();
    expect(screen.queryByRole('button')).toBeNull();
  });
});
