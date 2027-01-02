import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { structureReadiness } from '../../test/structureTestFixtures';
import type { StructureStageHubSummary, StructureView } from '../../types';
import { MatchRulesDialog } from './StageMatchStandingDialogs';

vi.mock('../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../api')>();
  return {
    ...actual,
    replaceStageMatchRules: vi.fn(),
  };
});

const stage = {
  stageId: 'stage-forfeit',
  name: 'Groupes',
  status: 'Draft',
  teamCount: 4,
  matchCount: 0,
  numberOfPeriods: 2,
  durationPerPeriod: 45,
  halfTimeDuration: 15,
  hasExtraTime: false,
  hasPenaltyShootout: false,
  hasDrawRules: false,
  hasQualificationRules: false,
  qualificationPathCount: 0,
  hasProgressionRules: false,
  progressionPathCount: 0,
  hasTieFormat: false,
  formatKind: 'Groups',
  groupCapacities: [4, 4],
  forfeitWinnerGoals: 3,
  forfeitLoserGoals: 0,
  actions: ['ReplaceMatchRules'],
  defaultsBinding: {
    matchDuration: { isBound: false },
    extraTime: { isBound: false },
    penaltyShootout: { isBound: false },
    administrativeResult: { isBound: false },
    points: { isBound: false },
    rankingCriteria: { isBound: false },
  },
} as StructureStageHubSummary;

const data = {
  competitionId: 'comp-forfeit',
  name: 'Coupe',
  status: 'Draft',
  participants: { activeCount: 0, occupyingCount: 0, entries: [] },
  format: {
    kind: 'Groups',
    primaryStageId: stage.stageId,
    primaryStageName: stage.name,
    primaryStageStatus: 'Draft',
  },
  regulation: {
    version: 'regulation-v1',
    minimumTeams: 2,
    maximumTeams: 32,
    durationPerPeriod: 45,
    numberOfPeriods: 2,
    winPoints: 3,
    drawPoints: 1,
    lossPoints: 0,
    forfeitWinnerGoals: 3,
    forfeitLoserGoals: 0,
  },
  structure: {
    groupCount: 2,
    roundCount: 0,
    matchdayCount: 0,
    slotCount: 0,
    hasDrawRules: false,
    numberOfPots: null,
    matchGenerationFormat: 'SingleRoundRobin',
  },
  actions: [],
  readiness: structureReadiness(),
  stages: [stage],
} as StructureView;

describe('MatchRulesDialog', () => {
  it('blocks saving a forfeit scale whose winner does not outscore the loser', async () => {
    const user = userEvent.setup();
    const queryClient = new QueryClient({
      defaultOptions: {
        queries: { retry: false },
        mutations: { retry: false },
      },
    });
    render(
      <QueryClientProvider client={queryClient}>
        <MatchRulesDialog data={data} stage={stage} open onClose={vi.fn()} />
      </QueryClientProvider>,
    );

    const dialog = await screen.findByRole('dialog');
    const winner = within(dialog).getByLabelText('Vainqueur');
    await user.clear(winner);
    await user.type(winner, '0');

    expect(
      within(dialog).getByText(
        'Les buts du vainqueur doivent être strictement supérieurs à ceux du perdant.',
      ),
    ).toBeInTheDocument();
    expect(
      within(dialog).getByRole('button', { name: 'Enregistrer' }),
    ).toBeDisabled();
  });
});
