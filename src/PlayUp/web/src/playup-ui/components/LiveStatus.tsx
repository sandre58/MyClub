import type { ReactNode } from 'react';

/** Live minute / match indicator — pulse dot + label. */
export function LiveStatus({ children }: { children: ReactNode }) {
  return (
    <span className="pu-status-live">
      <span className="pu-live-dot" aria-hidden="true" />
      {children}
    </span>
  );
}
