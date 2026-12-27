import type { ReactNode } from 'react';

export type EmptyStateVariant = 'default' | 'idle';
export type EmptyStateSize = 'compact' | 'default' | 'comfortable';
export type EmptyStateIconSize = 'sm' | 'md' | 'lg';

export type EmptyStateProps = {
  title?: string;
  /** Secondary guidance below the title (idle regions). */
  hint?: ReactNode;
  children?: ReactNode;
  action?: ReactNode;
  icon?: ReactNode;
  /** When true, the icon slot is exposed to assistive tech (e.g. primary CTA). */
  iconAccessible?: boolean;
  variant?: EmptyStateVariant;
  /** `compact` for inset sub-regions; `comfortable` for larger idle zones. */
  size?: EmptyStateSize;
  /** Icon scale in the icon slot (`sm` / `md` / `lg`). Defaults to `sm` when `size="compact"`. */
  iconSize?: EmptyStateIconSize;
};

/**
 * Empty lists are product states, not blanks: say what is missing and,
 * when the Host exposes one, what the organizer can do next.
 * variant="idle" — centered icon + title + body (drawer / region empty).
 * size="compact" — inline, low vertical footprint (nested rails / tiles).
 */
export function EmptyState({
  title,
  hint,
  children,
  action,
  icon,
  iconAccessible = false,
  variant = 'default',
  size = 'default',
  iconSize,
}: EmptyStateProps) {
  const resolvedIconSize = iconSize ?? (size === 'compact' ? 'sm' : undefined);

  const classes = [
    'ds-empty',
    variant === 'idle' ? 'ds-empty--idle' : null,
    size === 'compact' ? 'ds-empty--compact' : null,
    size === 'comfortable' ? 'ds-empty--comfortable' : null,
  ]
    .filter(Boolean)
    .join(' ');

  const iconClassName = [
    'ds-empty__icon',
    resolvedIconSize ? `ds-empty__icon--${resolvedIconSize}` : null,
  ]
    .filter(Boolean)
    .join(' ');

  const copy = (
    <>
      {title ? <p className="ds-empty__title">{title}</p> : null}
      {hint ? <p className="ds-empty__hint">{hint}</p> : null}
      {children ? <p className="ds-empty__body">{children}</p> : null}
      {action ? <div className="ds-empty__actions">{action}</div> : null}
    </>
  );

  return (
    <div className={classes}>
      {icon ? (
        <span
          className={iconClassName}
          aria-hidden={iconAccessible ? undefined : true}
        >
          {icon}
        </span>
      ) : null}
      {size === 'compact' ? <div className="ds-empty__copy">{copy}</div> : copy}
    </div>
  );
}
