import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, render, screen, waitFor } from '@testing-library/react';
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

const changed: MatchDetail = {
  ...finished,
  result: { ...finished.result!, homeGoals: 4 },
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
  return queryClient;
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
    vi.mocked(fetchMatchDetail).mockReset().mockResolvedValue(finished);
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
      expectedResult: {
        type: 'Played',
        homeGoals: 3,
        awayGoals: 1,
        extraTimePlayed: false,
        shootout: null,
        homeEntryId: 'home',
        awayEntryId: 'away',
      },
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

  it('keeps the opening result as the basis when the match is read again', async () => {
    const queryClient = renderPage();
    const user = userEvent.setup();
    await user.click(
      await screen.findByRole('button', { name: 'Corriger le résultat' }),
    );
    vi.mocked(fetchMatchDetail).mockResolvedValue(changed);
    await act(() => queryClient.invalidateQueries({ queryKey: ['matches'] }));
    expect(fetchMatchDetail).toHaveBeenCalledTimes(2);

    await user.click(
      screen.getByRole('button', { name: 'Enregistrer la correction' }),
    );

    expect(correctMatchResult).toHaveBeenCalledWith(
      matchId,
      expect.objectContaining({
        homeGoals: 3,
        expectedResult: expect.objectContaining({ homeGoals: 3 }),
      }),
    );
  });

  it('closes the form and reads the match again when the result changed', async () => {
    vi.mocked(correctMatchResult).mockRejectedValue(
      new ApiError(
        409,
        'Conflict',
        'changed',
        'Application.MatchResultChanged',
      ),
    );
    renderPage();
    await screen.findByRole('button', { name: 'Corriger le résultat' });
    vi.mocked(fetchMatchDetail).mockResolvedValue(changed);

    await correctTo('1', '3');

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Le résultat a changé sur un autre écran.',
    );
    expect(
      screen.queryByRole('button', { name: 'Enregistrer la correction' }),
    ).not.toBeInTheDocument();
    expect(correctMatchResult).toHaveBeenCalledTimes(1);

    const user = userEvent.setup();
    await user.click(
      screen.getByRole('button', { name: 'Corriger le résultat' }),
    );
    expect(screen.getByLabelText('Alpha — résultat')).toHaveValue(4);
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });
});
