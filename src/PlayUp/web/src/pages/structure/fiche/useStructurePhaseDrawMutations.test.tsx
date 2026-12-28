import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, renderHook, waitFor } from '@testing-library/react';
import type { ReactNode } from 'react';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { releaseDrawAlignedPlacements } from '../../../api';
import { scheduleStructureRefresh } from '../shared/structureInvalidation';
import { useStructurePhaseDrawMutations } from './useStructurePhaseDrawMutations';

vi.mock('../../../api', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../../../api')>()),
  releaseDrawAlignedPlacements: vi.fn(),
}));
vi.mock('../shared/structureInvalidation', () => ({
  scheduleStructureRefresh: vi.fn(),
}));

describe('useStructurePhaseDrawMutations', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('refreshes the phase the mutation started on, not the one now selected', async () => {
    let resolve!: (value: { releasedCount: number }) => void;
    vi.mocked(releaseDrawAlignedPlacements).mockReturnValue(
      new Promise((done) => {
        resolve = done as typeof resolve;
      }) as ReturnType<typeof releaseDrawAlignedPlacements>,
    );
    const client = new QueryClient();
    const { result, rerender } = renderHook(
      ({ stageId }) =>
        useStructurePhaseDrawMutations({
          competitionId: 'comp-1',
          stageId,
          onDeactivated: () => {},
          onReleased: () => {},
          onRedone: () => {},
        }),
      {
        initialProps: { stageId: 'stage-a' },
        wrapper: ({ children }: { children: ReactNode }) => (
          <QueryClientProvider client={client}>{children}</QueryClientProvider>
        ),
      },
    );

    act(() => result.current.releaseMutation.mutate('draw-1'));
    await waitFor(() =>
      expect(releaseDrawAlignedPlacements).toHaveBeenCalledWith(
        'stage-a',
        'draw-1',
      ),
    );
    rerender({ stageId: 'stage-b' });
    await act(async () => resolve({ releasedCount: 1 }));

    await waitFor(() =>
      expect(scheduleStructureRefresh).toHaveBeenCalledWith(
        client,
        'comp-1',
        ['hubStageShell'],
        { stageId: 'stage-a' },
      ),
    );
  });

  it('refreshes competition and match reads after a release', async () => {
    vi.mocked(releaseDrawAlignedPlacements).mockResolvedValue({
      releasedCount: 1,
      skippedCount: 0,
    });
    const client = new QueryClient();
    const { result } = renderHook(
      () =>
        useStructurePhaseDrawMutations({
          competitionId: 'comp-1',
          stageId: 'stage-a',
          onDeactivated: () => {},
          onReleased: () => {},
          onRedone: () => {},
        }),
      {
        wrapper: ({ children }: { children: ReactNode }) => (
          <QueryClientProvider client={client}>{children}</QueryClientProvider>
        ),
      },
    );

    act(() => result.current.releaseMutation.mutate('draw-1'));

    await waitFor(() =>
      expect(scheduleStructureRefresh).toHaveBeenCalledWith(client, 'comp-1', [
        'competitionReads',
        'matchReads',
      ]),
    );
  });
});
