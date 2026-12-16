import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { LinkProvider } from '../design-system/components/LinkProvider';
import type { DsLinkRenderer } from '../design-system/components/linkContext';

const renderRouterLink: DsLinkRenderer = ({ to, className, children }) => (
  <Link className={className} to={to}>
    {children}
  </Link>
);

/** Play'Up wiring: design-system links navigate with react-router. */
export function RouterLinkProvider({ children }: { children: ReactNode }) {
  return <LinkProvider renderLink={renderRouterLink}>{children}</LinkProvider>;
}
