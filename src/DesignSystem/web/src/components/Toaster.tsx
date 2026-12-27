import { useEffect, useRef, useState, useSyncExternalStore } from 'react';
import { createPortal } from 'react-dom';
import { ToastToneIcon } from '../icons/toastIcons';
import { CloseIcon } from '../icons/coreIcons';
import { DS_MOTION_EXIT_MS } from '../motion';
import {
  dismissToast,
  getToastsServerSnapshot,
  getToastsSnapshot,
  subscribeToasts,
  TOAST_DURATION_MS,
  type ToastItem,
} from '../stores/toastStore';
import { useDesignSystemLabels } from '../labels';
import { Tooltip } from './Tooltip';

export type ToasterProps = {
  /** Accessible name for the dismiss control. */
  closeLabel?: string;
};

/**
 * Toast host — mount from ShellMain or the Design Lab board; portals to `document.body`.
 * Bottom-end stack; viewport-fixed above Dialog (z-40). Does not steal focus.
 * Soft fill (~16% tone), no border; tone icon + 2px progress (pauses on hover or focus; shrinks left).
 */
export function Toaster({ closeLabel }: ToasterProps) {
  const dsLabels = useDesignSystemLabels();
  const resolvedCloseLabel = closeLabel ?? dsLabels.close;
  const toasts = useSyncExternalStore(
    subscribeToasts,
    getToastsSnapshot,
    getToastsServerSnapshot,
  );

  if (toasts.length === 0) {
    return null;
  }

  const toasterTree = (
    <div className="ds-toaster" aria-label={dsLabels.notificationsRegion}>
      {toasts.map((toast) => (
        <ToastView
          key={toast.id}
          toast={toast}
          closeLabel={resolvedCloseLabel}
        />
      ))}
    </div>
  );

  if (typeof document === 'undefined') {
    return null;
  }

  return createPortal(toasterTree, document.body);
}

function ToastView({
  toast,
  closeLabel,
}: {
  toast: ToastItem;
  closeLabel: string;
}) {
  const [open, setOpen] = useState(false);
  const [leaving, setLeaving] = useState(false);
  const [paused, setPaused] = useState(false);
  const rootRef = useRef<HTMLDivElement>(null);
  const remainingRef = useRef(TOAST_DURATION_MS[toast.tone]);
  const startedAtRef = useRef(0);
  const timerRef = useRef<number | null>(null);
  const leavingRef = useRef(false);
  const pauseReasonsRef = useRef({ hover: false, focus: false });

  useEffect(() => {
    function clearTimer() {
      if (timerRef.current != null) {
        window.clearTimeout(timerRef.current);
        timerRef.current = null;
      }
    }

    function beginLeave() {
      if (leavingRef.current) {
        return;
      }
      leavingRef.current = true;
      clearTimer();
      pauseReasonsRef.current = { hover: false, focus: false };
      setPaused(false);
      setLeaving(true);
      setOpen(false);
    }

    function scheduleDismiss(delay: number) {
      clearTimer();
      if (delay <= 0) {
        beginLeave();
        return;
      }
      startedAtRef.current = Date.now();
      timerRef.current = window.setTimeout(() => {
        timerRef.current = null;
        beginLeave();
      }, delay);
    }

    function isPausedByInteraction() {
      const { hover, focus } = pauseReasonsRef.current;
      return hover || focus;
    }

    function setPauseReason(reason: 'hover' | 'focus', active: boolean) {
      const wasPaused = isPausedByInteraction();
      pauseReasonsRef.current[reason] = active;
      const isPaused = isPausedByInteraction();

      if (isPaused && !wasPaused) {
        setPaused(true);
        if (timerRef.current != null) {
          const elapsed = Date.now() - startedAtRef.current;
          remainingRef.current = Math.max(0, remainingRef.current - elapsed);
          clearTimer();
        }
      } else if (!isPaused && wasPaused) {
        setPaused(false);
        if (!leavingRef.current) {
          scheduleDismiss(remainingRef.current);
        }
      } else {
        setPaused(isPaused);
      }
    }

    const frame = requestAnimationFrame(() => {
      requestAnimationFrame(() => setOpen(true));
    });
    scheduleDismiss(remainingRef.current);

    const node = rootRef.current;

    function onEnter() {
      setPauseReason('hover', true);
    }

    function onLeaveHover() {
      setPauseReason('hover', false);
    }

    function onFocusIn() {
      setPauseReason('focus', true);
    }

    function onFocusOut(event: FocusEvent) {
      const related = event.relatedTarget;
      if (related instanceof Node && node?.contains(related)) {
        return;
      }
      setPauseReason('focus', false);
    }

    node?.addEventListener('mouseenter', onEnter);
    node?.addEventListener('mouseleave', onLeaveHover);
    node?.addEventListener('focusin', onFocusIn);
    node?.addEventListener('focusout', onFocusOut);

    return () => {
      cancelAnimationFrame(frame);
      clearTimer();
      node?.removeEventListener('mouseenter', onEnter);
      node?.removeEventListener('mouseleave', onLeaveHover);
      node?.removeEventListener('focusin', onFocusIn);
      node?.removeEventListener('focusout', onFocusOut);
    };
  }, [toast.id]);

  useEffect(() => {
    if (!leaving) {
      return;
    }
    const timeout = window.setTimeout(() => {
      dismissToast(toast.id);
    }, DS_MOTION_EXIT_MS);
    return () => window.clearTimeout(timeout);
  }, [leaving, toast.id]);

  return (
    <div
      ref={rootRef}
      className="ds-toast"
      data-tone={toast.tone}
      data-open={open ? 'true' : 'false'}
      data-paused={paused ? 'true' : 'false'}
      role={toast.tone === 'error' ? 'alert' : 'status'}
      aria-live={toast.tone === 'error' ? 'assertive' : 'polite'}
    >
      <div className="ds-toast__body">
        <span className="ds-toast__icon" aria-hidden="true">
          <ToastToneIcon tone={toast.tone} size="md" />
        </span>
        <p className="ds-toast__message">{toast.message}</p>
        <Tooltip content={closeLabel}>
          <button
            type="button"
            className="ds-btn ds-btn--ghost ds-icon-button ds-toast__close"
            aria-label={closeLabel}
            onClick={() => {
              if (leavingRef.current) {
                return;
              }
              leavingRef.current = true;
              if (timerRef.current != null) {
                window.clearTimeout(timerRef.current);
                timerRef.current = null;
              }
              setPaused(false);
              setLeaving(true);
              setOpen(false);
            }}
          >
            <CloseIcon size="sm" aria-hidden="true" />
          </button>
        </Tooltip>
      </div>
      <div className="ds-toast__progress" aria-hidden="true" />
    </div>
  );
}
