import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';

import { fetchStructureView } from '../../api';
import { structureReadiness } from '../../test/structureTestFixtures';
import type { StructureView } from '../../types';
import { TeamsPage } from './TeamsPage';

vi.mock('../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../api')>();
  return { ...actual, fetchStructureView: vi.fn() };
});

const competitionId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';
const entryId = 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb';

const view: StructureView = {
  competitionId,
  name: 'Spring Cup',
  status: 'Draft',
  participants: {
    activeCount: 1,
    occupyingCount: 1,
    entries: [
      {
        entryId,
        displayName: 'Alpha',
        status: 'Active',
        declaredMembers: [
          {
            memberId: '11111111-1111-1111-1111-111111111111',
            displayName: 'Dupont',
            role: 'Player',
          },
        ],
      },
    ],
  },
  format: {
    kind: null,
    primaryStageId: null,
    primaryStageName: null,
    primaryStageStatus: null,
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
    groupCount: 0,
    roundCount: 0,
    matchdayCount: 0,
    slotCount: 0,
    hasDrawRules: false,
    numberOfPots: null,
    matchGenerationFormat: 'SingleRoundRobin',
  },
  actions: ['AddEntry', 'RenameEntry', 'DeleteEntry'],
  readiness: structureReadiness(),
  stages: [],
};

describe('TeamsPage Escape', () => {
  it('cancels the rename and keeps the team open', async () => {
    const user = userEvent.setup();
    vi.mocked(fetchStructureView).mockResolvedValue(view);
    render(
      <QueryClientProvider client={new QueryClient()}>
        <MemoryRouter
          initialEntries={[`/competitions/${competitionId}/teams/${entryId}`]}
        >
          <Routes>
            <Route
              path="/competitions/:competitionId/teams/:entryId"
              element={<TeamsPage />}
            />
            <Route
              path="/competitions/:competitionId/teams"
              element={<p>Team list only</p>}
            />
          </Routes>
        </MemoryRouter>
      </QueryClientProvider>,
    );

    await user.click(
      await screen.findByRole('button', { name: 'Modifier Dupont' }),
    );
    await user.keyboard('{Escape}');

    expect(
      screen.getByRole('button', { name: 'Modifier Dupont' }),
    ).toBeInTheDocument();
    expect(screen.queryByText('Team list only')).not.toBeInTheDocument();
  });
});
