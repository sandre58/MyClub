import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  fetchStageOverview,
  rebuildStageStructure,
  setGroupCapacity,
} from '../../../api';
import { ApiError } from '../../../api/http';
import i18n from '../../../i18n';
import { structureReadiness } from '../../../test/structureTestFixtures';
import type {
  StageOverview,
  StructureStageHubSummary,
  StructureView,
} from '../../../types';
import { scheduleStructureRefresh } from '../shared/structureInvalidation';
import { EditSkeletonDialog } from './StructureGraphDialogs';

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  return {
    ...actual,
    fetchStageOverview: vi.fn(),
    rebuildStageStructure: vi.fn(),
    setGroupCapacity: vi.fn(),
  };
});

vi.mock('../shared/structureInvalidation', async (importOriginal) => {
  const actual =
    await importOriginal<typeof import('../shared/structureInvalidation')>();
  return {
    ...actual,
    scheduleStructureRefresh: vi.fn(actual.scheduleStructureRefresh),
  };
});

const stageId = 'stage-capacity';
const competitionId = 'comp-capacity';
const phaseName = 'Phase de groupes';

const stage = {
  stageId,
  name: phaseName,
  status: 'Draft',
  teamCount: 8,
  matchCount: 0,
  formatKind: 'Groups',
  groupCount: 2,
  groupCapacities: [4, 4],
  hasHeterogeneousGroupCapacities: false,
} as StructureStageHubSummary;

