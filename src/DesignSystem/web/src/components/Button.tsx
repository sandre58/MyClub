import type { ButtonHTMLAttributes, ReactNode } from 'react';
import {
  buildButtonClassName,
  type ButtonIconDensity,
  type ButtonIconTone,
  type ButtonSize,
  type ButtonVariant,
} from './buttonClassName';
import { useLinkRenderer } from './linkContext';

export type {
  ButtonIconDensity,
  ButtonIconTone,
  ButtonSize,
  ButtonVariant,
} from './buttonClassName';

type ButtonContentProps = {
  pending: boolean;
  pendingLabel?: ReactNode;
  icon?: ReactNode;
  iconOnly: boolean;
  children?: ReactNode;
};

function ButtonContent({
  pending,
  pendingLabel,
  icon,
  iconOnly,
  children,
}: ButtonContentProps) {
  if (pending) {
    return (
      <>
        <span className="ds-spinner" aria-hidden="true" />
        {pendingLabel ?? children}
      </>
    );
  }

  if (iconOnly) {
    return icon ?? children;
  }

  return (
    <>
      {icon}
      {children}
    </>
  );
}

type ButtonBaseProps = {
  variant?: ButtonVariant;
  size?: ButtonSize;
  /** Leading icon when the control shows a text label. */
  icon?: ReactNode;
  iconOnly?: boolean;
  iconDensity?: ButtonIconDensity;
  iconTone?: ButtonIconTone;
  /** Disables the control and shows a spinner ahead of the label. */
  pending?: boolean;
  /** Label while {@link pending}; defaults to `children`. */
  pendingLabel?: ReactNode;
  className?: string;
  children?: ReactNode;
  disabled?: boolean;
};

type ButtonAsButton = ButtonBaseProps &
  Omit<ButtonHTMLAttributes<HTMLButtonElement>, keyof ButtonBaseProps> & {
    to?: undefined;
    iconOnly?: false;
  };

type ButtonAsIconOnly = ButtonBaseProps &
  Omit<ButtonHTMLAttributes<HTMLButtonElement>, keyof ButtonBaseProps> & {
    to?: undefined;
    iconOnly: true;
    'aria-label': string;
  };

type ButtonAsLink = ButtonBaseProps & {
  to: string;
  type?: undefined;
  form?: undefined;
  formAction?: undefined;
  formEncType?: undefined;
  formMethod?: undefined;
  formNoValidate?: undefined;
  formTarget?: undefined;
  iconOnly?: false;
};

type ButtonAsIconOnlyLink = ButtonBaseProps & {
  to: string;
  type?: undefined;
  iconOnly: true;
  'aria-label': string;
};

export type ButtonProps =
  ButtonAsButton | ButtonAsIconOnly | ButtonAsLink | ButtonAsIconOnlyLink;

/**
 * Thin wrapper over `.ds-btn` foundations — variants, sizes, icons, pending.
 * Prefer this for new code; legacy pages may keep hand-authored classes until touched.
 *
 * Navigation: pass `to` to render through the app link renderer (`TextLink` uses the same hook).
 */
export function Button({
  variant,
  size = 'default',
  icon,
  iconOnly = false,
  iconDensity = 'default',
  iconTone,
  pending = false,
  pendingLabel,
  className = '',
  children,
  disabled = false,
  to,
  type,
  ...rest
}: ButtonProps) {
  const renderLink = useLinkRenderer();
  const locked = disabled || pending;
  const classes = buildButtonClassName({
    variant,
    size,
    iconOnly,
    iconDensity,
    iconTone,
    className,
  });
  const content = (
    <ButtonContent
      pending={pending}
      pendingLabel={pendingLabel}
      icon={icon}
      iconOnly={iconOnly}
    >
      {children}
    </ButtonContent>
  );

  if (to) {
    if (locked) {
      return (
        <button
          type="button"
          className={classes}
          disabled
          aria-busy={pending || undefined}
          {...rest}
        >
          {content}
        </button>
      );
    }

    return renderLink({
      to,
      className: classes,
      children: content,
      'aria-label':
        'aria-label' in rest && typeof rest['aria-label'] === 'string'
          ? rest['aria-label']
          : undefined,
    });
  }

  return (
    <button
      type={type ?? 'button'}
      className={classes}
      disabled={locked}
      aria-busy={pending || undefined}
      {...rest}
    >
      {content}
    </button>
  );
}
