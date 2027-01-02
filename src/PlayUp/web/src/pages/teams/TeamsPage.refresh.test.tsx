import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';

import { fetchStructureView, renameCompetitionEntry } from '../../api';
import { queryKeys } from '../../queryKeys';
import { structureReadiness } from '../../test/structureTestFixtures';
import type { StructureView } from '../../types';
import { TeamsPage } from './TeamsPage';

vi.mock('../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../api')>();
  return {
    ...actual,
    fetchStructureView: vi.fn(),
    renameCompetitionEntry: vi.fn(),
    updateEntryPresentation: vi.fn(),
  };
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
        shortName: 'ALP',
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

describe('TeamsPage reads after a team change', () => {
  it('marks stage and match reads stale', async () => {
    const user = userEvent.setup();
    vi.mocked(fetchStructureView).mockResolvedValue(view);
    vi.mocked(renameCompetitionEntry).mockResolvedValue(view);
    const client = new QueryClient();
    const keys = [
      queryKeys.stages.detail('stage'),
      queryKeys.stages.schematic('stage'),
      queryKeys.matches.byStage('stage'),
      queryKeys.competitions.matchHub(competitionId),
      queryKeys.competitions.consultation(competitionId),
    ];
    keys.forEach((queryKey) => client.setQueryData(queryKey, {}));
    render(
      <QueryClientProvider client={client}>
        <MemoryRouter
          initialEntries={[`/competitions/${competitionId}/teams/${entryId}`]}
        >
          <Routes>
            <Route
              path="/competitions/:competitionId/teams/:entryId"
              element={<TeamsPage />}
            />
          </Routes>
        </MemoryRouter>
      </QueryClientProvider>,
    );

    await user.click(
      await screen.findByRole('button', { name: 'Modifier l’identité' }),
    );
    const dialog = await screen.findByRole('dialog');
    const name = within(dialog).getByDisplayValue('Alpha');
    await user.clear(name);
    await user.type(name, 'Beta');
    await user.click(
      within(dialog).getByRole('button', { name: 'Enregistrer' }),
    );

    await waitFor(() => expect(renameCompetitionEntry).toHaveBeenCalled());
    await waitFor(() =>
      keys.forEach((queryKey) =>
        expect([
          queryKey,
          client.getQueryState(queryKey)?.isInvalidated,
        ]).toEqual([queryKey, true]),
      ),
    );
  });
});
