import {
  createContext,
  createElement,
  useContext,
  type ReactNode,
} from 'react';

/**
 * Navigation link used by design-system components (TextLink…).
 * The design system does not depend on a router: each application says how
 * to render a link, once at startup with `configureLinkRenderer` (e.g. a
 * react-router adapter), or for a subtree with `LinkProvider`.
 * Without either, a plain `<a href>` is rendered.
 */
export type DsLinkProps = {
  to: string;
  className?: string;
  children: ReactNode;
  'aria-label'?: string;
};

export type DsLinkRenderer = (props: DsLinkProps) => ReactNode;

export const renderAnchorLink: DsLinkRenderer = ({
  to,
  className,
  children,
  'aria-label': ariaLabel,
}) =>
  createElement(
    'a',
    { className, href: to, 'aria-label': ariaLabel },
    children,
  );

let defaultLinkRenderer: DsLinkRenderer = renderAnchorLink;

/** Sets the app-wide link renderer. Call before the first render. */
export function configureLinkRenderer(renderer: DsLinkRenderer): void {
  defaultLinkRenderer = renderer;
}

export const LinkContext = createContext<DsLinkRenderer | null>(null);

export function useLinkRenderer(): DsLinkRenderer {
  return useContext(LinkContext) ?? defaultLinkRenderer;
}
