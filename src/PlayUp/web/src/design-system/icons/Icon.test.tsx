import { render } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { Icon } from './Icon';

describe('Icon', () => {
  it('renders explicit pixel box outside .ds-root for every size', () => {
    const sizes = {
      xs: '13',
      sm: '16',
      md: '20',
      lg: '24',
    } as const;

    for (const [size, px] of Object.entries(sizes)) {
      const { container, unmount } = render(
        <div data-testid="portal-host">
          <Icon size={size as keyof typeof sizes}>
            <circle cx="12" cy="12" r="8" />
          </Icon>
        </div>,
      );
      const svg = container.querySelector('svg');
      expect(svg, size).not.toBeNull();
      expect(svg, size).toHaveAttribute('width', px);
      expect(svg, size).toHaveAttribute('height', px);
      expect(svg, size).toHaveStyle({
        width: `${px}px`,
        height: `${px}px`,
      });
      unmount();
    }
  });
});
