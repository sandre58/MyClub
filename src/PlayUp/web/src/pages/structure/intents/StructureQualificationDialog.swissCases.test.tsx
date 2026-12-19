import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import {
  fetchStageSchematic,
  replaceStageQualificationRules,
} from '../../../api';
import { structureReadiness } from '../../../test/structureTestFixtures';
import type {
  StageSchematic,
  StructureStageHubSummary,
  StructureView,
} from '../../../types';
import { StructureQualificationDialog } from './StructureQualificationDialog';

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  return {
    ...actual,
    fetchStageSchematic: vi.fn(),
    replaceStageQualificationRules: vi.fn(),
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
    formatKind: 'Championship',
    actions: ['ReplaceQualificationRules'],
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
      kind: 'Championship',
      primaryStageId: source.stageId,
      primaryStageName: source.name,
      primaryStageStatus: 'Draft',
    },
    regulation: {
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
    stages: [source, destination],
    readiness: structureReadiness({ readyForNextSlice: true }),
    actions: [],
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
      {
        formPosition: { kind: 'CupSlot', slotKey: 'S2', roundName: 'Tour 1' },
        feedOrigin: { kind: 'Direct' },
      },
      {
        formPosition: { kind: 'CupSlot', slotKey: 'S3', roundName: 'Exempt' },
        feedOrigin: { kind: 'Qualification', sourceStageId: 'other' },
        placeable: false,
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
      <StructureQualificationDialog
        data={structureView(source, destination)}
        stage={source}
        open
        onClose={vi.fn()}
      />
    </QueryClientProvider>,
  );
}

describe('Qualification dialog — Swiss cases', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(replaceStageQualificationRules).mockResolvedValue(undefined);
    vi.mocked(fetchStageSchematic).mockImplementation(async (id: string) => {
      if (id === destId) return swissSchematic();
      return {
        stageId: sourceId,
        competitionId,
        name: 'Source',
        status: 'Draft',
        formatKind: 'Championship',
        cases: [],
        connections: [],
      };
    });
  });

  it('keeps an existing form relation and does not open the case map', async () => {
    const user = userEvent.setup();
    renderDialog(
      hubStage({
        stageId: sourceId,
        name: 'Source',
        hasQualificationRules: true,
        qualificationPathCount: 1,
        qualificationIntents: [
          {
            intentId: 'qual-form',
            order: 1,
            sourceKind: 'Overall',
            positionFrom: 1,
            positionTo: 1,
            destinationStageId: destId,
            destinationForm: true,
          },
        ],
      }),
      hubStage({
        stageId: destId,
        name: 'Suisse',
        formatKind: 'Swiss',
        slotCount: 3,
      }),
    );

    await user.click(
      await screen.findByRole('button', { name: /1er du classement général/ }),
    );
    const form = await screen.findByRole('radio', { name: 'Entrées' });
    expect(form).toHaveAttribute('aria-checked', 'true');
    expect(
      screen.queryByRole('list', {
        name: 'Associer chaque sélection à une place',
      }),
    ).toBeNull();
    expect(screen.queryByRole('checkbox', { name: 'Entrées' })).toBeNull();
  });

  it('lets the organizer pick S1 or Exempt and refuses a fed or hand-placed case', async () => {
    const user = userEvent.setup();
    renderDialog(
      hubStage({ stageId: sourceId, name: 'Source' }),
      hubStage({
        stageId: destId,
        name: 'Suisse',
        formatKind: 'Swiss',
        slotCount: 3,
      }),
    );

    await user.click(
      await screen.findByRole('button', { name: 'Ajouter une qualification' }),
    );
    expect(
      await screen.findByRole('radio', { name: 'Entrées' }),
    ).toHaveAttribute('aria-checked', 'true');
    await user.click(screen.getByRole('radio', { name: 'Place' }));

    const map = await screen.findByRole('list', {
      name: 'Associer chaque sélection à une place',
    });
    await user.click(
      within(map).getByRole('combobox', {
        name: 'Place pour 1er du classement général',
      }),
    );
    expect(screen.getByRole('option', { name: 'S1' })).toBeEnabled();
    expect(
      screen.getByRole('option', { name: /S2 — Déjà placée à la main/ }),
    ).toBeDisabled();
    expect(
      screen.getByRole('option', { name: /S3 · Exempt — Déjà alimentée/ }),
    ).toBeDisabled();
    await user.click(screen.getByRole('option', { name: 'S1' }));
    await user.click(screen.getByRole('button', { name: 'Enregistrer' }));

    await waitFor(() => {
      expect(replaceStageQualificationRules).toHaveBeenCalled();
    });
    const payload = vi.mocked(replaceStageQualificationRules).mock
      .calls[0]?.[1];
    expect(payload).toMatchObject({
      intents: [
        expect.objectContaining({
          destinationForm: false,
          destinationSlotKeys: ['S1'],
        }),
      ],
    });
  });

  it('still offers Entrées and Place for a Cup destination', async () => {
    const user = userEvent.setup();
    vi.mocked(fetchStageSchematic).mockImplementation(async (id: string) => {
      if (id === destId) {
        return {
          stageId: destId,
          competitionId,
          name: 'Finale',
          status: 'Draft',
          formatKind: 'Cup',
          connections: [],
          cases: [
            {
              formPosition: {
                kind: 'CupSlot',
                slotKey: 'S1',
                roundName: 'Finale',
                side: 'A',
              },
            },
          ],
        };
      }
      return {
        stageId: sourceId,
        competitionId,
        name: 'Poules',
        status: 'Draft',
        formatKind: 'Groups',
        connections: [],
        cases: [
          {
            formPosition: {
              kind: 'GroupPlace',
              groupId: 'g1',
              groupName: 'A',
              index: 1,
            },
          },
        ],
      };
    });

    renderDialog(
      hubStage({
        stageId: sourceId,
        name: 'Poules',
        formatKind: 'Groups',
        groupCount: 1,
      }),
      hubStage({
        stageId: destId,
        name: 'Finale',
        formatKind: 'Cup',
        slotCount: 2,
      }),
    );

    await user.click(
      await screen.findByRole('button', { name: 'Ajouter une qualification' }),
    );
    expect(
      await screen.findByRole('checkbox', { name: 'Entrées' }),
    ).toHaveAttribute('aria-checked', 'true');
    expect(screen.queryByRole('radio', { name: 'Entrées' })).toBeNull();
    await user.click(screen.getByRole('checkbox', { name: 'Place' }));
    expect(
      await screen.findByText('Association des places'),
    ).toBeInTheDocument();
  });
});
