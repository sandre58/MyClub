import { act, renderHook } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { ApiError } from '../api';
import { isContentStale, useServerDraft } from './useServerDraft';

type Props = { open: boolean; serverKey: string; dirty: boolean };

function renderDraft(initial: Partial<Props> = {}) {
  const hydrate = vi.fn();
  const hook = renderHook(
    ({ open, serverKey, dirty }: Props) =>
      useServerDraft(open, serverKey, dirty, hydrate),
    {
      initialProps: {
        open: true,
        serverKey: 'v1',
        dirty: false,
        ...initial,
      },
    },
  );
  return { hydrate, ...hook };
}

describe('useServerDraft', () => {
  it('follows a server change while the draft is unchanged', () => {
    const { hydrate, rerender } = renderDraft();

    rerender({ open: true, serverKey: 'v2', dirty: false });

    expect(hydrate).toHaveBeenCalledTimes(2);
  });

  it('keeps a typed draft when the server content changes', () => {
    const { hydrate, rerender } = renderDraft();

    rerender({ open: true, serverKey: 'v1', dirty: true });
    rerender({ open: true, serverKey: 'v2', dirty: true });

    expect(hydrate).toHaveBeenCalledTimes(1);
  });

  it('replaces a typed draft once reload is asked', () => {
    const { hydrate, rerender, result } = renderDraft();
    rerender({ open: true, serverKey: 'v2', dirty: true });

    act(() => {
      result.current();
    });

    expect(hydrate).toHaveBeenCalledTimes(2);
  });

  it('hydrates again on the next opening', () => {
    const { hydrate, rerender } = renderDraft();

    rerender({ open: false, serverKey: 'v1', dirty: false });
    rerender({ open: true, serverKey: 'v1', dirty: false });

    expect(hydrate).toHaveBeenCalledTimes(2);
  });

  it('recognises only the stale content refusal', () => {
    const refusal = (code: string) =>
      new ApiError(409, 'Conflict', undefined, code);

    expect(isContentStale(refusal('Application.ContentStale'))).toBe(true);
    expect(isContentStale(refusal('Stage.StructureLocked'))).toBe(false);
    expect(isContentStale(new Error('offline'))).toBe(false);
  });
});
