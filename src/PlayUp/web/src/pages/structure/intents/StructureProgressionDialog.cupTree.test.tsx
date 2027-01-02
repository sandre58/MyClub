import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import {
  fetchStageOverview,
  fetchStageSchematic,
  replaceStageProgressionRules,
} from '../../../api';
import { structureReadiness } from '../../../test/structureTestFixtures';
import type {
  StageOverview,
  StageSchematic,
  StructureStageHubSummary,
  StructureView,
} from '../../../types';
import { StructureProgressionDialog } from './StructureProgressionDialog';

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  return {
    ...actual,
    fetchStageOverview: vi.fn(),
    fetchStageSchematic: vi.fn(),
    replaceStageProgressionRules: vi.fn(),
  };
});

const sourceId = '11111111-1111-1111-1111-111111111111';
const destId = '22222222-2222-2222-2222-222222222222';
const competitionId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';

function hubStage(
  partial: Partial<StructureStageHubSummary> &
    Pick<StructureStageHubSummary, 'stageId' | 'name'>,
): StructureStageHubSummary {
  return {
    progressionRulesVersion: 'rules-v1',
    status: 'Draft',
    teamCount: 0,
    matchCount: 0,
    groupCount: 0,
    roundCount: 1,
    numberOfPeriods: 2,
    durationPerPeriod: 45,
    hasExtraTime: false,
    hasPenaltyShootout: false,
    hasStandingRules: false,
    hasDrawRules: false,
    hasQualificationRules: false,
    qualificationPathCount: 0,
    hasProgressionRules: false,
    progressionPathCount: 0,
    hasTieFormat: false,
    formatKind: 'Cup',
    compositionCapacity: null,
    manualEntryCount: 0,
    actions: ['ReplaceProgressionRules'],
    ...partial,
  };
}

function structureView(
  source: StructureStageHubSummary,
  destination: StructureStageHubSummary,
): StructureView {
  return {
    competitionId,
    name: 'Coupe',
    status: 'Draft',
    participants: {
      activeCount: 2,
      occupyingCount: 2,
      entries: [],
    },
    format: {
      kind: 'Cup',
      primaryStageId: source.stageId,
      primaryStageName: source.name,
      primaryStageStatus: 'Draft',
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
      roundCount: 1,
      matchdayCount: 0,
      slotCount: 2,
      hasDrawRules: false,
      numberOfPots: null,
      matchGenerationFormat: 'SingleRoundRobin',
    },
    stages: [source, destination],
    readiness: structureReadiness(),
    actions: [],
  };
}

function schematic(
  stageId: string,
  formatKind: StageSchematic['formatKind'],
): StageSchematic {
  return {
    stageId,
    competitionId,
    name: stageId,
    status: 'Draft',
    formatKind,
    cases: [],
    connections: [],
  };
}

function renderDialog(
  source: StructureStageHubSummary,
  destination: StructureStageHubSummary,
) {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  render(
    <QueryClientProvider client={client}>
      <StructureProgressionDialog
        data={structureView(source, destination)}
        stage={source}
        open
        onClose={vi.fn()}
      />
    </QueryClientProvider>,
  );
}

function cupOverview(): StageOverview {
  const pairs = [1, 1, 1, 1, 2, 2, 3].map((roundNumber, index) => ({
    pairKey: `P${index + 1}`,
    slotAKey: `S${index * 2 + 1}`,
    slotBKey: `S${index * 2 + 2}`,
    roundNumber,
    isThirdPlace: false,
  }));
  return {
    id: sourceId,
    competitionId,
    name: 'Coupe',
    status: 'Draft',
    slots: [],
    rounds: ['Quarts', 'Demies', 'Finale'].map((name, index) => ({
      id: `round-${index + 1}`,
      name,
      cupTreeRoundNumber: index + 1,
      fixtures: [
        {
          id: `fixture-${index + 1}`,
          slotAKey: null,
          slotBKey: null,
          attachments: [],
        },
      ],
    })),
    draws: [],
    bracketPairs: pairs,
  };
}

describe('StructureProgressionDialog on a cup tree', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(replaceStageProgressionRules).mockResolvedValue(undefined);
    vi.mocked(fetchStageOverview).mockResolvedValue(cupOverview());
    vi.mocked(fetchStageSchematic).mockImplementation(async (id: string) =>
      schematic(id, 'Cup'),
    );
  });

  it('expands a new rule over the pairs of the selected round only', async () => {
    const user = userEvent.setup();
    renderDialog(
      hubStage({
        stageId: sourceId,
        name: 'Coupe',
        roundCount: 3,
        cupShape: {
          firstRoundConfrontations: 4,
          roundCount: 3,
          thirdPlace: false,
        },
      }),
      hubStage({ stageId: destId, name: 'Suite' }),
    );

    const add = await screen.findByRole('button', {
      name: 'Ajouter une règle',
    });
    await waitFor(() => expect(add).toBeEnabled());
    await user.click(add);
    expect(screen.getByText('→ Suite · 1 qualifié')).toBeInTheDocument();

    await user.click(screen.getByRole('radio', { name: /Perdant/ }));
    await user.click(screen.getByRole('combobox'));
    await user.click(screen.getByRole('option', { name: /Quarts/ }));

    expect(screen.getByText('→ Suite · 4 qualifiés')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Enregistrer' }));
    await waitFor(() =>
      expect(replaceStageProgressionRules).toHaveBeenCalledWith(sourceId, {
        expectedVersion: 'rules-v1',
        intents: [
          expect.objectContaining({
            roundId: 'round-1',
            outcome: 'Loser',
            expandedPathCount: 4,
          }),
        ],
      }),
    );
  });
});
