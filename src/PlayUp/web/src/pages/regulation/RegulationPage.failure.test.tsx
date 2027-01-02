import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';

import { ApiError, fetchStructureView } from '../../api';
import { structureReadiness } from '../../test/structureTestFixtures';
import type { StructureView } from '../../types';
import { RegulationPage } from './RegulationPage';

vi.mock('../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../api')>();
  return { ...actual, fetchStructureView: vi.fn() };
});

const competitionId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';

const view: StructureView = {
  competitionId,
  name: 'Coupe',
  status: 'Draft',
  participants: { activeCount: 0, occupyingCount: 0, entries: [] },
  format: {
    kind: null,
    primaryStageId: null,
    primaryStageName: null,
    primaryStageStatus: null,
  },
  regulation: {
    version: 'regulation-v1',
    minimumTeams: 8,
    maximumTeams: 32,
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
  stages: [],
  readiness: structureReadiness(),
  actions: ['ReplaceRegulation'],
};

async function openEditor() {
  vi.mocked(fetchStructureView).mockResolvedValue(view);
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter
        initialEntries={[`/competitions/${competitionId}/regulation`]}
      >
        <Routes>
          <Route
            path="/competitions/:competitionId/regulation"
            element={<RegulationPage />}
          />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  );
  await userEvent.click(
    await screen.findByRole('button', { name: 'Modifier le règlement' }),
  );
  return { client, dialog: await screen.findByRole('dialog') };
}

describe('RegulationPage edge cases', () => {
  it('does not move the minimum while the maximum is typed', async () => {
    const user = userEvent.setup();
    const { dialog } = await openEditor();
    const minimum = within(dialog).getByLabelText(/Minimum d’équipes/);
    const maximum = within(dialog).getByLabelText(/Maximum d’équipes/);
    const save = within(dialog).getByRole('button', { name: 'Enregistrer' });

    await user.clear(maximum);
    await user.type(maximum, '1');

    expect(minimum).toHaveValue('8');
    expect(
      within(dialog).getByText(/maximum doit être au moins égal/i),
    ).toBeInTheDocument();
    expect(save).toBeDisabled();

    await user.type(maximum, '6');

    expect(minimum).toHaveValue('8');
    expect(maximum).toHaveValue('16');
    expect(save).toBeEnabled();
  });

  it('keeps the editor open when a background refetch fails', async () => {
    const { client } = await openEditor();
    vi.mocked(fetchStructureView).mockRejectedValue(new ApiError(503, 'down'));

    await act(async () => {
      await client.refetchQueries();
      // Query notifications are delivered on the next macrotask.
      await new Promise((resolve) => setTimeout(resolve, 20));
    });

    expect(screen.getByRole('dialog')).toBeInTheDocument();
  });
});
