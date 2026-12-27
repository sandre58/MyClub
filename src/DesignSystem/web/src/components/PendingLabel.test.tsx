import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';

import { PendingLabel } from './PendingLabel';

describe('PendingLabel', () => {
  it('renders spinner and label text', () => {
    const { container } = render(<PendingLabel>Traitement…</PendingLabel>);

    const root = container.firstElementChild;
    expect(root).toHaveClass('ds-pending-label');
    expect(root?.querySelector('.ds-spinner.ds-spinner--sm')).not.toBeNull();
    expect(screen.getByText('Traitement…')).toHaveClass(
      'ds-pending-label__text',
    );
  });
});
