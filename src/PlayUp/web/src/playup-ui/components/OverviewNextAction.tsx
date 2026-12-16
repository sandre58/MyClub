import type { ReactNode } from 'react';
import { PanelHead } from '../../design-system/components/PanelHead';

/**
 * Next action — title/why + primary CTA.
 * Lab: `eyebrow` inside body. Product: `heading` via PanelHead (tests).
 */
export function OverviewNextAction({
  eyebrow,
  title,
  why,
  action,
  heading,
  headingId,
  icon,
  className,
}: {
  eyebrow?: string;
  title: string;
  why?: string;
  action?: ReactNode;
  heading?: string;
  headingId?: string;
  icon?: ReactNode;
  className?: string;
}) {
  const classes = ['ds-panel', 'pu-overview-next-action', className]
    .filter(Boolean)
    .join(' ');

  return (
    <section className={classes} aria-labelledby={headingId}>
      {heading ? (
        <PanelHead id={headingId} title={heading} icon={icon} />
      ) : null}
      <div className="pu-overview-next-action__body">
        {!heading && eyebrow ? (
          <span className="ds-eyebrow">{eyebrow}</span>
        ) : null}
        <span className="pu-overview-next-action__title">{title}</span>
        {why ? (
          <span className="pu-overview-next-action__why">{why}</span>
        ) : null}
      </div>
      {action}
    </section>
  );
}
