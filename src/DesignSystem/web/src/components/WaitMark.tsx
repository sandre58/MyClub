import type { ReactNode } from 'react';

export type WaitSize = 'home' | 'page' | 'region';

/**
 * Page / region wait — the app's mark + orbiting ring, label centered under
 * the animation. Not a watermark: the mark is the wait signature.
 * Buttons keep `PendingLabel` (spinner): a raster mark does not scale into a control.
 *
 * `mark` is supplied by the application (its logo). Give it the
 * `ds-wait__mark` class so it is sized by the recipe.
 *
 * Sizes: `home` (largest) · `page` (workspace) · `region` (panel).
 */
export function WaitMark({
  children,
  mark,
  size = 'page',
}: {
  children: ReactNode;
  mark: ReactNode;
  size?: WaitSize;
}) {
  return (
    <p
      className={['ds-wait', `ds-wait--${size}`].join(' ')}
      role="status"
      aria-live="polite"
    >
      <span className="ds-wait__orbit">
        <span className="ds-wait__ring" aria-hidden="true" />
        {mark}
      </span>
      <span className="ds-wait__label">{children}</span>
    </p>
  );
}
