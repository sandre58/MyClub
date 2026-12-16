import {
  createContext,
  createElement,
  useContext,
  type ReactNode,
} from 'react';

/**
 * Navigation link used by design-system components (TextLink…).
 * The design system does not depend on a router: each application provides
 * how to render a link through `LinkProvider` (e.g. a react-router adapter).
 * Without a provider, a plain `<a href>` is rendered.
 */
export type DsLinkProps = {
  to: string;
  className?: string;
  children: ReactNode;
};

export type DsLinkRenderer = (props: DsLinkProps) => ReactNode;

export const renderAnchorLink: DsLinkRenderer = ({ to, className, children }) =>
  createElement('a', { className, href: to }, children);

export const LinkContext = createContext<DsLinkRenderer>(renderAnchorLink);

export function useLinkRenderer(): DsLinkRenderer {
  return useContext(LinkContext);
}
