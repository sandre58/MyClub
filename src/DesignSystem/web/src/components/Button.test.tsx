import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { Button, type ButtonVariant } from './Button';
import { buildButtonClassName } from './buttonClassName';
import { configureLinkRenderer, renderAnchorLink } from './linkContext';

afterEach(() => {
  configureLinkRenderer(renderAnchorLink);
});

describe('buildButtonClassName', () => {
  it('maps variants, sizes and icon-only modifiers', () => {
    expect(
      buildButtonClassName({ variant: 'primary', className: 'teams__add' }),
    ).toBe('ds-btn ds-btn--primary teams__add');
    expect(buildButtonClassName({ variant: 'secondary', size: 'sm' })).toBe(
      'ds-btn ds-btn--secondary ds-btn--sm',
    );
    expect(buildButtonClassName({ variant: 'secondary', size: 'xs' })).toBe(
      'ds-btn ds-btn--secondary ds-btn--xs',
    );
    expect(
      buildButtonClassName({
        variant: 'ghost',
        iconOnly: true,
        iconDensity: 'compact',
        iconTone: 'affirm',
      }),
    ).toBe(
      'ds-btn ds-btn--ghost ds-icon-button ds-icon-button--compact ds-icon-button--affirm',
    );
  });
});

describe('Button', () => {
  it('renders a text button with a leading icon', () => {
    render(
      <Button variant="primary" icon={<span data-testid="leading" />}>
        Save
      </Button>,
    );

    const button = screen.getByRole('button', { name: 'Save' });
    expect(button).toHaveClass('ds-btn', 'ds-btn--primary');
    expect(button.querySelector('[data-testid="leading"]')).not.toBeNull();
    expect(button.querySelector('.ds-spinner')).toBeNull();
  });

  it('covers action variants', () => {
    const variants: ButtonVariant[] = [
      'primary',
      'secondary',
      'ghost',
      'destructive',
      'attention',
    ];
    const { rerender } = render(<Button variant="primary">Go</Button>);
    for (const variant of variants) {
      rerender(<Button variant={variant}>Go</Button>);
      expect(screen.getByRole('button', { name: 'Go' })).toHaveClass(
        `ds-btn--${variant}`,
      );
    }
  });

  it('requires an accessible name for icon-only buttons', async () => {
    const user = userEvent.setup();
    const onClick = vi.fn();
    render(
      <Button
        variant="ghost"
        iconOnly
        iconDensity="compact"
        aria-label="Edit"
        onClick={onClick}
      >
        <span data-testid="glyph" />
      </Button>,
    );

    const button = screen.getByRole('button', { name: 'Edit' });
    expect(button).toHaveClass('ds-icon-button', 'ds-icon-button--compact');
    expect(screen.getByTestId('glyph')).toBeInTheDocument();
    await user.click(button);
    expect(onClick).toHaveBeenCalledTimes(1);
  });

  it('shows pending state with spinner, disabled control and aria-busy', () => {
    render(
      <Button variant="primary" pending pendingLabel="Saving…">
        Save
      </Button>,
    );

    const button = screen.getByRole('button', { name: 'Saving…' });
    expect(button).toBeDisabled();
    expect(button).toHaveAttribute('aria-busy', 'true');
    expect(button.querySelector('.ds-spinner')).not.toBeNull();
  });

  it('defaults pending copy to children', () => {
    render(
      <Button variant="primary" pending>
        Save
      </Button>,
    );

    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled();
  });

  it('renders navigation through the configured link renderer', () => {
    configureLinkRenderer(
      ({ to, className, children, 'aria-label': ariaLabel }) => (
        <a
          data-testid="router-link"
          href={to}
          className={className}
          aria-label={ariaLabel}
        >
          {children}
        </a>
      ),
    );

    render(
      <Button variant="secondary" to="/teams">
        Teams
      </Button>,
    );

    const link = screen.getByTestId('router-link');
    expect(link).toHaveAttribute('href', '/teams');
    expect(link).toHaveClass('ds-btn', 'ds-btn--secondary');
    expect(link).toHaveTextContent('Teams');
  });

  it('forwards aria-label on icon-only navigation buttons', () => {
    configureLinkRenderer(
      ({ to, className, children, 'aria-label': ariaLabel }) => (
        <a
          data-testid="router-link"
          href={to}
          className={className}
          aria-label={ariaLabel}
        >
          {children}
        </a>
      ),
    );

    render(
      <Button
        variant="ghost"
        to="/upstream"
        iconOnly
        iconDensity="xs"
        aria-label="Go upstream"
        icon={<span data-testid="glyph" />}
      />,
    );

    const link = screen.getByRole('link', { name: 'Go upstream' });
    expect(link).toHaveAttribute('href', '/upstream');
    expect(screen.getByTestId('glyph')).toBeInTheDocument();
  });

  it('falls back to a disabled button when a link target is pending', () => {
    render(
      <Button variant="primary" to="/teams" pending>
        Teams
      </Button>,
    );

    expect(screen.getByRole('button', { name: 'Teams' })).toBeDisabled();
    expect(screen.queryByRole('link')).toBeNull();
  });
});
