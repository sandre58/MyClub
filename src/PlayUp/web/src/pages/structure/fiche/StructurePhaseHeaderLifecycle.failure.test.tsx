import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';

import { ApiError, prepareStage, startStage } from '../../../api';
import type { StructureStageHubSummary } from '../../../types';
import { StructurePhaseHeaderLifecycle } from './StructurePhaseHeaderLifecycle';

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  return { ...actual, prepareStage: vi.fn(), startStage: vi.fn() };
});

const stage: StructureStageHubSummary = {
  stageId: 'cccccccc-cccc-cccc-cccc-cccccccccccc',
  name: 'League',
  status: 'Draft',
  teamCount: 4,
  matchCount: 6,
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
  formatKind: 'Championship',
};

function renderHeader(value: StructureStageHubSummary) {
  const client = new QueryClient();
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter>
        <StructurePhaseHeaderLifecycle
          competitionId="aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"
          stage={value}
        />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

describe('StructurePhaseHeaderLifecycle refused actions', () => {
  it('shows why preparing was refused', async () => {
    vi.mocked(prepareStage).mockRejectedValue(new ApiError(409, 'refused'));
    renderHeader({
      ...stage,
      lifecycle: { transition: { code: 'PrepareStage', enabled: true } },
    });

    await userEvent.click(
      screen.getByRole('button', { name: /marquer comme prête/i }),
    );

    expect(await screen.findByRole('alert')).toBeInTheDocument();
  });

  it('shows why starting was refused', async () => {
    vi.mocked(startStage).mockRejectedValue(new ApiError(409, 'refused'));
    renderHeader({
      ...stage,
      status: 'Ready',
      lifecycle: { transition: { code: 'StartStage', enabled: true } },
    });

    await userEvent.click(
      screen.getByRole('button', { name: /démarrer la phase/i }),
    );

    expect(await screen.findByRole('alert')).toBeInTheDocument();
  });
});
