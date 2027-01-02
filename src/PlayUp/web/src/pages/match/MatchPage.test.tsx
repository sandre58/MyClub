import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import {
  ApiError,
  fetchMatchDetail,
  fetchStructureView,
  fetchStageOverview,
  finishMatch,
  setRunningScore,
  startMatch,
} from '../../api';
import type { MatchDetail, StructureView, StageOverview } from '../../types';
import { queryKeys } from '../../queryKeys';
import { structureReadiness } from '../../test/structureTestFixtures';
import { matchMutationQueryKeys } from './matchInvalidation';
import { MatchPage } from './MatchPage';

vi.mock('../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../api')>();
  return {
    ...actual,
    fetchMatchDetail: vi.fn(),
    fetchStageOverview: vi.fn(),
    fetchStructureView: vi.fn(),
    startMatch: vi.fn(),
    finishMatch: vi.fn(),
    setRunningScore: vi.fn(),
  };
});

const matchId = '11111111-1111-1111-1111-111111111111';
const stageId = '22222222-2222-2222-2222-222222222222';
const competitionId = '33333333-3333-3333-3333-333333333333';
const fixtureId = '44444444-4444-4444-4444-444444444444';

function baseMatch(overrides: Partial<MatchDetail> = {}): MatchDetail {
  return {
    matchId,
    competitionId,
    stageId,
    status: 'Scheduled',
    home: { entryId: 'home', displayName: 'Alpha' },
    away: { entryId: 'away', displayName: 'Beta' },
    result: null,
    fixtureId,
    legIndex: 1,
    ...overrides,
  };
}

const stageOverview: StageOverview = {
  id: stageId,
  competitionId,
  name: 'Journée 1',
  status: 'Draft',
  rounds: [],
  slots: [],
  draws: [],
};

