import { Link } from 'react-router-dom';
import type { DsLinkRenderer } from '@myclub/design-system';

/** Play'Up wiring: design-system links navigate with react-router. */
export const renderRouterLink: DsLinkRenderer = ({
  to,
  className,
  children,
  'aria-label': ariaLabel,
}) => (
  <Link className={className} to={to} aria-label={ariaLabel}>
    {children}
  </Link>
);
