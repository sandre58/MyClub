import { QueryClient, QueryObserver } from '@tanstack/react-query';
import { describe, expect, it, vi } from 'vitest';

import { invalidateStructureQueries } from './pages/structure/shared/structureInvalidation';
import { patchStageNameOptimistic } from './pages/structure/shared/structureQueryCache';
import { queryKeys } from './queryKeys';

const competitionId = 'competition';
const stageId = 'stage';

/** Mounted read, so invalidation refetches it. */
async function observe(client: QueryClient, queryKey: readonly unknown[]) {
  const queryFn = vi.fn().mockResolvedValue({ stages: [] });
  new QueryObserver(client, { queryKey, queryFn }).subscribe(() => undefined);
  await vi.waitFor(() => expect(client.getQueryData(queryKey)).toBeDefined());
  queryFn.mockClear();
  return queryFn;
}

describe('one change, one read per query', () => {
  it('after a lifecycle action', async () => {
    const client = new QueryClient();
    const reads = await Promise.all(
      [
        queryKeys.competitions.detail(competitionId),
        queryKeys.competitions.structure(competitionId),
        queryKeys.competitions.overview(competitionId),
        queryKeys.competitions.attention(competitionId),
        queryKeys.stages.detail(stageId),
        queryKeys.stages.schematic(stageId),
      ].map((queryKey) => observe(client, queryKey)),
    );

    await invalidateStructureQueries(
      client,
      competitionId,
      ['hubStageShell', 'competitionReads'],
      { stageId },
    );

    reads.forEach((read) => expect(read).toHaveBeenCalledTimes(1));
  });

  it('after renaming a phase', async () => {
    const client = new QueryClient();
    const read = await observe(
      client,
      queryKeys.competitions.structure(competitionId),
    );

    patchStageNameOptimistic(client, competitionId, stageId, 'New name');
    await vi.waitFor(() => expect(client.isFetching()).toBe(0));

    expect(read).toHaveBeenCalledTimes(1);
  });
});
