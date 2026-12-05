import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiError, fetchMatchHub, fetchStructureView } from '../../api';
import i18n from '../../i18n';
import type {
  CompetitionDetail,
  MatchHubView,
  MatchSummary,
} from '../../types';
import { MatchHubPage } from './MatchHubPage';

vi.mock('../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../api')>();
  return {
    ...actual,
    fetchMatchHub: vi.fn(),
    fetchStructureView: vi.fn(),
  };
});

const competitionId = '33333333-3333-3333-3333-333333333333';
const stageId = '22222222-2222-2222-2222-222222222222';
const matchId = '11111111-1111-1111-1111-111111111111';

function detail(overrides: Partial<CompetitionDetail> = {}): CompetitionDetail {
  return {
    id: competitionId,
    name: 'Spring Cup',
    status: 'Running',
    entries: [],
    stages: [{ stageId, name: 'QF', status: 'Running' }],
    ...overrides,
  };
}

function matchSummary(overrides: Partial<MatchSummary> = {}): MatchSummary {
  return {
    matchId,
    stageId,
    status: 'Scheduled',
    home: { entryId: 'home', displayName: 'Alpha' },
    away: { entryId: 'away', displayName: 'Beta' },
    score: null,
    fixtureId: 'ffffffff-ffff-ffff-ffff-ffffffffffff',
    roundId: null,
    ...overrides,
  };
}

function matchHubView(
  detailOverrides: Partial<CompetitionDetail> = {},
  matches: MatchSummary[] = [],
): MatchHubView {
  const competitionDetail = detail(detailOverrides);
  return {
    detail: competitionDetail,
    stages: competitionDetail.stages.map((stage) => ({
      stageId: stage.stageId,
      name: stage.name,
      status: stage.status,
      matches: matches.filter((match) => match.stageId === stage.stageId),
    })),
  };
}

function renderMatchHub() {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: { retry: false },
      mutations: { retry: false },
    },
  });

  render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter initialEntries={[`/competitions/${competitionId}/matches`]}>
        <Routes>
          <Route
            path="/competitions/:competitionId/matches"
            element={<MatchHubPage />}
          />
          <Route path="/matches/:matchId" element={<p>Match detail route</p>} />
          <Route
            path="/competitions/:competitionId"
            element={<p>Workspace route</p>}
          />
          <Route
            path="/competitions/:competitionId/classements"
            element={<p>Classements route</p>}
          />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

function structureViewForCup() {
  return {
    competitionId,
    status: 'Ready',
    participants: { entries: [] },
    stages: [
      {
        stageId,
        name: 'QF',
        status: 'Running',
        formatKind: 'Cup',
        cupShape: {
          firstRoundConfrontations: 4,
          roundCount: 4,
          thirdPlace: false,
        },
        cupTreeRounds: [
          {
            roundId: 'final',
            cupTreeRoundNumber: 4,
            name: 'Tour 4',
            tieFormat: {
              numberOfLegs: 1,
              aggregateScoring: false,
              hasAwayGoalsRule: false,
              hasTieExtraTime: false,
              hasTiePenaltyShootout: false,
            },
            materializeEligibleCount: 0,
            materializeCommandEnabled: false,
          },
          {
            roundId: 'semi',
            cupTreeRoundNumber: 3,
            name: 'Demis de finale',
            tieFormat: {
              numberOfLegs: 1,
              aggregateScoring: false,
              hasAwayGoalsRule: false,
              hasTieExtraTime: false,
              hasTiePenaltyShootout: false,
            },
            materializeEligibleCount: 0,
            materializeCommandEnabled: false,
          },
        ],
      },
    ],
  };
}