const data = {
  competitionId,
  name: 'Groupes',
  status: 'Draft',
  participants: { activeCount: 0, occupyingCount: 0, entries: [] },
  format: {
    kind: 'Groups',
    primaryStageId: stageId,
    primaryStageName: phaseName,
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

function overview(): StageOverview {
  return {
    id: stageId,
    competitionId,
    name: phaseName,
    status: 'Draft',
    slots: [],
    rounds: [],
    draws: [],
    bracketPairs: [],
    groups: [
      { id: 'group-a', name: 'Groupe A', entryIds: [], capacity: 4 },
      { id: 'group-b', name: 'Groupe B', entryIds: [], capacity: 4 },
    ],
  };
}

function renderDialog(onClose = vi.fn()) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  render(
    <QueryClientProvider client={queryClient}>
      <EditSkeletonDialog data={data} stage={stage} open onClose={onClose} />
    </QueryClientProvider>,
  );
  return onClose;
}

describe('EditSkeletonDialog group capacities', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('fr');
    vi.mocked(fetchStageOverview).mockResolvedValue(overview());
    vi.mocked(rebuildStageStructure).mockReset();
    vi.mocked(setGroupCapacity).mockReset();
    vi.mocked(scheduleStructureRefresh).mockClear();
  });

  afterEach(async () => {
    await i18n.changeLanguage('fr');
  });

  it('keeps cancel quiet when only customize distribution is toggled off and on', async () => {
    const user = userEvent.setup();
    const onClose = renderDialog();

    const toggle = screen.getByRole('switch', {
      name: 'Personnaliser la répartition',
    });
    await user.click(toggle);
    await user.click(toggle);
    await user.click(screen.getByRole('button', { name: 'Annuler' }));

    expect(onClose).toHaveBeenCalledTimes(1);
    expect(
      screen.queryByRole('dialog', { name: 'Abandonner les modifications ?' }),
    ).toBeNull();
  });

  it('saves unchanged group topology through capacity updates', async () => {
    const user = userEvent.setup();
    const onClose = renderDialog();

    await waitFor(() =>
      expect(screen.getByRole('button', { name: 'Enregistrer' })).toBeEnabled(),
    );
    await user.click(screen.getByRole('button', { name: 'Enregistrer' }));

    await waitFor(() => expect(onClose).toHaveBeenCalledTimes(1));
    expect(setGroupCapacity).not.toHaveBeenCalled();
    expect(rebuildStageStructure).not.toHaveBeenCalled();
  });

  it('does not block save when group capacity spread is 2 or more', async () => {
    const user = userEvent.setup();
    vi.mocked(setGroupCapacity).mockResolvedValue(undefined);
    const unevenStage = {
      ...stage,
      groupCapacities: [6, 4, 3],
      groupCount: 3,
      hasHeterogeneousGroupCapacities: true,
    } as StructureStageHubSummary;
    const unevenData = {
      ...data,
      stages: [unevenStage],
    } as StructureView;
    const onClose = vi.fn();
    const queryClient = new QueryClient({
      defaultOptions: {
        queries: { retry: false },
        mutations: { retry: false },
      },
    });
    vi.mocked(fetchStageOverview).mockResolvedValue({
      ...overview(),
      groups: [
        { id: 'group-a', name: 'Groupe A', entryIds: [], capacity: 6 },
        { id: 'group-b', name: 'Groupe B', entryIds: [], capacity: 4 },
        { id: 'group-c', name: 'Groupe C', entryIds: [], capacity: 3 },
      ],
    });
    render(
      <QueryClientProvider client={queryClient}>
        <EditSkeletonDialog
          data={unevenData}
          stage={unevenStage}
          open
          onClose={onClose}
        />
      </QueryClientProvider>,
    );

    expect(
      screen.getByText(/tailles très différentes \(de 3 à 6 places\)/i),
    ).toBeInTheDocument();

    const save = screen.getByRole('button', { name: 'Enregistrer' });
    await waitFor(() => expect(save).toBeEnabled());
    await user.click(save);

    await waitFor(() => expect(onClose).toHaveBeenCalledTimes(1));
  });

  it('keeps customized mode on after distributing automatically from the spread warning', async () => {
    const user = userEvent.setup();
    const unevenStage = {
      ...stage,
      groupCapacities: [6, 4, 3],
      groupCount: 3,
      teamCount: 13,
      hasHeterogeneousGroupCapacities: true,
    } as StructureStageHubSummary;
    const unevenData = {
      ...data,
      stages: [unevenStage],
    } as StructureView;
    vi.mocked(fetchStageOverview).mockResolvedValue({
      ...overview(),
      groups: [
        { id: 'group-a', name: 'Groupe A', entryIds: [], capacity: 6 },
        { id: 'group-b', name: 'Groupe B', entryIds: [], capacity: 4 },
        { id: 'group-c', name: 'Groupe C', entryIds: [], capacity: 3 },
      ],
    });
    const queryClient = new QueryClient({
      defaultOptions: {
        queries: { retry: false },
        mutations: { retry: false },
      },
    });
    render(
      <QueryClientProvider client={queryClient}>
        <EditSkeletonDialog
          data={unevenData}
          stage={unevenStage}
          open
          onClose={vi.fn()}
        />
      </QueryClientProvider>,
    );

    const toggle = screen.getByRole('switch', {
      name: 'Personnaliser la répartition',
    });
    await waitFor(() => expect(toggle).toBeChecked());

    await user.click(
      screen.getByRole('button', { name: 'Répartir automatiquement' }),
    );

    expect(toggle).toBeChecked();
    expect(screen.queryByRole('alert')).toBeNull();
  });

  it('refreshes the structure after a partial capacity save failure', async () => {
    const user = userEvent.setup();
    vi.mocked(setGroupCapacity)
      .mockResolvedValueOnce(undefined)
      .mockRejectedValueOnce(
        new ApiError(
          409,
          'conflict',
          'detail',
          'Stage.GroupCapacityBelowAssignedEntries',
        ),
      );
    renderDialog();

    await user.click(
      screen.getByRole('switch', { name: 'Personnaliser la répartition' }),
    );
    const groupA = await screen.findByLabelText('Groupe A');
    const groupB = screen.getByLabelText('Groupe B');
    await user.clear(groupA);
    await user.type(groupA, '5');
    await user.clear(groupB);
    await user.type(groupB, '3');
    await user.click(screen.getByRole('button', { name: 'Enregistrer' }));

    await waitFor(() =>
      expect(scheduleStructureRefresh).toHaveBeenCalledWith(
        expect.anything(),
        competitionId,
        ['graph'],
      ),
    );
    expect(setGroupCapacity).toHaveBeenNthCalledWith(1, stageId, 'group-a', 5);
    expect(setGroupCapacity).toHaveBeenNthCalledWith(2, stageId, 'group-b', 3);
    expect(rebuildStageStructure).not.toHaveBeenCalled();
    expect(
      screen.getByRole('dialog', { name: /Modifier la structure/ }),
    ).toBeInTheDocument();
  });
});
