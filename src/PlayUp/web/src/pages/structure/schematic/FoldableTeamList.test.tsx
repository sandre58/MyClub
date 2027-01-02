import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { PanelHead } from '@myclub/design-system';

import { FoldableTeamList } from './FoldableTeamList';

function list(count: number, openByDefault = false) {
  return (
    <FoldableTeamList
      count={count}
      openByDefault={openByDefault}
      className="teams"
      wrapperClassName="entries"
      renderHead={(disclosure) => (
        <PanelHead title="Équipes" disclosure={disclosure} />
      )}
    >
      <li>Lens</li>
    </FoldableTeamList>
  );
}

describe('FoldableTeamList', () => {
  it('leaves a short list open, without a fold control', () => {
    render(list(8));

    expect(screen.getByRole('list')).toBeInTheDocument();
    expect(screen.queryByRole('button')).toBeNull();
  });

  it('folds a long list until asked', async () => {
    const user = userEvent.setup();
    render(list(18));

    expect(screen.queryByRole('list')).toBeNull();
    const toggle = screen.getByRole('button', { name: 'Équipes 18' });
    expect(toggle).toHaveAttribute('aria-expanded', 'false');

    await user.click(toggle);

    expect(screen.getByRole('list')).toBeInTheDocument();
    expect(toggle).toHaveAttribute('aria-expanded', 'true');
  });

  it('folds and unfolds from the keyboard', async () => {
    const user = userEvent.setup();
    render(list(18));

    await user.tab();
    await user.keyboard('{Enter}');
    expect(screen.getByRole('list')).toBeInTheDocument();

    await user.keyboard(' ');
    expect(screen.queryByRole('list')).toBeNull();
  });

  it('starts open when a row needs an action', () => {
    render(list(18, true));

    expect(screen.getByRole('list')).toBeInTheDocument();
  });
});
