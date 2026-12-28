import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';

import { PageErrorBoundary } from './PageErrorBoundary';

function Broken(): never {
  throw new Error('render failure');
}

describe('PageErrorBoundary', () => {
  it('leaves the error screen when the path changes', () => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const { rerender } = render(
      <MemoryRouter>
        <PageErrorBoundary resetKey="/a">
          <Broken />
        </PageErrorBoundary>
      </MemoryRouter>,
    );
    expect(screen.getByRole('button', { name: 'Réessayer' })).toBeVisible();

    rerender(
      <MemoryRouter>
        <PageErrorBoundary resetKey="/b">
          <p>Other page</p>
        </PageErrorBoundary>
      </MemoryRouter>,
    );

    expect(screen.getByText('Other page')).toBeInTheDocument();

    rerender(
      <MemoryRouter>
        <PageErrorBoundary resetKey="/c">
          <Broken />
        </PageErrorBoundary>
      </MemoryRouter>,
    );
    expect(screen.getByRole('button', { name: 'Réessayer' })).toBeVisible();
    vi.restoreAllMocks();
  });
});
