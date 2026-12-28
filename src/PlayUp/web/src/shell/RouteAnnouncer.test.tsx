import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { Link, MemoryRouter, Route, Routes } from 'react-router-dom';
import { afterEach, describe, expect, it } from 'vitest';

import { RouteAnnouncer } from './RouteAnnouncer';
import { useDocumentTitle } from './useDocumentTitle';

function Page({ name, next }: { name: string; next: string }) {
  useDocumentTitle([name, 'Ligue 1']);
  return <Link to={next}>{`Go to ${next}`}</Link>;
}

describe('RouteAnnouncer', () => {
  afterEach(() => {
    document.title = '';
  });

  it('sets the tab title and announces it after a navigation only', async () => {
    const user = userEvent.setup();
    const { container } = render(
      <MemoryRouter initialEntries={['/a']}>
        <RouteAnnouncer />
        <Routes>
          <Route path="/a" element={<Page name="Structure" next="/b" />} />
          <Route path="/b" element={<Page name="Équipes" next="/a" />} />
        </Routes>
      </MemoryRouter>,
    );
    const region = container.querySelector('[aria-live="polite"]');

    expect(document.title).toBe('Structure · Ligue 1 · Play’Up');
    expect(region).toBeEmptyDOMElement();

    await user.click(screen.getByRole('link', { name: 'Go to /b' }));

    await waitFor(() =>
      expect(region).toHaveTextContent('Équipes · Ligue 1 · Play’Up'),
    );
  });
});
