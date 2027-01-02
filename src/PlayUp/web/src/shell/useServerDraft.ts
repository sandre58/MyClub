import { useState } from 'react';
import { ApiError } from '../api';

/** True when a write was refused because its content changed since it was read. */
export function isContentStale(error: unknown): boolean {
  return error instanceof ApiError && error.code === 'Application.ContentStale';
}

/**
 * Hydrates a dialog draft from server content without discarding typed input: a
 * server change replaces the draft only while it is unchanged, or after the
 * returned `reload` is called once a save was refused.
 */
export function useServerDraft(
  open: boolean,
  serverKey: string,
  dirty: boolean,
  hydrate: () => void,
): () => void {
  const [appliedKey, setAppliedKey] = useState<string | null>(null);

  if (!open) {
    if (appliedKey !== null) {
      setAppliedKey(null);
    }
  } else if (appliedKey === null || (!dirty && appliedKey !== serverKey)) {
    setAppliedKey(serverKey);
    hydrate();
  }

  return () => setAppliedKey(null);
}
