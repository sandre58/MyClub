import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';

import { BackLink } from './BackLink';
import { LinkProvider } from './LinkProvider';

describe('BackLink', () => {
  it('renders through the configured link renderer with ds-back-link class', () => {
    render(
      <LinkProvider
        renderLink={({ to, className, children }) => (
          <a data-testid="custom-link" href={to} className={className}>
            {children}
          </a>
        )}
      >
        <BackLink to="/stages/1">Calendrier</BackLink>
      </LinkProvider>,
    );

    const link = screen.getByTestId('custom-link');
    expect(link).toHaveAttribute('href', '/stages/1');
    expect(link).toHaveClass('ds-back-link');
    expect(link).toHaveTextContent('Calendrier');
    expect(link.querySelector('[aria-hidden="true"]')).toHaveTextContent('←');
  });
});
