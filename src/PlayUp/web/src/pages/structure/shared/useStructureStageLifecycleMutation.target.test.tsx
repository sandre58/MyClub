import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, renderHook, waitFor } from '@testing-library/react';
import type { ReactNode } from 'react';
import { describe, expect, it, vi } from 'vitest';

import { startStage } from '../../../api';
import { queryKeys } from '../../../queryKeys';
import { useStructureStageLifecycleMutation } from './useStructureStageLifecycleMutation';

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  return { ...actual, startStage: vi.fn() };
});

describe('useStructureStageLifecycleMutation target', () => {
  it('refreshes the phase the action was started on', async () => {
    let finish: () => void = () => undefined;
    vi.mocked(startStage).mockImplementation(
      () =>
        new Promise<void>((resolve) => {
          finish = resolve;
        }),
    );
    const client = new QueryClient();
    const spy = vi.spyOn(client, 'invalidateQueries');
    const { result, rerender } = renderHook(
      ({ stageId }) =>
        useStructureStageLifecycleMutation('competition', stageId),
      {
        initialProps: { stageId: 'first' },
        wrapper: ({ children }: { children: ReactNode }) => (
          <QueryClientProvider client={client}>{children}</QueryClientProvider>
        ),
      },
    );

    act(() => result.current.mutate('StartStage'));
    await waitFor(() => expect(startStage).toHaveBeenCalledWith('first'));
    rerender({ stageId: 'second' });
    act(() => finish());

    await waitFor(() =>
      expect(spy).toHaveBeenCalledWith(
        expect.objectContaining({
          queryKey: queryKeys.stages.detail('first'),
        }),
      ),
    );
    expect(spy).not.toHaveBeenCalledWith(
      expect.objectContaining({ queryKey: queryKeys.stages.detail('second') }),
    );
  });
});
