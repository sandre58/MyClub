import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import {
  ApiError,
  correctMatchResult,
  fetchMatchDetail,
  fetchStageOverview,
  fetchStructureView,
} from '../../api';
import type { MatchDetail } from '../../types';
import { MatchPage } from './MatchPage';

vi.mock('../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../api')>();
  return {
    ...actual,
    correctMatchResult: vi.fn(),
    fetchMatchDetail: vi.fn(),
    fetchStageOverview: vi.fn(),
    fetchStructureView: vi.fn(),
  };
});

const matchId = '11111111-1111-1111-1111-111111111111';

const finished: MatchDetail = {
  matchId,
  competitionId: '33333333-3333-3333-3333-333333333333',
  stageId: '22222222-2222-2222-2222-222222222222',
  status: 'Finished',
  home: { entryId: 'home', displayName: 'Alpha' },
  away: { entryId: 'away', displayName: 'Beta' },
  result: {
    type: 'Played',
    homeGoals: 3,
    awayGoals: 1,
    extraTimePlayed: false,
    shootout: null,
  },
  fixtureId: null,
  legIndex: null,
  canCorrectResult: true,
};

function renderPage() {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: { retry: false },
      mutations: { retry: false },
    },
  });
  render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter initialEntries={[`/matches/${matchId}`]}>
        <Routes>
          <Route path="/matches/:matchId" element={<MatchPage />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

async function correctTo(home: string, away: string) {
  const user = userEvent.setup();
  await user.click(
    await screen.findByRole('button', { name: 'Corriger le résultat' }),
  );
  await user.clear(screen.getByLabelText('Alpha — résultat'));
  await user.type(screen.getByLabelText('Alpha — résultat'), home);
  await user.clear(screen.getByLabelText('Beta — résultat'));
  await user.type(screen.getByLabelText('Beta — résultat'), away);
  await user.click(
    screen.getByRole('button', { name: 'Enregistrer la correction' }),
  );
}

describe('MatchPage result correction', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(fetchMatchDetail).mockResolvedValue(finished);
    vi.mocked(fetchStageOverview).mockReturnValue(new Promise(() => undefined));
    vi.mocked(fetchStructureView).mockReturnValue(new Promise(() => undefined));
    vi.mocked(correctMatchResult).mockResolvedValue(undefined);
  });

  it('sends the corrected score and closes the form', async () => {
    renderPage();

    await correctTo('1', '3');

    expect(correctMatchResult).toHaveBeenCalledWith(matchId, {
      type: 'Played',
      homeGoals: 1,
      awayGoals: 3,
      extraTimePlayed: false,
    });
    await waitFor(() =>
      expect(
        screen.queryByRole('button', { name: 'Enregistrer la correction' }),
      ).not.toBeInTheDocument(),
    );
  });

  it('shows a refusal and keeps the typed score', async () => {
    vi.mocked(correctMatchResult).mockRejectedValue(
      new ApiError(
        409,
        'Conflict',
        'closed',
        'Application.StageExploitationClosed',
      ),
    );
    renderPage();

    await correctTo('1', '3');

    expect(await screen.findByRole('alert')).toHaveTextContent('(409)');
    expect(screen.getByLabelText('Alpha — résultat')).toHaveValue(1);
  });

  it('offers no correction when the Host does not allow it', async () => {
    vi.mocked(fetchMatchDetail).mockResolvedValue({
      ...finished,
      canCorrectResult: false,
    });
    renderPage();

    await screen.findByText('Résultat officiel');
    expect(
      screen.queryByRole('button', { name: 'Corriger le résultat' }),
    ).not.toBeInTheDocument();
  });
});
