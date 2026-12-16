import type { ReactNode } from 'react';
import { LinkContext, type DsLinkRenderer } from './linkContext';

/** Supplies the application's link rendering to design-system components. */
export function LinkProvider({
  renderLink,
  children,
}: {
  renderLink: DsLinkRenderer;
  children: ReactNode;
}) {
  return (
    <LinkContext.Provider value={renderLink}>{children}</LinkContext.Provider>
  );
}
