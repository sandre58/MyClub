import { useState } from 'react';

/**
 * Run `reset` once when `visible` flips from true to false (exit unmount path).
 */
export function useResetWhenHidden(visible: boolean, reset: () => void): void {
  const [prevVisible, setPrevVisible] = useState(visible);

  if (visible !== prevVisible) {
    if (!visible) {
      reset();
    }
    setPrevVisible(visible);
  }
}
