import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, renderHook, waitFor } from '@testing-library/react';
import type { ReactNode } from 'react';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import {
  applyProgressionOutcome,
  materializeMatches,
  prepareCompetition,
  prepareStage,
} from '../../api';
import { queryKeys } from '../../queryKeys';
import { overviewIds, overviewView } from '../../test/overviewFixtures';
import type { OverviewAction } from '../../types';
import { useOverviewActionRunner } from './useOverviewActionRunner';

vi.mock('../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../api')>();
  return {
    ...actual,
    applyProgressionOutcome: vi.fn(),
    materializeMatches: vi.fn(),
    prepareCompetition: vi.fn(),
    prepareStage: vi.fn(),
  };
});

const { competitionId, stageId } = overviewIds;

const structure = queryKeys.competitions.structure(competitionId);
const competitionReads = [
  structure,
  queryKeys.competitions.detail(competitionId),
  queryKeys.competitions.overview(competitionId),
  queryKeys.competitions.consultation(competitionId),
  queryKeys.competitions.attention(competitionId),
  queryKeys.competitions.matchHub(competitionId),
];
const stage = queryKeys.stages.detail(stageId);
const schematic = queryKeys.stages.schematic(stageId);
const match = queryKeys.matches.detail('match-1');
const stageMatches = queryKeys.matches.byStage(stageId);
const otherStageMatches = queryKeys.matches.byStage('other-stage');
const everyRead = [
  ...competitionReads,
  stage,
  schematic,
  match,
  stageMatches,
  otherStageMatches,
];

async function run(code: string) {
  const queryClient = new QueryClient();
  for (const queryKey of everyRead) {
    queryClient.setQueryData(queryKey, {});
  }
  const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={queryClient}>
      <MemoryRouter>{children}</MemoryRouter>
    </QueryClientProvider>
  );
  const { result } = renderHook(() => useOverviewActionRunner(overviewView()), {
    wrapper,
  });
  const action: OverviewAction = {
    code,
    guaranteed: false,
    stageId,
    fixtureId: 'fixture-1',
  };

  act(() => result.current.onActionClick(action));
  await waitFor(() => {
    const { isSuccess, isError } = result.current.mutation;
    expect(isSuccess || isError).toBe(true);
    expect(result.current.activeKey).toBeNull();
  });

  return everyRead.filter(
    (queryKey) => queryClient.getQueryState(queryKey)?.isInvalidated,
  );
}

const only = (...refreshed: (readonly string[])[]) =>
  everyRead.filter((queryKey) => refreshed.includes(queryKey));

describe('useOverviewActionRunner invalidation', () => {
  beforeEach(() => {
    vi.resetAllMocks();
  });

  it('refreshes competition and match reads after a command', async () => {
    const refreshed = await run('PrepareCompetition');

    expect(prepareCompetition).toHaveBeenCalledWith(competitionId);
    expect(refreshed).toEqual(
      only(...competitionReads, match, stageMatches, otherStageMatches),
    );
  });

  it('also refreshes stage reads after a stage command', async () => {
    const refreshed = await run('PrepareStage');

    expect(prepareStage).toHaveBeenCalledWith(stageId);
    expect(refreshed).toEqual(everyRead);
  });

  it('refreshes only the match list of the materialized stage', async () => {
    vi.mocked(materializeMatches).mockResolvedValue({
      createdCount: 2,
      attachedMatchIds: [],
      alreadyComplete: false,
    } as never);

    const refreshed = await run('MaterializeMatches');

    expect(refreshed).toEqual(
      only(...competitionReads, stage, schematic, stageMatches),
    );
  });

  it('also refreshes stage reads after a progression', async () => {
    const refreshed = await run('ApplyProgression');

    expect(applyProgressionOutcome).toHaveBeenCalledWith(stageId, 'fixture-1');
    expect(refreshed).toEqual(everyRead);
  });

  it('refreshes the whole graph when a progression fails', async () => {
    vi.mocked(applyProgressionOutcome).mockRejectedValue(new Error('conflict'));

    const refreshed = await run('ApplyProgression');

    expect(refreshed).toEqual(everyRead);
  });

  it('refreshes nothing when another command fails', async () => {
    vi.mocked(prepareStage).mockRejectedValue(new Error('conflict'));

    const refreshed = await run('PrepareStage');

    expect(refreshed).toEqual([]);
  });
});
