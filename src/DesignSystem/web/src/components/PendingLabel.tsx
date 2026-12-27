import type { ReactNode } from 'react';

export type PendingLabelProps = {
  children: ReactNode;
};

/** Inline spinner + label for pending mutations and short status lines. */
export function PendingLabel({ children }: PendingLabelProps) {
  return (
    <span className="ds-pending-label">
      <span className="ds-spinner ds-spinner--sm" aria-hidden="true" />
      <span className="ds-pending-label__text">{children}</span>
    </span>
  );
}
