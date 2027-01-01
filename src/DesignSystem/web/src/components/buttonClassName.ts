export type ButtonVariant =
  'primary' | 'secondary' | 'ghost' | 'destructive' | 'attention';

export type ButtonSize = 'default' | 'sm' | 'xs';

/** Visual density for {@link Button} `iconOnly` controls (toolbar hit targets). */
export type ButtonIconDensity = 'default' | 'compact' | 'xs';

/** Commit-pair tones on compact ghost icon buttons (inline rename, etc.). */
export type ButtonIconTone = 'affirm' | 'dismiss';

export type ButtonClassOptions = {
  variant?: ButtonVariant;
  size?: ButtonSize;
  iconOnly?: boolean;
  iconDensity?: ButtonIconDensity;
  iconTone?: ButtonIconTone;
  className?: string;
};

export function buildButtonClassName({
  variant,
  size = 'default',
  iconOnly = false,
  iconDensity = 'default',
  iconTone,
  className = '',
}: ButtonClassOptions): string {
  return [
    'ds-btn',
    variant ? `ds-btn--${variant}` : null,
    size === 'sm' ? 'ds-btn--sm' : null,
    size === 'xs' ? 'ds-btn--xs' : null,
    iconOnly ? 'ds-icon-button' : null,
    iconOnly && iconDensity === 'compact' ? 'ds-icon-button--compact' : null,
    iconOnly && iconDensity === 'xs' ? 'ds-icon-button--xs' : null,
    iconTone === 'affirm' ? 'ds-icon-button--affirm' : null,
    iconTone === 'dismiss' ? 'ds-icon-button--dismiss' : null,
    className,
  ]
    .filter(Boolean)
    .join(' ');
}
