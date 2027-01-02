import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { rebuildStageStructure, replaceCupShape } from '../../../api';
import i18n from '../../../i18n';
import enStructure from '../../../i18n/locales/en/structure.json';
import { structureReadiness } from '../../../test/structureTestFixtures';
import type { StructureStageHubSummary, StructureView } from '../../../types';
import { scheduleStructureRefresh } from '../shared/structureInvalidation';
import { EditSkeletonDialog } from './StructureGraphDialogs';

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  return {
    ...actual,
    rebuildStageStructure: vi.fn(),
    replaceCupShape: vi.fn(),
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

const stageId = 'stage-cup-draft';
const competitionId = 'comp-cup-draft';
const phaseName = 'Bracket';

const cupStage = {
  stageId,
  name: phaseName,
  status: 'Draft',
  formatKind: 'Cup',
  matchCount: 0,
  slotCount: 16,
  cupShape: {
    firstRoundConfrontations: 8,
    roundCount: 3,
    thirdPlace: false,
  },
} as StructureStageHubSummary;

const data = {
  competitionId,
  name: 'Cup',
  status: 'Draft',
  participants: { activeCount: 0, occupyingCount: 0, entries: [] },
  format: {
    kind: 'Cup',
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
    groupCount: 0,
    roundCount: 0,
    matchdayCount: 0,
    slotCount: 16,
    hasDrawRules: false,
    numberOfPots: null,
    matchGenerationFormat: 'SingleRoundRobin',
  },
  actions: [],
  readiness: structureReadiness(),
  stages: [cupStage],
} as StructureView;

function renderDialog(onClose = vi.fn()) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  render(
    <QueryClientProvider client={queryClient}>
      <EditSkeletonDialog data={data} stage={cupStage} open onClose={onClose} />
    </QueryClientProvider>,
  );
  return onClose;
}

describe('EditSkeletonDialog draft cup size', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en');
    vi.mocked(rebuildStageStructure).mockResolvedValue({
      structure: data,
      impact: {
        clearedMatchdays: 0,
        clearedGroups: 0,
        clearedRounds: 0,
        clearedSlots: 0,
        clearedDirectAssignments: 0,
        clearedCompositionEntries: 0,
        clearedDrawRules: false,
        clearedSwissSettings: false,
        removedQualificationPaths: 0,
        removedProgressionPaths: 0,
      },
    });
    vi.mocked(replaceCupShape).mockResolvedValue(undefined);
  });

  afterEach(() => {
    vi.clearAllMocks();
  });

  it('keeps first-round team tiles editable in draft cup-shape edit', () => {
    renderDialog();

    const teamGroup = screen.getByRole('radiogroup', {
      name: enStructure.cupShape.firstRoundTeamCount,
    });
    const enabledRadios = within(teamGroup)
      .getAllByRole('radio')
      .filter((radio) => !(radio as HTMLButtonElement).disabled);
    expect(enabledRadios.length).toBeGreaterThan(0);
    expect(
      screen.queryByText(enStructure.cupShape.firstRoundLockedHint),
    ).toBeNull();
  });

  it('rebuilds structure when first-round team count changes', async () => {
    const user = userEvent.setup();
    const onClose = renderDialog();

    const teamGroup = screen.getByRole('radiogroup', {
      name: enStructure.cupShape.firstRoundTeamCount,
    });
    const eightTeams = within(teamGroup).getByRole('radio', {
      name: /8 · 4 matches/,
    });
    await user.click(eightTeams);

    const rebuild = screen.getByRole('button', {
      name: enStructure.cupShape.rebuildSubmit,
    });
    expect(rebuild).toBeEnabled();
    await user.click(rebuild);

    await waitFor(() => {
      expect(rebuildStageStructure).toHaveBeenCalledWith(stageId, {
        format: 'Cup',
        stageName: null,
        firstRoundConfrontations: 4,
        roundCount: 3,
        thirdPlace: false,
        bracketSize: null,
        groupCount: null,
        participantsPerGroup: null,
        groupCapacities: null,
        swissRoundCount: null,
        swissTeamCount: null,
        matchGenerationFormat: null,
      });
    });
    expect(replaceCupShape).not.toHaveBeenCalled();
    expect(onClose).toHaveBeenCalled();
    expect(scheduleStructureRefresh).toHaveBeenCalled();
  });

  it('uses cup-shape replace when only round metadata changes', async () => {
    const user = userEvent.setup();
    renderDialog();

    const roundGroup = screen.getByRole('radiogroup', {
      name: enStructure.cupShape.roundCount,
    });
    const roundTwo = within(roundGroup)
      .getAllByRole('radio')
      .find((radio) => radio.getAttribute('aria-label') === '2');
    expect(roundTwo).toBeDefined();
    await user.click(roundTwo!);

    const save = screen.getByRole('button', {
      name: enStructure.cupShape.saveSubmit,
    });
    await user.click(save);

    await waitFor(() => {
      expect(replaceCupShape).toHaveBeenCalledWith(stageId, {
        roundCount: 2,
        thirdPlace: false,
      });
    });
    expect(rebuildStageStructure).not.toHaveBeenCalled();
  });
});
