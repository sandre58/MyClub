import { render } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { Icon } from './Icon';

describe('Icon', () => {
  it('renders sm with explicit pixel box outside .ds-root', () => {
    const { container } = render(
      <div data-testid="portal-host">
        <Icon size="sm">
          <circle cx="12" cy="12" r="8" />
        </Icon>
      </div>,
    );
    const svg = container.querySelector('svg');
    expect(svg).not.toBeNull();
    expect(svg).toHaveAttribute('width', '16');
    expect(svg).toHaveAttribute('height', '16');
  });
});
