import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';

import { EmptyState } from './EmptyState';

describe('EmptyState', () => {
  it('renders default layout with title and body', () => {
    const { container } = render(
      <EmptyState title="Rien ici">Les éléments apparaîtront ici.</EmptyState>,
    );

    const root = container.firstElementChild;
    expect(root).toHaveClass('ds-empty');
    expect(root).not.toHaveClass('ds-empty--idle');
    expect(screen.getByText('Rien ici')).toHaveClass('ds-empty__title');
    expect(screen.getByText('Les éléments apparaîtront ici.')).toHaveClass(
      'ds-empty__body',
    );
  });

  it('renders idle compact variant with icon slot and copy wrapper', () => {
    const { container } = render(
      <EmptyState
        variant="idle"
        size="compact"
        title="Aucune sélection"
        hint="Choisissez une entrée."
        icon={<span data-testid="icon">◎</span>}
      />,
    );

    const root = container.firstElementChild;
    expect(root).toHaveClass('ds-empty--idle', 'ds-empty--compact');
    expect(screen.getByTestId('icon').parentElement).toHaveClass(
      'ds-empty__icon',
      'ds-empty__icon--sm',
    );
    expect(root?.querySelector('.ds-empty__copy')).not.toBeNull();
    expect(screen.getByText('Choisissez une entrée.')).toHaveClass(
      'ds-empty__hint',
    );
  });
});
