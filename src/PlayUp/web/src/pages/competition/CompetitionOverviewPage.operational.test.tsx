import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import {
  archiveCompetition,
  completeCompetition,
  fetchCompetitionOverview,
  getSwissNextRoundPreview,
  resumeCompetition,
  suspendCompetition,
} from '../../api';
import {
  overviewIds,
  overviewSituation,
  overviewView,
  competitionId,
  expectOverviewRegionOrder,
  expectOverviewRegionsAbsent,
  inProgressLayoutBase,
  referenceStageGameRules,
  renderOverviewPage,
  setupDefaultStructureMock,
  stageId,
} from './competitionOverviewPageTestHelpers';

vi.mock('../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../api')>();
  return {
    ...actual,
    fetchCompetitionOverview: vi.fn(),
    fetchStructureView: vi.fn(),
    prepareStage: vi.fn(),
    prepareCompetition: vi.fn(),
    startCompetition: vi.fn(),
    suspendCompetition: vi.fn(),
    resumeCompetition: vi.fn(),
    completeCompetition: vi.fn(),
    archiveCompetition: vi.fn(),
    materializeMatches: vi.fn(),
    getSwissNextRoundPreview: vi.fn(),
    generateNextSwissRound: vi.fn(),
  };
});

describe('CompetitionOverviewPage — En cours / Terminée', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    setupDefaultStructureMock();
  });

  it('composes En cours sport panels from Read recentUnit / nextUnit / standingCompact', async () => {
    const entryA = 'eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee';
    const entryB = 'ffffffff-ffff-ffff-ffff-ffffffffffff';
    const liveMatchId = '11111111-1111-1111-1111-111111111111';
    const finishedMatchId = '22222222-2222-2222-2222-222222222222';
    const nextMatchId = '33333333-3333-3333-3333-333333333333';

    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Running',
        cycleReading: { code: 'InProgress' },
        constructionDimensions: {
          ...overviewView().constructionDimensions,
          teams: {
            prominence: 'Condensed',
            facts: {
              activeCount: '4',
              minimumTeams: '2',
              maximumTeams: '64',
            },
          },
          structure: {
            prominence: 'Condensed',
            facts: {
              formatKind: 'Championship',
              groupCount: '0',
              roundCount: '0',
              matchdayCount: '34',
              slotCount: '0',
            },
          },
          regulation: {
            ...overviewView().constructionDimensions.regulation,
            prominence: 'Condensed',
          },
          matches: {
            prominence: 'Dominant',
            facts: { live: '1', scheduled: '2', finished: '1', total: '4' },
          },
        },
        operationalFocus: {
          ...overviewView().operationalFocus,
          matchCounts: {
            live: 1,
            scheduled: 2,
            finished: 1,
            postponed: 0,
            cancelled: 0,
            total: 4,
          },
          recentUnit: {
            stageId,
            stageName: 'Phase 1',
            unitKind: 'Matchday',
            unitKey: '5',
            matchdayNumber: 5,
            roundName: null,
            matchCount: 2,
            matches: [
              {
                matchId: liveMatchId,
                stageId,
                status: 'Live',
                scheduledAt: null,
                homeDisplayName: 'Alpha',
                awayDisplayName: 'Bravo',
                score: null,
              },
              {
                matchId: finishedMatchId,
                stageId,
                status: 'Finished',
                scheduledAt: '2026-08-20T15:00:00Z',
                homeDisplayName: 'Charlie',
                awayDisplayName: 'Delta',
                score: { homeGoals: 2, awayGoals: 1 },
              },
            ],
          },
          nextUnit: {
            stageId,
            stageName: 'Phase 1',
            unitKind: 'Matchday',
            unitKey: '6',
            matchdayNumber: 6,
            roundName: null,
            matchCount: 1,
            matches: [
              {
                matchId: nextMatchId,
                stageId,
                status: 'Scheduled',
                scheduledAt: '2026-08-27T18:00:00Z',
                homeDisplayName: 'Echo',
                awayDisplayName: 'Foxtrot',
                score: null,
              },
            ],
          },
          standingCompact: {
            stageId,
            stageName: 'Phase 1',
            tables: [
              {
                scope: 'Overall',
                groupId: null,
                groupName: null,
                rows: [
                  {
                    position: 1,
                    entryId: entryA,
                    displayName: 'Alpha',
                    played: 2,
                    points: 6,
                  },
                  {
                    position: 2,
                    entryId: entryB,
                    displayName: 'Bravo',
                    played: 2,
                    points: 3,
                  },
                ],
              },
            ],
          },
          referenceStageGameRules: referenceStageGameRules(),
        },
        naturalProgression: null,
        availableActions: [],
      }),
    );

    renderOverviewPage();

    expect(
      await screen.findByRole('heading', { name: 'Classement' }),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole('heading', { name: 'Prochaine action' }),
    ).not.toBeInTheDocument();
    expect(
      screen.queryByRole('heading', { name: 'Où en est-on ?' }),
    ).not.toBeInTheDocument();
    expect(screen.getByTestId(`overview-standing-${entryA}`)).toHaveTextContent(
      'Alpha',
    );
    expect(
      screen.getByRole('heading', { name: 'Derniers matchs' }),
    ).toBeInTheDocument();
    expect(screen.getByText(/Journée 5/)).toBeInTheDocument();
    expect(
      screen.getByTestId(`overview-match-${liveMatchId}`),
    ).toHaveTextContent('Live');
    expect(
      screen.getByTestId(`overview-match-${finishedMatchId}`),
    ).toHaveTextContent('2–1');
    expect(
      screen.getByRole('heading', { name: 'Prochains matchs' }),
    ).toBeInTheDocument();
    expect(screen.getByText(/Journée 6/)).toBeInTheDocument();
    expect(
      screen.getByTestId(`overview-match-${nextMatchId}`),
    ).toHaveTextContent('Echo');
    expect(
      screen.getByTestId('overview-structure-condensed'),
    ).toBeInTheDocument();
    expect(
      screen.getByRole('heading', { name: 'Structure' }),
    ).toBeInTheDocument();
    expect(screen.getByTestId('overview-structure-format')).toHaveTextContent(
      'Championnat',
    );
    expect(screen.getByText(/34 journées/)).toBeInTheDocument();
    expect(
      screen.getByRole('heading', { name: 'Équipes' }),
    ).toBeInTheDocument();
    expect(screen.getByText('équipes')).toBeInTheDocument();
    expect(screen.queryByText(/complètes/)).not.toBeInTheDocument();
    expect(screen.queryByText(/Max\./)).not.toBeInTheDocument();
    expect(screen.queryByText(/Minimum .* démarrer/)).not.toBeInTheDocument();
    expect(screen.getByTestId('overview-regulation-game')).toBeInTheDocument();
    expect(
      screen.getByRole('heading', { name: 'Règlement' }),
    ).toBeInTheDocument();
    expect(screen.getByText('3 pts')).toBeInTheDocument();
    expect(screen.getByText('Victoire')).toBeInTheDocument();
    expect(screen.getByText('1 pts')).toBeInTheDocument();
    expect(screen.getByText('Nul')).toBeInTheDocument();
    expect(screen.getByText('0 pts')).toBeInTheDocument();
    expect(screen.getByText('Défaite')).toBeInTheDocument();
    expect(screen.getByText('2×45 min')).toBeInTheDocument();
    expect(screen.queryByText(/Règlement prêt/)).not.toBeInTheDocument();
    expect(screen.queryByText(/2–64 équipes/)).not.toBeInTheDocument();
    expect(screen.queryByText(/conditions à lever/)).not.toBeInTheDocument();
    expect(
      screen.getByRole('link', { name: 'Voir le classement' }),
    ).toHaveAttribute('href', `/competitions/${competitionId}/classements`);
    expect(
      screen.queryByRole('heading', { name: 'Où en est-on ?' }),
    ).not.toBeInTheDocument();
  });

  it('shows empty states for Dernières and Prochaines when units are null', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Running',
        cycleReading: { code: 'InProgress' },
        naturalProgression: null,
        operationalFocus: {
          ...overviewView().operationalFocus,
          recentUnit: null,
          nextUnit: null,
          standingCompact: null,
        },
      }),
    );

    renderOverviewPage();

    expect(
      await screen.findByRole('heading', { name: 'Derniers matchs' }),
    ).toBeInTheDocument();
    expect(
      screen.getByRole('heading', { name: 'Prochains matchs' }),
    ).toBeInTheDocument();
    expect(
      screen.getByText('Aucune unité engagée pour le moment'),
    ).toBeInTheDocument();
    expect(
      screen.getByText('Aucune prochaine journée n’est encore générée'),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole('heading', { name: 'Où en est-on ?' }),
    ).not.toBeInTheDocument();
    expect(
      screen.queryByRole('heading', { name: 'Prochaine action' }),
    ).not.toBeInTheDocument();
  });

  it('shows Prochaine action when En cours has a structural tip', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Running',
        cycleReading: { code: 'InProgress' },
        naturalProgression: { code: 'GenerateNextRound' },
        availableActions: [
          {
            code: 'GenerateNextRound',
            guaranteed: false,
            stageId,
            params: { stageName: 'Swiss', roundIndex: '2', plannedRounds: '8' },
          },
        ],
      }),
    );

    renderOverviewPage();

    expect(
      await screen.findByRole('heading', { name: 'Prochaine action' }),
    ).toBeInTheDocument();
    expect(
      screen.getByText(/Générez le prochain tour \(appariements \+ matchs\)/),
    ).toBeInTheDocument();
  });

  describe('En cours layout DOM order', () => {
    it('orders Config then Sport when calm', async () => {
      vi.mocked(fetchCompetitionOverview).mockResolvedValue(
        inProgressLayoutBase(),
      );

      renderOverviewPage();

      await screen.findByTestId('overview-region-config');
      expectOverviewRegionOrder(
        'overview-region-config',
        'overview-region-sport',
      );
      expectOverviewRegionsAbsent(
        'overview-region-attention',
        'overview-region-progression',
        'overview-region-closure',
      );
    });

    it('orders Config then Prochaine action then Sport when tip only', async () => {
      vi.mocked(fetchCompetitionOverview).mockResolvedValue(
        inProgressLayoutBase({
          naturalProgression: { code: 'GenerateNextRound' },
          availableActions: [
            {
              code: 'GenerateNextRound',
              guaranteed: false,
              stageId,
              params: {
                stageName: 'Swiss',
                roundIndex: '2',
                plannedRounds: '8',
              },
            },
          ],
        }),
      );

      renderOverviewPage();

      await screen.findByTestId('overview-region-progression');
      expectOverviewRegionOrder(
        'overview-region-config',
        'overview-region-progression',
        'overview-region-sport',
      );
      expectOverviewRegionsAbsent('overview-region-attention');
    });

    it('orders À traiter before Config when attention only', async () => {
      const situation = overviewSituation();
      vi.mocked(fetchCompetitionOverview).mockResolvedValue(
        inProgressLayoutBase({
          situations: [situation],
          attentionSummary: { count: 1, items: [situation] },
        }),
      );

      renderOverviewPage();

      await screen.findByTestId('overview-region-attention');
      expectOverviewRegionOrder(
        'overview-region-attention',
        'overview-region-config',
        'overview-region-sport',
      );
      expectOverviewRegionsAbsent('overview-region-progression');
    });

    it('orders À traiter before Config before Prochaine action when both signals exist', async () => {
      const situation = overviewSituation();
      vi.mocked(fetchCompetitionOverview).mockResolvedValue(
        inProgressLayoutBase({
          situations: [situation],
          attentionSummary: { count: 1, items: [situation] },
          naturalProgression: { code: 'GenerateNextRound' },
          availableActions: [
            {
              code: 'GenerateNextRound',
              guaranteed: false,
              stageId,
              params: {
                stageName: 'Swiss',
                roundIndex: '2',
                plannedRounds: '8',
              },
            },
          ],
        }),
      );

      renderOverviewPage();

      await screen.findByTestId('overview-region-attention');
      expectOverviewRegionOrder(
        'overview-region-attention',
        'overview-region-config',
        'overview-region-progression',
        'overview-region-sport',
      );
    });
  });

  it('composes Terminée with Podium Résultat and standing compact Classement', async () => {
    const entryA = 'eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee';
    const entryB = 'ffffffff-ffff-ffff-ffff-ffffffffffff';
    const entryC = '11111111-1111-1111-1111-111111111111';
    const entryD = '22222222-2222-2222-2222-222222222222';
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Completed',
        cycleReading: { code: 'Completed' },
        completionMode: 'Normal',
        naturalProgression: null,
        competitionOutcome: {
          presentation: 'Podium',
          places: [
            { rank: 1, entryId: entryA, displayName: 'Alpha' },
            { rank: 2, entryId: entryB, displayName: 'Bravo' },
            { rank: 3, entryId: entryC, displayName: 'Charlie' },
            { rank: 4, entryId: entryD, displayName: 'Delta' },
          ],
        },
        constructionDimensions: {
          ...overviewView().constructionDimensions,
          teams: {
            prominence: 'Condensed',
            facts: { activeCount: '4', minimumTeams: '2', maximumTeams: '64' },
          },
          structure: {
            prominence: 'Condensed',
            facts: {
              formatKind: 'Championship',
              groupCount: '0',
              roundCount: '0',
              matchdayCount: '34',
              slotCount: '0',
            },
          },
          regulation: {
            ...overviewView().constructionDimensions.regulation,
            prominence: 'Condensed',
          },
        },
        operationalFocus: {
          ...overviewView().operationalFocus,
          recentUnit: {
            stageId,
            stageName: 'Phase 1',
            unitKind: 'Matchday',
            unitKey: '34',
            matchdayNumber: 34,
            roundName: null,
            matchCount: 0,
            matches: [],
          },
          nextUnit: null,
          standingCompact: {
            stageId,
            stageName: 'Phase 1',
            tables: [
              {
                scope: 'Overall',
                groupId: null,
                groupName: null,
                rows: [
                  {
                    position: 1,
                    entryId: entryA,
                    displayName: 'Alpha',
                    played: 10,
                    points: 24,
                  },
                ],
              },
            ],
          },
          referenceStageGameRules: referenceStageGameRules(),
        },
      }),
    );

    renderOverviewPage();

    expect(
      await screen.findByRole('heading', { name: 'Résultat' }),
    ).toBeInTheDocument();
    const result = screen.getByTestId('overview-outcome-podium');
    expect(result).toHaveAttribute('data-presentation', 'Podium');
    expect(screen.getByTestId(`overview-outcome-${entryA}`)).toHaveTextContent(
      /Alpha/,
    );
    expect(screen.getByTestId(`overview-outcome-${entryA}`)).toHaveTextContent(
      /Champion/,
    );
    expect(screen.getByTestId(`overview-outcome-${entryB}`)).toHaveTextContent(
      /Bravo/,
    );
    expect(screen.getByTestId(`overview-outcome-${entryC}`)).toHaveTextContent(
      /Charlie/,
    );
    expect(
      screen.queryByTestId(`overview-outcome-${entryD}`),
    ).not.toBeInTheDocument();
    expect(
      screen.getByRole('link', { name: /Voir le classement complet/i }),
    ).toHaveAttribute('href', `/competitions/${competitionId}/classements`);
    expect(
      screen.getByRole('heading', { name: 'Classement' }),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole('heading', { name: 'Où en est-on ?' }),
    ).not.toBeInTheDocument();
    expect(
      screen.queryByRole('heading', { name: 'Prochaine action' }),
    ).not.toBeInTheDocument();
    expect(
      screen.getByTestId('overview-structure-condensed'),
    ).toBeInTheDocument();
    expect(
      screen.getByRole('heading', { name: 'Équipes' }),
    ).toBeInTheDocument();
    expect(screen.getByTestId('overview-regulation-game')).toBeInTheDocument();
    expect(
      screen.getByRole('heading', { name: 'Derniers matchs' }),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole('heading', { name: 'Prochains matchs' }),
    ).not.toBeInTheDocument();
    expectOverviewRegionOrder(
      'overview-region-config',
      'overview-region-sport',
    );
    expectOverviewRegionOrder(
      'overview-sport-result-column',
      'overview-sport-temporal-column',
    );
    const resultHeading = screen.getByRole('heading', { name: 'Résultat' });
    const standingHeading = screen.getByRole('heading', { name: 'Classement' });
    expect(
      resultHeading.compareDocumentPosition(standingHeading) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
  });

  it('shows Cup Winner hero — finalist not staged as podium', async () => {
    const winner = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1';
    const runnerUp = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2';
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Completed',
        cycleReading: { code: 'Completed' },
        completionMode: 'Normal',
        naturalProgression: null,
        competitionOutcome: {
          presentation: 'Winner',
          places: [
            { rank: 1, entryId: winner, displayName: 'Finaliste A' },
            { rank: 2, entryId: runnerUp, displayName: 'Finaliste B' },
          ],
        },
        constructionDimensions: {
          ...overviewView().constructionDimensions,
          structure: {
            prominence: 'Condensed',
            facts: {
              formatKind: 'Cup',
              groupCount: '0',
              roundCount: '1',
              matchdayCount: '0',
              slotCount: '2',
            },
          },
          regulation: {
            ...overviewView().constructionDimensions.regulation,
            prominence: 'Condensed',
          },
          teams: {
            prominence: 'Condensed',
            facts: { activeCount: '2', minimumTeams: '2', maximumTeams: '64' },
          },
        },
        operationalFocus: {
          ...overviewView().operationalFocus,
          standingCompact: null,
          recentUnit: null,
          nextUnit: null,
          referenceStageGameRules: referenceStageGameRules({
            formatKind: 'Cup',
          }),
        },
      }),
    );

    renderOverviewPage();

    expect(
      await screen.findByRole('heading', { name: 'Résultat' }),
    ).toBeInTheDocument();
    const result = screen.getByTestId('overview-outcome-podium');
    expect(result).toHaveAttribute('data-presentation', 'Winner');
    expect(screen.getByTestId(`overview-outcome-${winner}`)).toHaveTextContent(
      /Finaliste A/,
    );
    expect(screen.getByTestId(`overview-outcome-${winner}`)).toHaveTextContent(
      /Vainqueur/,
    );
    expect(
      screen.queryByTestId(`overview-outcome-${runnerUp}`),
    ).not.toBeInTheDocument();
    expect(result.querySelectorAll('li')).toHaveLength(0);
    expect(
      screen.queryByRole('heading', { name: 'Classement' }),
    ).not.toBeInTheDocument();
  });

  it('shows Cup + bronze as Host Podium Top-3', async () => {
    const a = 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1';
    const b = 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb2';
    const c = 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb3';
    const d = 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb4';
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Completed',
        cycleReading: { code: 'Completed' },
        completionMode: 'Normal',
        competitionOutcome: {
          presentation: 'Podium',
          places: [
            { rank: 1, entryId: a, displayName: 'Champ' },
            { rank: 2, entryId: b, displayName: 'Runner' },
            { rank: 3, entryId: c, displayName: 'Bronze' },
            { rank: 4, entryId: d, displayName: 'Fourth' },
          ],
        },
        constructionDimensions: {
          ...overviewView().constructionDimensions,
          structure: {
            prominence: 'Condensed',
            facts: { formatKind: 'Cup', roundCount: '2' },
          },
          regulation: {
            ...overviewView().constructionDimensions.regulation,
            prominence: 'Condensed',
          },
          teams: {
            prominence: 'Condensed',
            facts: { activeCount: '4', minimumTeams: '2' },
          },
        },
        operationalFocus: {
          ...overviewView().operationalFocus,
          standingCompact: null,
          referenceStageGameRules: referenceStageGameRules({
            formatKind: 'Cup',
          }),
        },
      }),
    );

    renderOverviewPage();

    expect(
      await screen.findByTestId('overview-outcome-podium'),
    ).toHaveAttribute('data-presentation', 'Podium');
    expect(screen.getByTestId(`overview-outcome-${c}`)).toHaveTextContent(
      /Bronze/,
    );
    expect(
      screen.queryByTestId(`overview-outcome-${d}`),
    ).not.toBeInTheDocument();
  });

  it('shows Groups-only Terminée Classement without Résultat', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Completed',
        cycleReading: { code: 'Completed' },
        completionMode: 'Normal',
        competitionOutcome: null,
        naturalProgression: null,
        constructionDimensions: {
          ...overviewView().constructionDimensions,
          structure: {
            prominence: 'Condensed',
            facts: { formatKind: 'Groups', groupCount: '2' },
          },
          regulation: {
            ...overviewView().constructionDimensions.regulation,
            prominence: 'Condensed',
          },
          teams: {
            prominence: 'Condensed',
            facts: { activeCount: '8', minimumTeams: '2' },
          },
        },
        operationalFocus: {
          ...overviewView().operationalFocus,
          recentUnit: null,
          nextUnit: null,
          standingCompact: {
            stageId,
            stageName: 'Phase de groupes',
            tables: [
              {
                scope: 'Group',
                groupId: 'g1',
                groupName: 'A',
                rows: [
                  {
                    position: 1,
                    entryId: 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1',
                    displayName: 'Team A1',
                    played: 3,
                    points: 9,
                  },
                ],
              },
              {
                scope: 'Group',
                groupId: 'g2',
                groupName: 'B',
                rows: [
                  {
                    position: 1,
                    entryId: 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2',
                    displayName: 'Team B1',
                    played: 3,
                    points: 7,
                  },
                ],
              },
            ],
          },
          referenceStageGameRules: referenceStageGameRules({
            formatKind: 'Groups',
          }),
        },
      }),
    );

    renderOverviewPage();

    expect(
      await screen.findByRole('heading', { name: 'Groupe A' }),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole('heading', { name: 'Résultat' }),
    ).not.toBeInTheDocument();
  });

  it('shows Cup Podium ranks 1 and 3 when rank 2 is omitted', async () => {
    const a = 'cccccccc-cccc-cccc-cccc-ccccccccccc1';
    const c = 'cccccccc-cccc-cccc-cccc-ccccccccccc3';
    const d = 'cccccccc-cccc-cccc-cccc-ccccccccccc4';
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Completed',
        cycleReading: { code: 'Completed' },
        completionMode: 'Normal',
        competitionOutcome: {
          presentation: 'Podium',
          places: [
            { rank: 1, entryId: a, displayName: 'Champ' },
            { rank: 3, entryId: c, displayName: 'Bronze' },
            { rank: 4, entryId: d, displayName: 'Fourth' },
          ],
        },
        constructionDimensions: {
          ...overviewView().constructionDimensions,
          structure: {
            prominence: 'Condensed',
            facts: { formatKind: 'Cup', roundCount: '2' },
          },
        },
        operationalFocus: {
          ...overviewView().operationalFocus,
          standingCompact: null,
          referenceStageGameRules: referenceStageGameRules({
            formatKind: 'Cup',
          }),
        },
      }),
    );

    renderOverviewPage();

    const result = await screen.findByTestId('overview-outcome-podium');
    expect(result).toHaveAttribute('data-presentation', 'Podium');
    expect(screen.getByTestId(`overview-outcome-${a}`)).toHaveTextContent(/1/);
    expect(screen.getByTestId(`overview-outcome-${a}`)).toHaveTextContent(
      /Champ/,
    );
    expect(screen.getByTestId(`overview-outcome-${c}`)).toHaveTextContent(/3/);
    expect(screen.getByTestId(`overview-outcome-${c}`)).toHaveTextContent(
      /Bronze/,
    );
    expect(screen.queryByText('Runner')).not.toBeInTheDocument();
    expect(
      screen.queryByTestId(`overview-outcome-${d}`),
    ).not.toBeInTheDocument();
  });

  it('shows Cup Podium ranks 1 and 2 when rank 3 is omitted', async () => {
    const a = 'dddddddd-dddd-dddd-dddd-ddddddddddd1';
    const b = 'dddddddd-dddd-dddd-dddd-ddddddddddd2';
    const d = 'dddddddd-dddd-dddd-dddd-ddddddddddd4';
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Completed',
        cycleReading: { code: 'Completed' },
        completionMode: 'Normal',
        competitionOutcome: {
          presentation: 'Podium',
          places: [
            { rank: 1, entryId: a, displayName: 'Champ' },
            { rank: 2, entryId: b, displayName: 'Runner' },
            { rank: 4, entryId: d, displayName: 'Fourth' },
          ],
        },
        constructionDimensions: {
          ...overviewView().constructionDimensions,
          structure: {
            prominence: 'Condensed',
            facts: { formatKind: 'Cup', roundCount: '2' },
          },
        },
        operationalFocus: {
          ...overviewView().operationalFocus,
          standingCompact: null,
          referenceStageGameRules: referenceStageGameRules({
            formatKind: 'Cup',
          }),
        },
      }),
    );

    renderOverviewPage();

    const result = await screen.findByTestId('overview-outcome-podium');
    expect(result).toHaveAttribute('data-presentation', 'Podium');
    expect(screen.getByTestId(`overview-outcome-${a}`)).toHaveTextContent(
      /Champ/,
    );
    expect(screen.getByTestId(`overview-outcome-${b}`)).toHaveTextContent(/2/);
    expect(screen.getByTestId(`overview-outcome-${b}`)).toHaveTextContent(
      /Runner/,
    );
    expect(screen.queryByText('Bronze')).not.toBeInTheDocument();
    expect(
      screen.queryByTestId(`overview-outcome-${d}`),
    ).not.toBeInTheDocument();
  });

  it('shows Championship Winner when only one team is published', async () => {
    const winner = 'abababab-abab-abab-abab-abababababa1';
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Completed',
        cycleReading: { code: 'Completed' },
        completionMode: 'Normal',
        competitionOutcome: {
          presentation: 'Winner',
          places: [{ rank: 1, entryId: winner, displayName: 'Solo' }],
        },
        constructionDimensions: {
          ...overviewView().constructionDimensions,
          structure: {
            prominence: 'Condensed',
            facts: { formatKind: 'Championship' },
          },
        },
        operationalFocus: {
          ...overviewView().operationalFocus,
          standingCompact: null,
          referenceStageGameRules: referenceStageGameRules(),
        },
      }),
    );

    renderOverviewPage();

    const result = await screen.findByTestId('overview-outcome-podium');
    expect(result).toHaveAttribute('data-presentation', 'Winner');
    expect(screen.getByTestId(`overview-outcome-${winner}`)).toHaveTextContent(
      /Solo/,
    );
    expect(screen.getByTestId(`overview-outcome-${winner}`)).toHaveTextContent(
      /Vainqueur/,
    );
  });

  it('hides Résultat when a complete tie or withdrawn winner leaves no outcome', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Completed',
        cycleReading: { code: 'Completed' },
        completionMode: 'Normal',
        competitionOutcome: null,
        constructionDimensions: {
          ...overviewView().constructionDimensions,
          structure: {
            prominence: 'Condensed',
            facts: { formatKind: 'Championship' },
          },
        },
        operationalFocus: {
          ...overviewView().operationalFocus,
          standingCompact: null,
          referenceStageGameRules: referenceStageGameRules(),
        },
      }),
    );

    renderOverviewPage();

    expect(
      await screen.findByTestId('overview-region-config'),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole('heading', { name: 'Résultat' }),
    ).not.toBeInTheDocument();
    expect(
      screen.queryByTestId('overview-outcome-podium'),
    ).not.toBeInTheDocument();
    expect(screen.queryByText('Champion')).not.toBeInTheDocument();
    expect(screen.queryByText('Vainqueur')).not.toBeInTheDocument();
  });

  it('hides Résultat when Terminée has no CompetitionOutcome (Abandoned / Groups-only)', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Completed',
        cycleReading: { code: 'Completed' },
        completionMode: 'Abandoned',
        competitionOutcome: null,
        naturalProgression: null,
        constructionDimensions: {
          ...overviewView().constructionDimensions,
          structure: {
            prominence: 'Condensed',
            facts: { formatKind: 'Championship' },
          },
          regulation: {
            ...overviewView().constructionDimensions.regulation,
            prominence: 'Condensed',
          },
          teams: {
            prominence: 'Condensed',
            facts: { activeCount: '4', minimumTeams: '2' },
          },
        },
        operationalFocus: {
          ...overviewView().operationalFocus,
          standingCompact: null,
          recentUnit: null,
          nextUnit: null,
          referenceStageGameRules: referenceStageGameRules(),
        },
      }),
    );

    renderOverviewPage();

    expect(
      await screen.findByTestId('overview-region-config'),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole('heading', { name: 'Résultat' }),
    ).not.toBeInTheDocument();
    expect(
      screen.queryByTestId('overview-outcome-podium'),
    ).not.toBeInTheDocument();
    expect(
      screen.queryByRole('heading', { name: 'Classement' }),
    ).not.toBeInTheDocument();
  });

  it('shows Prochaines on Terminée only when nextUnit is projected', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Completed',
        cycleReading: { code: 'Completed' },
        naturalProgression: null,
        operationalFocus: {
          ...overviewView().operationalFocus,
          recentUnit: null,
          nextUnit: {
            stageId,
            stageName: 'Phase 1',
            unitKind: 'Matchday',
            unitKey: '35',
            matchdayNumber: 35,
            roundName: null,
            matchCount: 0,
            matches: [],
          },
          standingCompact: null,
          referenceStageGameRules: null,
        },
      }),
    );

    renderOverviewPage();

    expect(
      await screen.findByRole('heading', { name: 'Prochains matchs' }),
    ).toBeInTheDocument();
    expect(
      screen.getByRole('heading', { name: 'Derniers matchs' }),
    ).toBeInTheDocument();
  });

  it('hides À traiter when attention count is 0', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Running',
        cycleReading: { code: 'InProgress' },
        naturalProgression: null,
        situations: [],
        attentionSummary: { count: 0, items: [] },
      }),
    );

    renderOverviewPage();

    expect(
      await screen.findByRole('heading', { name: 'Derniers matchs' }),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole('heading', { name: 'À traiter' }),
    ).not.toBeInTheDocument();
    expect(screen.queryByText(/Rien à traiter/)).not.toBeInTheDocument();
  });

  it('hides En cours Règlement when referenceStageGameRules is null', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Running',
        cycleReading: { code: 'InProgress' },
        naturalProgression: null,
        constructionDimensions: {
          ...overviewView().constructionDimensions,
          regulation: {
            ...overviewView().constructionDimensions.regulation,
            prominence: 'Condensed',
          },
          structure: {
            prominence: 'Condensed',
            facts: { formatKind: 'Championship', matchdayCount: '10' },
          },
          teams: {
            prominence: 'Condensed',
            facts: { activeCount: '4', minimumTeams: '2' },
          },
        },
        operationalFocus: {
          ...overviewView().operationalFocus,
          referenceStageGameRules: null,
        },
      }),
    );

    renderOverviewPage();

    expect(
      await screen.findByTestId('overview-structure-condensed'),
    ).toBeInTheDocument();
    expect(
      screen.queryByTestId('overview-regulation-game'),
    ).not.toBeInTheDocument();
    expect(
      screen.queryByRole('heading', { name: 'Règlement' }),
    ).not.toBeInTheDocument();
    expect(
      screen.queryByRole('heading', { name: 'Où en est-on ?' }),
    ).not.toBeInTheDocument();
  });

  it('shows Cup game-rule facts without standing points', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Running',
        cycleReading: { code: 'InProgress' },
        naturalProgression: null,
        constructionDimensions: {
          ...overviewView().constructionDimensions,
          regulation: {
            ...overviewView().constructionDimensions.regulation,
            prominence: 'Condensed',
          },
          structure: {
            prominence: 'Condensed',
            facts: { formatKind: 'Cup', roundCount: '7' },
          },
          teams: { prominence: 'Absent', facts: {} },
        },
        operationalFocus: {
          ...overviewView().operationalFocus,
          referenceStageGameRules: referenceStageGameRules({
            formatKind: 'Cup',
            numberOfLegs: 2,
            aggregateScoring: true,
            hasExtraTime: true,
            hasPenaltyShootout: true,
          }),
        },
      }),
    );

    renderOverviewPage();

    expect(
      await screen.findByTestId('overview-regulation-game'),
    ).toBeInTheDocument();
    expect(
      screen.getByText('2 manches · cumul des scores'),
    ).toBeInTheDocument();
    expect(screen.getByText('2×45 min')).toBeInTheDocument();
    expect(screen.getByText('Prolongation · Tirs au but')).toBeInTheDocument();
    expect(screen.queryByText(/pts victoire/)).not.toBeInTheDocument();
  });

  it('shows varies-by-round indicator on Cup game rules', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Running',
        cycleReading: { code: 'InProgress' },
        naturalProgression: null,
        constructionDimensions: {
          ...overviewView().constructionDimensions,
          regulation: {
            ...overviewView().constructionDimensions.regulation,
            prominence: 'Condensed',
          },
          structure: {
            prominence: 'Condensed',
            facts: { formatKind: 'Cup', roundCount: '3' },
          },
          teams: { prominence: 'Absent', facts: {} },
        },
        operationalFocus: {
          ...overviewView().operationalFocus,
          referenceStageGameRules: referenceStageGameRules({
            formatKind: 'Cup',
            numberOfLegs: 2,
            aggregateScoring: true,
            variesByRound: true,
          }),
        },
      }),
    );

    renderOverviewPage();

    expect(
      await screen.findByTestId('overview-regulation-game'),
    ).toBeInTheDocument();
    expect(
      screen.getByText(/2 manches · cumul des scores · Varie selon le tour/),
    ).toBeInTheDocument();
  });

  it('renders every closure-slot action with the normal-completion hint', async () => {
    const user = userEvent.setup();
    vi.mocked(completeCompetition).mockResolvedValue(undefined);
    vi.mocked(archiveCompetition).mockResolvedValue(undefined);
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      inProgressLayoutBase({
        naturalProgression: { code: 'GenerateNextRound' },
        closureHint: { canCompleteNormally: true, blockerCodes: [] },
        availableActions: [
          {
            code: 'GenerateNextRound',
            guaranteed: false,
            stageId,
            params: { stageName: 'Swiss', roundIndex: '2', plannedRounds: '8' },
          },
          { code: 'CompleteCompetition', guaranteed: false },
          { code: 'ArchiveCompetition', guaranteed: false },
        ],
      }),
    );

    renderOverviewPage();

    const closure = await screen.findByTestId('overview-region-closure');
    expect(
      within(closure).getByRole('heading', { name: 'Clôture' }),
    ).toBeInTheDocument();
    expect(
      within(closure).getByTestId('overview-closure-ready'),
    ).toHaveTextContent('La clôture normale est possible.');
    expect(
      within(closure).getByRole('button', { name: 'Clôturer la compétition' }),
    ).toBeInTheDocument();
    expect(
      within(closure).getByRole('button', { name: 'Archiver la compétition' }),
    ).toBeInTheDocument();
    expect(
      screen.getByRole('button', {
        name: /Générer le tour \d+ \/ \d+/i,
      }),
    ).toBeInTheDocument();

    await user.click(
      within(closure).getByRole('button', { name: 'Clôturer la compétition' }),
    );
    expect(completeCompetition).not.toHaveBeenCalled();
    const confirm = await screen.findByRole('dialog', {
      name: 'Terminer la compétition',
    });
    await user.click(within(confirm).getByRole('button', { name: 'Annuler' }));
    expect(completeCompetition).not.toHaveBeenCalled();

    await user.click(
      within(closure).getByRole('button', { name: 'Clôturer la compétition' }),
    );
    const confirmAgain = await screen.findByRole('dialog', {
      name: 'Terminer la compétition',
    });
    await user.click(
      within(confirmAgain).getByRole('button', {
        name: 'Terminer la compétition',
      }),
    );
    expect(completeCompetition).toHaveBeenCalledWith(competitionId, 'Normal');
    expect(archiveCompetition).not.toHaveBeenCalled();
  });

  it('shows closure blocker codes when Host projects them and still renders projected actions', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      inProgressLayoutBase({
        closureHint: {
          canCompleteNormally: false,
          blockerCodes: [
            'ScheduledMatches',
            'DrawNoSolution',
            'NotARealBlocker',
          ],
        },
        availableActions: [
          { code: 'CompleteCompetition', guaranteed: false },
          { code: 'ArchiveCompetition', guaranteed: false },
        ],
      }),
    );

    renderOverviewPage();

    const closure = await screen.findByTestId('overview-region-closure');
    const blockers = within(closure).getByTestId('overview-closure-blockers');
    expect(blockers).toHaveTextContent('Des matchs sont encore planifiés');
    expect(blockers).toHaveTextContent('Tirage sans solution');
    expect(blockers).toHaveTextContent('NotARealBlocker');
    expect(
      within(closure).queryByTestId('overview-closure-ready'),
    ).not.toBeInTheDocument();
    expect(
      within(closure).getByRole('button', { name: 'Clôturer la compétition' }),
    ).toBeInTheDocument();
    expect(
      within(closure).getByRole('button', { name: 'Archiver la compétition' }),
    ).toBeInTheDocument();
  });

  it('shows the closure hint without inventing actions Host did not project', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      inProgressLayoutBase({
        closureHint: {
          canCompleteNormally: false,
          blockerCodes: ['LiveMatches'],
        },
        availableActions: [],
      }),
    );

    renderOverviewPage();

    const closure = await screen.findByTestId('overview-region-closure');
    expect(
      within(closure).getByTestId('overview-closure-blockers'),
    ).toHaveTextContent('Des matchs sont encore en cours');
    expect(within(closure).queryByRole('button')).not.toBeInTheDocument();
  });

  it('renders Archive on a completed competition when that is the only closure action', async () => {
    const user = userEvent.setup();
    vi.mocked(archiveCompetition).mockResolvedValue(undefined);
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      inProgressLayoutBase({
        status: 'Completed',
        cycleReading: { code: 'Completed' },
        closureHint: { canCompleteNormally: false, blockerCodes: [] },
        availableActions: [{ code: 'ArchiveCompetition', guaranteed: false }],
      }),
    );

    renderOverviewPage();

    const closure = await screen.findByTestId('overview-region-closure');
    expect(
      within(closure).getByRole('button', { name: 'Archiver la compétition' }),
    ).toBeInTheDocument();
    await user.click(
      within(closure).getByRole('button', { name: 'Archiver la compétition' }),
    );
    expect(archiveCompetition).not.toHaveBeenCalled();
    const archiveConfirm = await screen.findByRole('dialog', {
      name: 'Archiver la compétition',
    });
    await user.click(
      within(archiveConfirm).getByRole('button', { name: 'Annuler' }),
    );
    expect(archiveCompetition).not.toHaveBeenCalled();
    await user.click(
      within(closure).getByRole('button', { name: 'Archiver la compétition' }),
    );
    const archiveConfirmAgain = await screen.findByRole('dialog', {
      name: 'Archiver la compétition',
    });
    await user.click(
      within(archiveConfirmAgain).getByRole('button', {
        name: 'Archiver la compétition',
      }),
    );
    expect(archiveCompetition).toHaveBeenCalledWith(competitionId);
    expect(
      within(closure).queryByRole('button', {
        name: 'Clôturer la compétition',
      }),
    ).not.toBeInTheDocument();
    expect(within(closure).queryByRole('status')).not.toBeInTheDocument();
  });

  it('shows Apply progression as primary and materialize as secondary when both are projected', async () => {
    const fixtureId = 'ffffffff-ffff-ffff-ffff-ffffffffffff';
    const finalStageId = '12121212-1212-1212-1212-121212121212';
    const progressionPending = overviewSituation({
      source: 'ProgressionPending',
      nature: 'Blocking',
      targetType: 'Fixture',
      targetId: fixtureId,
      matchId: overviewIds.matchId,
      actionable: true,
      actionCode: 'ApplyProgression',
      impactCode: 'BlocksProgression',
      params: {},
    });
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      inProgressLayoutBase({
        status: 'Running',
        naturalProgression: { code: 'ApplyProgression' },
        situations: [progressionPending],
        attentionSummary: { count: 1, items: [progressionPending] },
        availableActions: [
          {
            code: 'ApplyProgression',
            guaranteed: false,
            stageId,
            fixtureId,
            matchId: overviewIds.matchId,
          },
          {
            code: 'MaterializeFromOccupiedSlots',
            guaranteed: false,
            stageId: finalStageId,
            params: {
              stageName: 'Finale',
              occupiedSlotCount: '0',
              labelVariant: 'create',
            },
          },
        ],
      }),
    );

    renderOverviewPage();

    await screen.findByRole('link', { name: /Progression en attente/i });
    const progression = await screen.findByTestId(
      'overview-region-progression',
    );
    const apply = within(progression).getByRole('button', {
      name: 'Appliquer la progression',
    });
    const materialize = within(progression).getByRole('button', {
      name: 'Créer les matchs',
    });
    expect(apply.className).toMatch(/ds-btn--primary/);
    expect(materialize.className).toMatch(/ds-btn--secondary/);
  });

  it('opens Swiss preview dialog for the action stageId', async () => {
    const otherStageId = 'cccccccc-cccc-cccc-cccc-cccccccccccc';
    const user = userEvent.setup();
    vi.mocked(getSwissNextRoundPreview).mockResolvedValue({
      ready: true,
      blockerCodes: [],
      nextRoundIndex: 1,
      generatedRoundCount: 0,
      plannedRoundCount: 3,
      pairs: [
        {
          homeEntryId: 'h',
          homeDisplayName: 'Home FC',
          awayEntryId: 'a',
          awayDisplayName: 'Away FC',
        },
      ],
      bye: null,
      previewFingerprint: 'fp-test',
    });
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      inProgressLayoutBase({
        naturalProgression: { code: 'GenerateNextRound' },
        availableActions: [
          {
            code: 'GenerateNextRound',
            guaranteed: false,
            stageId: otherStageId,
            params: { roundIndex: '1', plannedRounds: '3' },
          },
        ],
      }),
    );

    renderOverviewPage();

    await user.click(
      await screen.findByRole('button', {
        name: /Générer le tour \d+ \/ \d+/i,
      }),
    );
    await screen.findByRole('dialog');
    expect(getSwissNextRoundPreview).toHaveBeenCalledWith(otherStageId);
    expect(screen.getByText('Home FC')).toBeInTheDocument();
  });

  it('renders Suspend competition beside a structural tip and confirms before the Host command', async () => {
    const user = userEvent.setup();
    vi.mocked(suspendCompetition).mockResolvedValue(undefined);
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      inProgressLayoutBase({
        status: 'Running',
        naturalProgression: { code: 'GenerateNextRound' },
        availableActions: [
          {
            code: 'GenerateNextRound',
            guaranteed: false,
            stageId,
            params: { stageName: 'Swiss', roundIndex: '2', plannedRounds: '8' },
          },
          { code: 'SuspendCompetition', guaranteed: false },
        ],
      }),
    );

    renderOverviewPage();

    const progression = await screen.findByTestId(
      'overview-region-progression',
    );
    expect(
      within(progression).getByRole('button', {
        name: /Générer le tour \d+ \/ \d+/i,
      }),
    ).toBeInTheDocument();
    const suspend = within(progression).getByRole('button', {
      name: 'Suspendre la compétition',
    });
    expect(
      screen.queryByRole('button', { name: 'Suspendre la phase' }),
    ).not.toBeInTheDocument();

    await user.click(suspend);
    expect(suspendCompetition).not.toHaveBeenCalled();
    const dialog = await screen.findByRole('dialog', {
      name: 'Suspendre la compétition',
    });
    expect(
      within(dialog).getByText(/phases ne sont pas suspendues/i),
    ).toBeInTheDocument();

    await user.click(within(dialog).getByRole('button', { name: 'Annuler' }));
    expect(suspendCompetition).not.toHaveBeenCalled();

    await user.click(
      within(progression).getByRole('button', {
        name: 'Suspendre la compétition',
      }),
    );
    const confirm = await screen.findByRole('dialog', {
      name: 'Suspendre la compétition',
    });
    await user.click(
      within(confirm).getByRole('button', { name: 'Suspendre la compétition' }),
    );
    expect(suspendCompetition).toHaveBeenCalledWith(competitionId);
  });

  it('shows Resume competition on a GroupsSuspended overview and keeps suspended phases in the confirm copy', async () => {
    const user = userEvent.setup();
    vi.mocked(resumeCompetition).mockResolvedValue(undefined);
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      inProgressLayoutBase({
        status: 'Suspended',
        name: 'Groupes Suspended',
        naturalProgression: null,
        situations: [
          {
            source: 'CompetitionSuspended',
            nature: 'Informational',
            targetType: 'Competition',
            targetId: competitionId,
            matchId: null,
            actionable: true,
            actionCode: 'ResumeCompetition',
            impactCode: null,
            params: {},
          },
        ],
        attentionSummary: { count: 0, items: [] },
        availableActions: [
          { code: 'ResumeCompetition', guaranteed: false },
          { code: 'CompleteCompetition', guaranteed: false },
        ],
        closureHint: { canCompleteNormally: true, blockerCodes: [] },
        operationalFocus: {
          ...inProgressLayoutBase().operationalFocus,
          stages: [
            {
              stageId,
              name: 'Phase de groupes',
              status: 'Suspended',
            },
          ],
        },
      }),
    );

    renderOverviewPage();

    const progression = await screen.findByTestId(
      'overview-region-progression',
    );
    expect(
      within(progression).getByRole('button', {
        name: 'Reprendre la compétition',
      }),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole('button', { name: /Reprendre la phase/i }),
    ).not.toBeInTheDocument();
    expect(
      screen.queryByTestId('overview-region-attention'),
    ).not.toBeInTheDocument();
    const closure = screen.getByTestId('overview-region-closure');
    expect(
      within(closure).getByRole('button', { name: 'Clôturer la compétition' }),
    ).toBeInTheDocument();

    await user.click(
      within(progression).getByRole('button', {
        name: 'Reprendre la compétition',
      }),
    );
    const dialog = await screen.findByRole('dialog', {
      name: 'Reprendre la compétition',
    });
    expect(
      within(dialog).getByText(/phases déjà suspendues restent suspendues/i),
    ).toBeInTheDocument();
    expect(within(dialog).getByText(/Reprendre la phase/)).toBeInTheDocument();
    await user.click(
      within(dialog).getByRole('button', { name: 'Reprendre la compétition' }),
    );
    expect(resumeCompetition).toHaveBeenCalledWith(competitionId);
  });
});
