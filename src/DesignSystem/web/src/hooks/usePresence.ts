import { useEffect, useState } from 'react';
import { DS_MOTION_EXIT_MS } from '../motion';

export type PresenceState = 'open' | 'closed';

/**
 * Keep a surface mounted through its exit transition.
 * `present` stays true until `closed` has had time to animate out.
 */
export function usePresence(
  open: boolean,
  exitMs = DS_MOTION_EXIT_MS,
): { present: boolean; state: PresenceState } {
  const [present, setPresent] = useState(open);
  const [state, setState] = useState<PresenceState>(open ? 'open' : 'closed');
  const [prevOpen, setPrevOpen] = useState(open);

  if (open !== prevOpen) {
    setPrevOpen(open);
    if (open) {
      setPresent(true);
    } else {
      setState('closed');
    }
  }

  useEffect(() => {
    if (!open) {
      return;
    }

    const frame = window.requestAnimationFrame(() => {
      window.requestAnimationFrame(() => {
        setState('open');
      });
    });
    return () => window.cancelAnimationFrame(frame);
  }, [open]);

  useEffect(() => {
    if (open || !present) {
      return;
    }

    const timeout = window.setTimeout(() => {
      setPresent(false);
    }, exitMs);

    return () => window.clearTimeout(timeout);
  }, [open, present, exitMs]);

  return { present, state };
}
