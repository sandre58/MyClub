import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';

import '../../../i18n';
import { FoldableTeamList } from './FoldableTeamList';

function list(count: number, openByDefault = false) {
  return (
    <FoldableTeamList
      count={count}
      openByDefault={openByDefault}
      className="teams"
    >
      <li>Lens</li>
    </FoldableTeamList>
  );
}

describe('FoldableTeamList', () => {
  it('leaves a short list open, without a button', () => {
    render(list(8));

    expect(screen.getByRole('list')).toBeInTheDocument();
    expect(screen.queryByRole('button')).toBeNull();
  });

  it('folds a long list until asked', async () => {
    const user = userEvent.setup();
    render(list(18));

    expect(screen.queryByRole('list')).toBeNull();
    const toggle = screen.getByRole('button', { name: 'Voir les 18 équipes' });
    expect(toggle).toHaveAttribute('aria-expanded', 'false');

    await user.click(toggle);

    expect(screen.getByRole('list')).toBeInTheDocument();
    expect(toggle).toHaveAttribute('aria-expanded', 'true');
  });

  it('starts open when a row needs an action', () => {
    render(list(18, true));

    expect(screen.getByRole('list')).toBeInTheDocument();
  });
});