describe('MatchHubPage', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(fetchStructureView).mockResolvedValue({
      competitionId,
      status: 'Draft',
      participants: { entries: [] },
      stages: [],
    } as never);
  });

  it('shows loading while hub reads are pending', () => {
    vi.mocked(fetchMatchHub).mockReturnValue(new Promise(() => {}));

    renderMatchHub();

    expect(screen.getByRole('status')).toHaveTextContent('Chargement…');
  });

  it('renders empty when stages exist but no matches', async () => {
    vi.mocked(fetchMatchHub).mockResolvedValue(matchHubView());

    renderMatchHub();

    expect(await screen.findByText(/Aucun match/i)).toBeInTheDocument();
    expect(screen.getByText(/RAS · tous les résultats/i)).toBeInTheDocument();
  });

  it('renders competition matches grouped in the calendar', async () => {
    vi.mocked(fetchMatchHub).mockResolvedValue(
      matchHubView({}, [matchSummary({ status: 'Live' })]),
    );

    renderMatchHub();

    expect(
      await screen.findByText('Calendrier des matchs'),
    ).toBeInTheDocument();
    expect(screen.getByText('Alpha')).toBeInTheDocument();
    expect(screen.getByText('Beta')).toBeInTheDocument();
    expect(screen.getAllByText('QF').length).toBeGreaterThanOrEqual(1);
    expect(screen.getAllByText('En cours').length).toBeGreaterThanOrEqual(1);
  });

  it('shows Read context, scheduled time, score and result type without inventing values', async () => {
    vi.mocked(fetchMatchHub).mockResolvedValue(
      matchHubView({}, [
        matchSummary({
          status: 'Finished',
          score: { homeGoals: 2, awayGoals: 1 },
          matchdayNumber: 3,
          resultType: 'Played',
          scheduledAt: '2026-09-01T15:00:00.000Z',
        }),
      ]),
    );

    renderMatchHub();

    expect(await screen.findByText('Journée 3')).toBeInTheDocument();
    expect(screen.getByText('2–1')).toBeInTheDocument();
    expect(screen.getByText(/Joué|Played/i)).toBeInTheDocument();
    expect(screen.queryByText('Consultation')).not.toBeInTheDocument();
  });

  it('does not fetch structure when hub matches use matchdays only', async () => {
    vi.mocked(fetchMatchHub).mockResolvedValue(
      matchHubView({}, [
        matchSummary({
          matchdayNumber: 2,
          roundId: null,
          roundName: null,
        }),
      ]),
    );

    renderMatchHub();

    expect(await screen.findByText('Journée 2')).toBeInTheDocument();
    expect(vi.mocked(fetchStructureView)).not.toHaveBeenCalled();
  });

  it('keeps stored round names when structure read fails', async () => {
    vi.mocked(fetchStructureView).mockRejectedValue(
      new ApiError(500, 'Structure unavailable'),
    );
    vi.mocked(fetchMatchHub).mockResolvedValue(
      matchHubView({}, [
        matchSummary({
          roundId: 'semi',
          roundName: 'Demis de finale',
          status: 'Scheduled',
        }),
      ]),
    );

    renderMatchHub();

    expect(await screen.findByText('Demis de finale')).toBeInTheDocument();
  });

  it('shows computed cup round in sporting context for multi-round trees', async () => {
    const semiRoundId = 'semi';
    vi.mocked(fetchStructureView).mockResolvedValue(
      structureViewForCup() as never,
    );
    vi.mocked(fetchMatchHub).mockResolvedValue(
      matchHubView({}, [
        matchSummary({
          roundId: semiRoundId,
          roundName: 'Demis de finale',
          status: 'Scheduled',
        }),
      ]),
    );

    renderMatchHub();

    expect(await screen.findByText('Demi-finales')).toBeInTheDocument();
    expect(screen.queryByText('Demis de finale')).not.toBeInTheDocument();
  });

  it('shows computed English cup round label for multi-round trees', async () => {
    await i18n.changeLanguage('en');
    const semiRoundId = 'semi';
    vi.mocked(fetchStructureView).mockResolvedValue(
      structureViewForCup() as never,
    );
    vi.mocked(fetchMatchHub).mockResolvedValue(
      matchHubView({}, [
        matchSummary({
          roundId: semiRoundId,
          roundName: 'Demis de finale',
          status: 'Scheduled',
        }),
      ]),
    );

    renderMatchHub();

    expect(await screen.findByText('Semi-finals')).toBeInTheDocument();
    await i18n.changeLanguage('fr');
  });

  it('prefers roundName from the Read over matchday formatting', async () => {
    vi.mocked(fetchMatchHub).mockResolvedValue(
      matchHubView({}, [
        matchSummary({
          status: 'Finished',
          score: { homeGoals: 1, awayGoals: 0 },
          roundName: 'Demi-finale',
          matchdayNumber: 99,
          resultType: 'Forfeit',
        }),
      ]),
    );

    renderMatchHub();

    expect(await screen.findByText('Demi-finale')).toBeInTheDocument();
    expect(screen.queryByText('Journée 99')).not.toBeInTheDocument();
    expect(screen.getByText(/Forfait|Forfeit/i)).toBeInTheDocument();
  });

  it('does not render a page-level attention card', async () => {
    vi.mocked(fetchMatchHub).mockResolvedValue(matchHubView());

    renderMatchHub();

    await screen.findByText(/Aucun match/i);

    expect(
      screen.queryByText(/Rien à traiter pour le moment/i),
    ).not.toBeInTheDocument();
    expect(
      screen.queryByText(/Progression en attente/i),
    ).not.toBeInTheDocument();
  });

  it('shows an error when overview read fails', async () => {
    vi.mocked(fetchMatchHub).mockRejectedValue(
      new ApiError(404, 'Competition was not found.'),
    );

    renderMatchHub();

    expect(await screen.findByRole('alert')).toHaveTextContent(
      "Introuvable. Vérifiez l'identifiant dans l'URL.",
    );
  });

  it('navigates to match detail from a hub row', async () => {
    const user = userEvent.setup();
    vi.mocked(fetchMatchHub).mockResolvedValue(
      matchHubView({}, [matchSummary()]),
    );

    renderMatchHub();

    await user.click(
      await screen.findByRole('link', { name: /Alpha – Beta/i }),
    );

    expect(screen.getByText('Match detail route')).toBeInTheDocument();
  });

  it('does not offer a page-level back link to vue d’ensemble', async () => {
    vi.mocked(fetchMatchHub).mockResolvedValue(matchHubView());

    renderMatchHub();

    expect(
      await screen.findByRole('heading', { name: 'Matchs' }),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole('link', { name: /Vue d'ensemble/i }),
    ).not.toBeInTheDocument();
  });

  it('links to classements when finished matches exist', async () => {
    vi.mocked(fetchMatchHub).mockResolvedValue(
      matchHubView({}, [
        matchSummary({
          status: 'Finished',
          score: { homeGoals: 1, awayGoals: 0 },
          matchdayNumber: 1,
        }),
      ]),
    );

    renderMatchHub();

    const link = await screen.findByRole('link', {
      name: /Voir le classement/i,
    });
    expect(link).toHaveAttribute(
      'href',
      `/competitions/${competitionId}/classements`,
    );
  });
});
