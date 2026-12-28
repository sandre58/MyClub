import { useState } from 'react';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';

import { ChoiceTile, ChoiceTileGroup } from './ChoiceTile';

function Single() {
  const [value, setValue] = useState('');
  return (
    <ChoiceTileGroup aria-label="Format">
      {['League', 'Cup', 'Swiss'].map((option) => (
        <ChoiceTile
          key={option}
          label={option}
          selected={value === option}
          disabled={option === 'Cup'}
          onChange={() => setValue(option)}
        />
      ))}
    </ChoiceTileGroup>
  );
}

describe('ChoiceTileGroup', () => {
  it('exposes a radiogroup with one tab stop', () => {
    render(<Single />);

    expect(screen.getByRole('radiogroup', { name: 'Format' })).toBeVisible();
    expect(screen.getAllByRole('radio').map((radio) => radio.tabIndex)).toEqual(
      [0, expect.any(Number), -1],
    );
  });

  it('moves focus and selection with arrow keys, skipping disabled tiles', async () => {
    const user = userEvent.setup();
    render(<Single />);

    await user.tab();
    await user.keyboard('{ArrowRight}');

    const swiss = screen.getByRole('radio', { name: 'Swiss' });
    expect(swiss).toHaveFocus();
    expect(swiss).toBeChecked();
    expect(swiss.tabIndex).toBe(0);

    await user.keyboard('{ArrowDown}');
    expect(screen.getByRole('radio', { name: 'League' })).toBeChecked();
  });

  it('keeps checkboxes when several tiles can be selected', () => {
    render(
      <ChoiceTileGroup multiple aria-label="Cards">
        <ChoiceTile label="Yellow" selected onChange={() => undefined} />
      </ChoiceTileGroup>,
    );

    expect(screen.getByRole('group', { name: 'Cards' })).toBeVisible();
    expect(screen.getByRole('checkbox', { name: 'Yellow' })).toBeChecked();
  });
});
