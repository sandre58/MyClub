import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor, within } from '@testing-library/react';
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
    status: 'Draft',
    teamCount: 2,
    matchCount: 0,
    numberOfPeriods: 2,
    durationPerPeriod: 45,
    hasExtraTime: false,
    hasPenaltyShootout: false,
    hasDrawRules: false,
    hasQualificationRules: false,
    qualificationPathCount: 0,
    hasProgressionRules: false,
    progressionPathCount: 0,
    hasTieFormat: false,
    formatKind: 'Cup',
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
    name: 'Sorties',
    status: 'Draft',
    participants: { activeCount: 2, occupyingCount: 2, entries: [] },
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

function overview(): StageOverview {
  return {
    id: sourceId,
    competitionId,
    name: 'Coupe',
    status: 'Draft',
    slots: [],
    rounds: [{ id: 'round-1', name: 'Finale', fixtures: [] }],
    draws: [],
    bracketPairs: [{ pairKey: 'Finale', slotAKey: 'A', slotBKey: 'B' }],
  };
}

function swissSchematic(): StageSchematic {
  return {
    stageId: destId,
    competitionId,
    name: 'Suisse',
    status: 'Draft',
    formatKind: 'Swiss',
    connections: [],
    cases: [
      { formPosition: { kind: 'CupSlot', slotKey: 'S1', roundName: 'Tour 1' } },
      { formPosition: { kind: 'CupSlot', slotKey: 'S2', roundName: 'Tour 1' } },
      {
        formPosition: { kind: 'CupSlot', slotKey: 'S3', roundName: 'Exempt' },
      },
    ],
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

describe('Progression dialog — Swiss cases', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(replaceStageProgressionRules).mockResolvedValue(undefined);
    vi.mocked(fetchStageOverview).mockResolvedValue(overview());
    vi.mocked(fetchStageSchematic).mockImplementation(async (id: string) =>
      id === destId
        ? swissSchematic()
        : {
            stageId: sourceId,
            competitionId,
            name: 'Coupe',
            status: 'Draft',
            formatKind: 'Cup',
            cases: [],
            connections: [],
          },
    );
  });

  it('maps a cup winner onto Exempt without converting the form by itself', async () => {
    const user = userEvent.setup();
    renderDialog(
      hubStage({ stageId: sourceId, name: 'Coupe' }),
      hubStage({
        stageId: destId,
        name: 'Suisse',
        formatKind: 'Swiss',
        slotCount: 3,
      }),
    );

    await user.click(
      await screen.findByRole('button', { name: 'Ajouter une règle' }),
    );
    expect(
      await screen.findByRole('radio', { name: 'Entrées' }),
    ).toHaveAttribute('aria-checked', 'true');
    expect(screen.queryByRole('combobox')).toBeNull();

    await user.click(screen.getByRole('radio', { name: 'Place' }));
    const map = await screen.findByRole('list', {
      name: 'Associer chaque match à une place',
    });
    await user.click(within(map).getByRole('combobox'));
    await user.click(screen.getByRole('option', { name: 'S3 · Exempt' }));
    await user.click(screen.getByRole('button', { name: 'Enregistrer' }));

    await waitFor(() => {
      expect(replaceStageProgressionRules).toHaveBeenCalled();
    });
    const payload = vi.mocked(replaceStageProgressionRules).mock.calls[0]?.[1];
    expect(payload).toMatchObject({
      intents: [
        expect.objectContaining({
          destinationForm: false,
          destinationSlotKeys: ['S3'],
        }),
      ],
    });
  });
});