const emptyStructure: StructureView = {
  competitionId,
  name: 'Spring Cup',
  status: 'Ready',
  participants: {
    activeCount: 2,
    occupyingCount: 2,
    entries: [
      {
        entryId: 'home',
        displayName: 'Alpha',
        status: 'Active',
        declaredMembers: [],
      },
      {
        entryId: 'away',
        displayName: 'Beta',
        status: 'Active',
        declaredMembers: [],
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
  actions: [],
  readiness: structureReadiness(),
  stages: [],
};

function renderMatchPage() {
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

  return { queryClient };
}

describe('MatchPage', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(fetchStageOverview).mockResolvedValue(stageOverview);
    vi.mocked(fetchStructureView).mockResolvedValue(emptyStructure);
    vi.mocked(startMatch).mockResolvedValue(undefined);
    vi.mocked(finishMatch).mockResolvedValue(undefined);
    vi.mocked(setRunningScore).mockResolvedValue(undefined);
  });

  it('Scheduled: Start and after-the-fact Finish, empty scoreboard, no GUIDs', async () => {
    vi.mocked(fetchMatchDetail).mockResolvedValue(
      baseMatch({ status: 'Scheduled' }),
    );

    renderMatchPage();

    expect(
      await screen.findByRole('heading', { name: 'Alpha vs Beta' }),
    ).toBeInTheDocument();
    expect(screen.getByText('Planifié')).toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: 'Démarrer le match' }),
    ).toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: 'Terminer le match' }),
    ).toBeInTheDocument();
    expect(screen.queryByText(matchId)).not.toBeInTheDocument();
    expect(screen.queryByText(stageId)).not.toBeInTheDocument();
    expect(screen.queryByText(fixtureId)).not.toBeInTheDocument();
    expect(
      screen.queryByRole('button', { name: 'Appliquer la progression' }),
    ).not.toBeInTheDocument();
  });

  it('shows an unknown side as À déterminer and disables start and score', async () => {
    vi.mocked(fetchMatchDetail).mockResolvedValue(
      baseMatch({
        home: {
          entryId: null,
          displayName: null,
          sourceSlotKey: 'SF-A',
        },
      }),
    );

    renderMatchPage();

    expect(
      await screen.findByRole('heading', {
        name: /À déterminer \(SF-A\) vs Beta/,
      }),
    ).toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: 'Démarrer le match' }),
    ).toBeDisabled();
    expect(
      screen.queryByRole('button', { name: 'Terminer le match' }),
    ).not.toBeInTheDocument();
    expect(
      screen.getByText(
        /Démarrer et saisir le score restent indisponibles tant qu’un côté n’est pas connu/,
      ),
    ).toBeInTheDocument();
    expect(startMatch).not.toHaveBeenCalled();
  });

  it('Start button triggers startMatch mutation', async () => {
    const user = userEvent.setup();
    vi.mocked(fetchMatchDetail).mockResolvedValue(
      baseMatch({ status: 'Scheduled' }),
    );

    renderMatchPage();

    await user.click(
      await screen.findByRole('button', { name: 'Démarrer le match' }),
    );

    await waitFor(() => {
      expect(startMatch).toHaveBeenCalledWith(matchId);
    });
  });

  it('Finish from Scheduled does not Start', async () => {
    const user = userEvent.setup();
    vi.mocked(fetchMatchDetail).mockResolvedValue(
      baseMatch({ status: 'Scheduled' }),
    );

    renderMatchPage();

    await screen.findByRole('button', { name: 'Terminer le match' });

    const homeGoals = screen.getByLabelText(/Alpha — résultat/i);
    const awayGoals = screen.getByLabelText(/Beta — résultat/i);
    await user.clear(homeGoals);
    await user.type(homeGoals, '2');
    await user.clear(awayGoals);
    await user.type(awayGoals, '1');
    await user.click(screen.getByRole('button', { name: 'Terminer le match' }));

    await waitFor(() => {
      expect(finishMatch).toHaveBeenCalledWith(matchId, {
        type: 'Played',
        homeGoals: 2,
        awayGoals: 1,
        extraTimePlayed: false,
      });
    });
    expect(startMatch).not.toHaveBeenCalled();
  });

  it('finishing a match invalidates every view that shows that match', async () => {
    const user = userEvent.setup();
    vi.mocked(fetchMatchDetail).mockResolvedValue(
      baseMatch({ status: 'Scheduled' }),
    );
    const { queryClient } = renderMatchPage();
    const spy = vi.spyOn(queryClient, 'invalidateQueries');

    await screen.findByRole('button', { name: 'Terminer le match' });
    await user.click(screen.getByRole('button', { name: 'Terminer le match' }));

    const expected = matchMutationQueryKeys({
      matchId,
      stageId,
      competitionId,
    }).map((queryKey) => ({
      queryKey,
      refetchType: 'active',
    }));

    await waitFor(() => {
      expect(finishMatch).toHaveBeenCalled();
      expect(spy.mock.calls.map((call) => call[0])).toEqual(expected);
    });

    expect(spy).toHaveBeenCalledWith({
      queryKey: queryKeys.competitions.matchHub(competitionId),
      refetchType: 'active',
    });
    expect(spy).toHaveBeenCalledWith({
      queryKey: queryKeys.competitions.structure(competitionId),
      refetchType: 'active',
    });
    expect(spy).toHaveBeenCalledWith({
      queryKey: queryKeys.competitions.overview(competitionId),
      refetchType: 'active',
    });
    expect(spy).toHaveBeenCalledWith({
      queryKey: queryKeys.competitions.consultation(competitionId),
      refetchType: 'active',
    });
    expect(spy).toHaveBeenCalledWith({
      queryKey: queryKeys.competitions.attention(competitionId),
      refetchType: 'active',
    });
    expect(spy).toHaveBeenCalledWith({
      queryKey: queryKeys.matches.detail(matchId),
      refetchType: 'active',
    });
    expect(spy).toHaveBeenCalledWith({
      queryKey: queryKeys.matches.byStage(stageId),
      refetchType: 'active',
    });
    expect(spy).toHaveBeenCalledWith({
      queryKey: ['stages'],
      refetchType: 'active',
    });
  });

  it('Live: refuses an empty running score field', async () => {
    const user = userEvent.setup();
    vi.mocked(fetchMatchDetail).mockResolvedValue(
      baseMatch({
        status: 'Live',
        hasObservedLive: true,
        runningScore: { homeGoals: 1, awayGoals: 0 },
      }),
    );

    renderMatchPage();

    await screen.findByText('En direct');

    const runningHome = screen.getByLabelText(/Alpha — compteur/i);
    await user.clear(runningHome);
    expect(runningHome).toHaveValue(null);
    await user.click(
      screen.getByRole('button', { name: 'Mettre à jour le compteur' }),
    );

    expect(
      await screen.findByText(
        /Les buts doivent être des entiers positifs ou nuls/i,
      ),
    ).toBeInTheDocument();
    expect(setRunningScore).not.toHaveBeenCalled();
  });

  it('Live: running score update and Finish prefills from the counter', async () => {
    const user = userEvent.setup();
    vi.mocked(fetchMatchDetail).mockResolvedValue(
      baseMatch({
        status: 'Live',
        hasObservedLive: true,
        runningScore: { homeGoals: 3, awayGoals: 1 },
      }),
    );

    renderMatchPage();

    expect(await screen.findByText('En direct')).toBeInTheDocument();
    expect(
      screen.queryByRole('button', { name: 'Démarrer le match' }),
    ).not.toBeInTheDocument();

    const runningHome = screen.getByLabelText(/Alpha — compteur/i);
    const runningAway = screen.getByLabelText(/Beta — compteur/i);
    await user.clear(runningHome);
    await user.type(runningHome, '4');
    await user.clear(runningAway);
    await user.type(runningAway, '1');
    await user.click(
      screen.getByRole('button', { name: 'Mettre à jour le compteur' }),
    );

    await waitFor(() => {
      expect(setRunningScore).toHaveBeenCalledWith(
        matchId,
        { homeGoals: 4, awayGoals: 1 },
        { homeGoals: 3, awayGoals: 1 },
      );
    });

    expect(screen.getByLabelText(/Alpha — résultat/i)).toHaveValue(3);
    expect(screen.getByLabelText(/Beta — résultat/i)).toHaveValue(1);

    await user.click(screen.getByRole('button', { name: 'Terminer le match' }));

    await waitFor(() => {
      expect(finishMatch).toHaveBeenCalledWith(matchId, {
        type: 'Played',
        homeGoals: 3,
        awayGoals: 1,
        extraTimePlayed: false,
        expectedRunningScore: { homeGoals: 3, awayGoals: 1 },
      });
    });
  });

  it.each([
    ['a score step', 'Mettre à jour le compteur', setRunningScore],
    ['Finish', 'Terminer le match', finishMatch],
  ])(
    'Live: %s refused for an outdated score reloads the match and says why',
    async (_, button, command) => {
      const user = userEvent.setup();
      const live = (homeGoals: number) =>
        baseMatch({
          status: 'Live',
          hasObservedLive: true,
          runningScore: { homeGoals, awayGoals: 0 },
        });
      vi.mocked(fetchMatchDetail)
        .mockResolvedValueOnce(live(0))
        .mockResolvedValue(live(1));
      vi.mocked(command).mockRejectedValue(
        new ApiError(
          409,
          'Conflict',
          undefined,
          'Application.RunningScoreChanged',
        ),
      );

      renderMatchPage();
      await user.click(await screen.findByRole('button', { name: button }));

      expect(
        await screen.findByText(/Le score a changé sur un autre écran/i),
      ).toBeInTheDocument();
      await waitFor(() => {
        expect(screen.getByLabelText(/Alpha — compteur/i)).toHaveValue(1);
      });
      expect(screen.getByLabelText(/Alpha — résultat/i)).toHaveValue(1);
    },
  );

  it('Live: a score step is sent with the score on screen', async () => {
    const user = userEvent.setup();
    vi.mocked(fetchMatchDetail).mockResolvedValue(
      baseMatch({
        status: 'Live',
        hasObservedLive: true,
        runningScore: { homeGoals: 2, awayGoals: 1 },
      }),
    );

    renderMatchPage();
    await user.click(await screen.findByRole('button', { name: 'But Alpha' }));

    await waitFor(() => {
      expect(setRunningScore).toHaveBeenCalledWith(
        matchId,
        { homeGoals: 3, awayGoals: 1 },
        { homeGoals: 2, awayGoals: 1 },
      );
    });
  });

  it('Live: a match finished elsewhere is reloaded on the refused write', async () => {
    const user = userEvent.setup();
    vi.mocked(fetchMatchDetail)
      .mockResolvedValueOnce(
        baseMatch({
          status: 'Live',
          hasObservedLive: true,
          runningScore: { homeGoals: 0, awayGoals: 0 },
        }),
      )
      .mockResolvedValue(
        baseMatch({ status: 'Finished', hasObservedLive: true }),
      );
    vi.mocked(finishMatch).mockRejectedValue(
      new ApiError(409, 'Conflict', undefined, 'Match.ResultAlreadyRecorded'),
    );

    renderMatchPage();
    await user.click(
      await screen.findByRole('button', { name: 'Terminer le match' }),
    );

    await waitFor(() => {
      expect(
        screen.queryByRole('button', { name: 'Terminer le match' }),
      ).not.toBeInTheDocument();
    });
  });

  it('successful Start refetches and shows Live', async () => {
    const user = userEvent.setup();
    const fetchMatch = vi.mocked(fetchMatchDetail);
    fetchMatch.mockImplementation(async () =>
      baseMatch({ status: 'Scheduled' }),
    );

    renderMatchPage();
    await screen.findByRole('button', { name: 'Démarrer le match' });
    const callsBeforeClick = fetchMatch.mock.calls.length;

    fetchMatch.mockImplementation(async () =>
      baseMatch({
        status: 'Live',
        hasObservedLive: true,
        runningScore: { homeGoals: 0, awayGoals: 0 },
      }),
    );

    await user.click(screen.getByRole('button', { name: 'Démarrer le match' }));

    await waitFor(() => {
      expect(startMatch).toHaveBeenCalledWith(matchId);
      expect(screen.getByText('En direct')).toBeInTheDocument();
    });
    expect(fetchMatch.mock.calls.length).toBeGreaterThan(callsBeforeClick);
  });

  it('two-leg confrontation shows leg badge and confrontation panel', async () => {
    vi.mocked(fetchMatchDetail).mockResolvedValue(
      baseMatch({
        confrontation: {
          viewingLegIndex: 2,
          legs: [
            {
              legIndex: 1,
              matchId: 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa',
              score: { homeGoals: 2, awayGoals: 0 },
              resultType: 'Played',
              extraTimePlayed: false,
              shootout: null,
            },
            {
              legIndex: 2,
              matchId,
              score: null,
              resultType: null,
              extraTimePlayed: false,
              shootout: null,
            },
          ],
          aggregate: {
            firstEntryId: 'home',
            secondEntryId: 'away',
            firstEntryDisplayName: 'Alpha',
            secondEntryDisplayName: 'Beta',
            firstEntryGoals: 2,
            secondEntryGoals: 0,
            completedLegCount: 1,
            firstEntryAwayGoals: null,
            secondEntryAwayGoals: null,
            tie: null,
          },
        },
      }),
    );

    renderMatchPage();

    expect(
      await screen.findByRole('heading', { name: 'Confrontation' }),
    ).toBeInTheDocument();
    expect(screen.getByText('Manche 2')).toBeInTheDocument();
    expect(screen.getByText('Aller')).toBeInTheDocument();
    expect(screen.getByText(/Après la manche 1/)).toBeInTheDocument();
    const confrontationPanel = screen
      .getByRole('heading', {
        name: 'Confrontation',
      })
      .closest('section');
    expect(confrontationPanel).toHaveTextContent('2–0');
    expect(confrontationPanel).toHaveTextContent('Alpha');
  });

  it('shows leg badge for leg 2 when confrontation block is absent', async () => {
    vi.mocked(fetchMatchDetail).mockResolvedValue(
      baseMatch({
        legIndex: 2,
        confrontation: null,
        home: { entryId: 'away', displayName: 'Beta' },
        away: { entryId: 'home', displayName: 'Alpha' },
      }),
    );

    renderMatchPage();

    expect(await screen.findByText('Manche 2')).toBeInTheDocument();
    expect(
      screen.queryByRole('heading', { name: 'Confrontation' }),
    ).not.toBeInTheDocument();
  });

  it('does not show confrontation block when absent from the detail', async () => {
    vi.mocked(fetchMatchDetail).mockResolvedValue(
      baseMatch({ confrontation: null }),
    );

    renderMatchPage();

    await screen.findByRole('heading', { name: 'Alpha vs Beta' });
    expect(
      screen.queryByRole('heading', { name: 'Confrontation' }),
    ).not.toBeInTheDocument();
    expect(screen.queryByText('Manche 1')).not.toBeInTheDocument();
  });

  it('Finished: official score, no Cup progression, no GUIDs', async () => {
    vi.mocked(fetchMatchDetail).mockResolvedValue(
      baseMatch({
        status: 'Finished',
        result: {
          type: 'Played',
          homeGoals: 2,
          awayGoals: 1,
          extraTimePlayed: false,
          shootout: null,
        },
      }),
    );

    renderMatchPage();

    expect(
      await screen.findByRole('heading', { name: 'Alpha vs Beta' }),
    ).toBeInTheDocument();
    expect(screen.getByText('Résultat officiel')).toBeInTheDocument();
    expect(
      screen.queryByRole('button', { name: 'Terminer le match' }),
    ).not.toBeInTheDocument();
    expect(
      screen.queryByRole('button', { name: 'Appliquer la progression' }),
    ).not.toBeInTheDocument();
    expect(screen.queryByText(matchId)).not.toBeInTheDocument();
    expect(screen.queryByText(competitionId)).not.toBeInTheDocument();
    expect(screen.queryByText(fixtureId)).not.toBeInTheDocument();
  });
});
