import type { ReactNode } from 'react';
import { useLinkRenderer } from './linkContext';

export type BackLinkProps = {
  to: string;
  children: ReactNode;
};

/** Drill-down navigation — left arrow + label. Uses the app link renderer. */
export function BackLink({ to, children }: BackLinkProps) {
  const renderLink = useLinkRenderer();

  return renderLink({
    to,
    className: 'ds-back-link',
    children: (
      <>
        <span aria-hidden="true">←</span>
        {children}
      </>
    ),
  });
}
