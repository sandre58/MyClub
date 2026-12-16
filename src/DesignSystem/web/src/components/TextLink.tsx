import type { ReactNode } from 'react';
import { ChevronRightIcon } from '../icons/coreIcons';
import { useLinkRenderer } from './linkContext';

/**
 * Cross-surface text CTA — label + trailing chevron.
 * Prefer over page-local overview/standings link clones.
 * Navigation goes through the app's link component (`LinkProvider`).
 */
export function TextLink({
  to,
  children,
  className,
  showArrow = true,
}: {
  to: string;
  children: ReactNode;
  className?: string;
  showArrow?: boolean;
}) {
  const renderLink = useLinkRenderer();
  const classes = ['ds-text-link', className].filter(Boolean).join(' ');

  return renderLink({
    to,
    className: classes,
    children: (
      <>
        <span>{children}</span>
        {showArrow ? (
          <span className="ds-text-link__arrow" aria-hidden="true">
            <ChevronRightIcon size="sm" />
          </span>
        ) : null}
      </>
    ),
  });
}
