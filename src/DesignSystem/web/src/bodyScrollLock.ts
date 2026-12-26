/**
 * Reference-counted `document.body` scroll lock for stacked overlays (Dialog, etc.).
 *
 * Each layer acquires on mount and releases on unmount. The inline `overflow`
 * saved before the first lock is restored only when the count returns to zero,
 * so nested dialogs do not leave the page stuck with `overflow: hidden`.
 */

let lockCount = 0;
let savedOverflow = '';

export function acquireBodyScrollLock(): () => void {
  if (lockCount === 0) {
    savedOverflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';
  }
  lockCount += 1;

  return () => {
    lockCount -= 1;
    if (lockCount <= 0) {
      lockCount = 0;
      document.body.style.overflow = savedOverflow;
    }
  };
}

/** @internal — tests only */
export function __resetBodyScrollLockForTests() {
  lockCount = 0;
  savedOverflow = '';
}

/** @internal — tests only */
export function __bodyScrollLockDepthForTests() {
  return lockCount;
}
