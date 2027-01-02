import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { ReactNode } from 'react';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import {
  ApiError,
  fetchStageOverview,
  fetchStageSchematic,
  replaceStageFinalRankingRules,
  replaceStageProgressionRules,
  replaceStageQualificationRules,
} from '../../../api';
import { structureReadiness } from '../../../test/structureTestFixtures';
import type { StructureStageHubSummary, StructureView } from '../../../types';
import { StructurePhaseRulesDialogs } from '../fiche/StructurePhaseRulesDialogs';
import { StructureFinalRankingDialog } from './StructureFinalRankingDialog';
import { StructureProgressionDialog } from './StructureProgressionDialog';
import { StructureQualificationDialog } from './StructureQualificationDialog';

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  return {
    ...actual,
    fetchStageOverview: vi.fn(),
    fetchStageSchematic: vi.fn(),
    replaceStageFinalRankingRules: vi.fn(),
    replaceStageProgressionRules: vi.fn(),
    replaceStageQualificationRules: vi.fn(),
  };
});

const sourceId = '11111111-1111-1111-1111-111111111111';
const destId = '22222222-2222-2222-2222-222222222222';
const competitionId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';

function hubStage(
  partial: Partial<StructureStageHubSummary>,
): StructureStageHubSummary {
  return {
    stageId: sourceId,
    name: 'Source',
    status: 'Draft',
    teamCount: 4,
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
    ...partial,
  };
}

function view(source: StructureStageHubSummary): StructureView {
  const destination = hubStage({
    stageId: destId,
    name: 'Suite',
    formatKind: 'Championship',
  });
  return {
    competitionId,
    name: 'Coupe',
    status: 'Draft',
    participants: { activeCount: 4, occupyingCount: 4, entries: [] },
    format: {
      kind: 'Cup',
      primaryStageId: sourceId,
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
      slotCount: 4,
      hasDrawRules: false,
      numberOfPots: null,
      matchGenerationFormat: 'SingleRoundRobin',
    },
    stages: [source, destination],
    readiness: structureReadiness(),
    actions: [],
  };
}

function renderWithClient(ui: ReactNode) {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  render(<QueryClientProvider client={client}>{ui}</QueryClientProvider>);
}

/** Rejects later, like a Host: the pending state gets rendered first. */
const refusal = () =>
  new Promise<never>((_resolve, reject) => {
    setTimeout(() => reject(new ApiError(409, 'refused')), 20);
  });

/** Removes the only rule, saves against a refusing Host, checks the draft. */
async function expectDraftKeptAfterRefusedSave() {
  const user = userEvent.setup();
  const save = screen.getByRole('button', { name: 'Enregistrer' });
  expect(save).toBeDisabled();

  await user.click(
    await screen.findByRole('button', { name: /^(Supprimer|Retirer)/ }),
  );
  await user.click(save);

  await screen.findByRole('alert');
  await waitFor(() => expect(save).toBeEnabled());
  expect(
    screen.queryByRole('button', { name: /^(Supprimer|Retirer)/ }),
  ).not.toBeInTheDocument();
}

