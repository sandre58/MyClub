import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';

import { ApiError, fetchStageOverview } from '../../../api';
import { structureReadiness } from '../../../test/structureTestFixtures';
import type { StructureStageHubSummary, StructureView } from '../../../types';
import { StructurePhaseFiche } from './StructurePhaseFiche';

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  return {
    ...actual,
    fetchStageOverview: vi.fn(),
    fetchStageSchematic: vi.fn().mockReturnValue(new Promise(() => undefined)),
  };
});

const competitionId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';

const stage: StructureStageHubSummary = {
  stageId: 'cccccccc-cccc-cccc-cccc-cccccccccccc',
  name: 'Groupes',
  status: 'Draft',
  teamCount: 4,
  matchCount: 0,
  numberOfPeriods: 2,
  durationPerPeriod: 45,
  hasExtraTime: false,
  hasPenaltyShootout: false,
  hasDrawRules: true,
  hasQualificationRules: false,
  qualificationPathCount: 0,
  hasProgressionRules: false,
  progressionPathCount: 0,
  hasTieFormat: false,
  formatKind: 'Groups',
};

const view: StructureView = {
  competitionId,
  name: 'Coupe',
  status: 'Draft',
  participants: { activeCount: 4, occupyingCount: 4, entries: [] },
  format: {
    kind: 'Groups',
    primaryStageId: stage.stageId,
    primaryStageName: stage.name,
    primaryStageStatus: 'Draft',
  },
  regulation: {
    version: 'regulation-v1',
    minimumTeams: 2,
    maximumTeams: 64,
    durationPerPeriod: 45,
    numberOfPeriods: 2,
    winPoints: 3,
    drawPoints: 1,
    lossPoints: 0,
  },
  structure: {
    groupCount: 2,
    roundCount: 0,
    matchdayCount: 0,
    slotCount: 0,
    hasDrawRules: true,
    numberOfPots: null,
    matchGenerationFormat: 'SingleRoundRobin',
  },
  stages: [stage],
  readiness: structureReadiness(),
  actions: [],
};

describe('StructurePhaseFiche draw overview failure', () => {
  it('says the read failed and reads again on retry', async () => {
    vi.mocked(fetchStageOverview).mockRejectedValue(new ApiError(503, 'down'));
    const client = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });
    render(
      <QueryClientProvider client={client}>
        <MemoryRouter>
          <StructurePhaseFiche data={view} stage={stage} />
        </MemoryRouter>
      </QueryClientProvider>,
    );

    await userEvent.click(
      await screen.findByRole('button', { name: 'Réessayer' }),
    );

    expect(fetchStageOverview).toHaveBeenCalledTimes(2);
  });
});
