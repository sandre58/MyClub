import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';

import { ApiError, fetchCompetitionDetail, fetchNeedsAttention } from '../api';
import { ShellHeader } from './ShellHeader';

vi.mock('../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api')>();
  return {
    ...actual,
    fetchCompetitionDetail: vi.fn(),
    fetchNeedsAttention: vi.fn(),
  };
});

const competitionId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';

describe('ShellHeader attention failure', () => {
  it('reports the failure and stays usable', async () => {
    vi.mocked(fetchCompetitionDetail).mockResolvedValue({
      id: competitionId,
      name: 'Coupe',
      status: 'Draft',
      entries: [],
      stages: [],
    });
    vi.mocked(fetchNeedsAttention).mockRejectedValue(new ApiError(503, 'down'));
    render(
      <QueryClientProvider
        client={
          new QueryClient({ defaultOptions: { queries: { retry: false } } })
        }
      >
        <MemoryRouter initialEntries={[`/competitions/${competitionId}`]}>
          <Routes>
            <Route
              path="/competitions/:competitionId"
              element={<ShellHeader />}
            />
          </Routes>
        </MemoryRouter>
      </QueryClientProvider>,
    );

    expect(
      await screen.findByRole('button', {
        name: 'Impossible de charger les éléments à traiter.',
      }),
    ).toBeEnabled();
  });
});