describe('Structure intent editors keep the draft when a save is refused', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(fetchStageSchematic).mockImplementation(async (id: string) => ({
      stageId: id,
      competitionId,
      name: id,
      status: 'Draft',
      formatKind: 'Cup',
      cases: [],
      connections: [],
    }));
    vi.mocked(fetchStageOverview).mockResolvedValue({
      id: sourceId,
      competitionId,
      name: 'Source',
      status: 'Draft',
      slots: [],
      rounds: [{ id: 'round-1', name: 'Finale', fixtures: [] }],
      draws: [],
      bracketPairs: [],
    });
    vi.mocked(replaceStageQualificationRules).mockImplementation(refusal);
    vi.mocked(replaceStageProgressionRules).mockImplementation(refusal);
    vi.mocked(replaceStageFinalRankingRules).mockImplementation(refusal);
  });

  it('qualification', async () => {
    const stage = hubStage({
      formatKind: 'Championship',
      actions: ['ReplaceQualificationRules'],
      qualificationIntents: [
        {
          intentId: 'q1',
          order: 1,
          sourceKind: 'Overall',
          positionFrom: 1,
          positionTo: 2,
          destinationStageId: destId,
          destinationCount: 2,
        },
      ],
    });
    renderWithClient(
      <StructureQualificationDialog
        data={view(stage)}
        stage={stage}
        open
        onClose={vi.fn()}
      />,
    );

    await expectDraftKeptAfterRefusedSave();
  });

  it('progression', async () => {
    const stage = hubStage({
      actions: ['ReplaceProgressionRules'],
      progressionIntents: [
        {
          intentId: 'p1',
          order: 1,
          roundId: 'round-1',
          roundName: 'Finale',
          outcome: 'Winner',
          destinationStageId: destId,
        },
      ],
    });
    renderWithClient(
      <StructureProgressionDialog
        data={view(stage)}
        stage={stage}
        open
        onClose={vi.fn()}
      />,
    );

    await expectDraftKeptAfterRefusedSave();
  });

  it('final ranking', async () => {
    const stage = hubStage({
      actions: ['ReplaceFinalRankingRules'],
      finalRankings: [{ rank: 1, outcome: 'Winner', sourcePairKey: 'FINAL-1' }],
    });
    renderWithClient(
      <StructureFinalRankingDialog
        data={view(stage)}
        stage={stage}
        open
        onClose={vi.fn()}
      />,
    );

    await expectDraftKeptAfterRefusedSave();
  });

  it('reloads the stored rules when they changed elsewhere', async () => {
    const user = userEvent.setup();
    vi.mocked(replaceStageFinalRankingRules).mockRejectedValue(
      new ApiError(409, 'Conflict', undefined, 'Application.ContentStale'),
    );
    const stage = hubStage({
      actions: ['ReplaceFinalRankingRules'],
      finalRankings: [{ rank: 1, outcome: 'Winner', sourcePairKey: 'FINAL-1' }],
      finalRankingRulesVersion: 'rules-v1',
    });
    renderWithClient(
      <StructureFinalRankingDialog
        data={view(stage)}
        stage={stage}
        open
        onClose={vi.fn()}
      />,
    );

    await user.click(
      await screen.findByRole('button', { name: /^(Supprimer|Retirer)/ }),
    );
    await user.click(screen.getByRole('button', { name: 'Enregistrer' }));

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Ce contenu a été modifié ailleurs.',
    );
    expect(
      await screen.findByRole('button', { name: /^(Supprimer|Retirer)/ }),
    ).toBeInTheDocument();
    expect(replaceStageFinalRankingRules).toHaveBeenCalledWith(sourceId, {
      expectedVersion: 'rules-v1',
      clear: true,
    });
  });

  it('follows the latest stage content when opened from the phase fiche', async () => {
    const user = userEvent.setup();
    const stageAt = (version: string, positionTo: number) =>
      hubStage({
        formatKind: 'Championship',
        actions: ['ReplaceQualificationRules'],
        qualificationRulesVersion: version,
        qualificationIntents: [
          {
            intentId: 'q1',
            order: 1,
            sourceKind: 'Overall',
            positionFrom: 1,
            positionTo,
            destinationStageId: destId,
            destinationCount: positionTo,
          },
        ],
      });
    const client = new QueryClient();
    const fiche = (stage: StructureStageHubSummary) => (
      <QueryClientProvider client={client}>
        <StructurePhaseRulesDialogs
          data={view(stage)}
          stage={stage}
          rulesSourceStageId={sourceId}
          edit="qualification"
          setEdit={vi.fn()}
          closeRulesEdit={vi.fn()}
          canAuthorDrawRulesP1={false}
          drawRulesLocked={false}
        />
      </QueryClientProvider>
    );
    const { rerender } = render(fiche(stageAt('rules-v1', 2)));
    await screen.findByRole('button', { name: /^(Supprimer|Retirer)/ });

    rerender(fiche(stageAt('rules-v2', 3)));
    await user.click(
      screen.getByRole('button', { name: /^(Supprimer|Retirer)/ }),
    );
    await user.click(screen.getByRole('button', { name: 'Enregistrer' }));

    await waitFor(() =>
      expect(replaceStageQualificationRules).toHaveBeenCalledWith(sourceId, {
        expectedVersion: 'rules-v2',
        clear: true,
      }),
    );
  });
});
