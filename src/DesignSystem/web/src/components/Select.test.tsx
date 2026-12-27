import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { Select } from './Select';

function manyOptions(count: number) {
  return Array.from({ length: count }, (_, index) => ({
    value: `opt-${index}`,
    label: `Option ${index + 1}`,
  }));
}

describe('Select', () => {
  it('portals the listbox and dismisses on outside click', async () => {
    const user = userEvent.setup();
    render(
      <Select
        aria-label="Stage type"
        options={[
          { value: 'a', label: 'Alpha' },
          { value: 'b', label: 'Beta' },
        ]}
      />,
    );

    await user.click(screen.getByRole('combobox', { name: 'Stage type' }));
    const listbox = screen.getByRole('listbox');
    expect(listbox).toBeInTheDocument();
    expect(listbox.parentElement).toBe(document.body);
    expect(listbox).toHaveAttribute('data-side', 'below');
    expect(listbox).toHaveStyle({ position: 'fixed' });

    await user.click(document.body);
    await waitFor(() => {
      expect(screen.queryByRole('listbox')).not.toBeInTheDocument();
    });
  });

  it('sets data-nav to keyboard after arrow navigation and pointer after mouse enter', async () => {
    const user = userEvent.setup();
    render(
      <Select
        aria-label="Stage type"
        options={[
          { value: 'a', label: 'Alpha' },
          { value: 'b', label: 'Beta' },
        ]}
      />,
    );

    const combobox = screen.getByRole('combobox', { name: 'Stage type' });
    combobox.focus();
    await user.keyboard('{ArrowDown}');
    const listbox = screen.getByRole('listbox');
    expect(listbox).toHaveAttribute('data-nav', 'keyboard');

    await user.hover(screen.getByRole('option', { name: 'Beta' }));
    expect(listbox).toHaveAttribute('data-nav', 'pointer');
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('scrolls the keyboard-active option into view', async () => {
    const scrollIntoView = vi
      .spyOn(HTMLElement.prototype, 'scrollIntoView')
      .mockImplementation(() => {});

    const user = userEvent.setup();
    render(
      <Select
        aria-label="Pick one"
        options={manyOptions(40)}
        defaultValue="opt-0"
      />,
    );

    const combobox = screen.getByRole('combobox', { name: 'Pick one' });
    combobox.focus();
    await user.keyboard('{ArrowDown}');
    expect(screen.getByRole('listbox')).toBeInTheDocument();

    for (let step = 0; step < 20; step += 1) {
      await user.keyboard('{ArrowDown}');
    }

    await waitFor(() => {
      expect(scrollIntoView).toHaveBeenCalledWith({
        block: 'nearest',
        inline: 'nearest',
      });
    });
    expect(combobox.getAttribute('aria-activedescendant')).toContain(
      'opt-opt-20',
    );
  });

  it('closes the list when Tab moves focus away', async () => {
    const user = userEvent.setup();
    render(
      <div>
        <Select
          aria-label="Stage type"
          options={[
            { value: 'a', label: 'Alpha' },
            { value: 'b', label: 'Beta' },
          ]}
        />
        <button type="button">After</button>
      </div>,
    );

    const combobox = screen.getByRole('combobox', { name: 'Stage type' });
    combobox.focus();
    await user.keyboard('{ArrowDown}');
    expect(screen.getByRole('listbox')).toBeInTheDocument();

    await user.tab();
    await waitFor(() => {
      expect(screen.queryByRole('listbox')).not.toBeInTheDocument();
    });
    expect(screen.getByRole('button', { name: 'After' })).toHaveFocus();
  });

  it('closes the list when focus leaves the combobox', async () => {
    const user = userEvent.setup();
    render(
      <div>
        <Select
          aria-label="Stage type"
          options={[
            { value: 'a', label: 'Alpha' },
            { value: 'b', label: 'Beta' },
          ]}
        />
        <button type="button">After</button>
      </div>,
    );

    const combobox = screen.getByRole('combobox', { name: 'Stage type' });
    await user.click(combobox);
    expect(screen.getByRole('listbox')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'After' }));
    await waitFor(() => {
      expect(screen.queryByRole('listbox')).not.toBeInTheDocument();
    });
  });

  it('moves to the first and last enabled options with Home and End', async () => {
    const user = userEvent.setup();
    render(
      <Select
        aria-label="Stage type"
        options={[
          { value: 'x', label: 'X-ray', disabled: true },
          { value: 'a', label: 'Alpha' },
          { value: 'b', label: 'Beta' },
          { value: 'y', label: 'Yankee', disabled: true },
        ]}
        defaultValue="b"
      />,
    );

    const combobox = screen.getByRole('combobox', { name: 'Stage type' });
    combobox.focus();
    await user.keyboard('{ArrowDown}');

    await user.keyboard('{Home}');
    expect(combobox).toHaveAttribute(
      'aria-activedescendant',
      expect.stringContaining('opt-a'),
    );

    await user.keyboard('{End}');
    expect(combobox).toHaveAttribute(
      'aria-activedescendant',
      expect.stringContaining('opt-b'),
    );
  });

  it('type-ahead focuses a matching enabled option and skips disabled ones', async () => {
    const user = userEvent.setup();
    render(
      <Select
        aria-label="Stage type"
        options={[
          { value: 'a', label: 'Alpha' },
          { value: 'x', label: 'Axe', disabled: true },
          { value: 'ap', label: 'Apex' },
        ]}
      />,
    );

    const combobox = screen.getByRole('combobox', { name: 'Stage type' });
    combobox.focus();
    await user.keyboard('a');
    expect(screen.getByRole('listbox')).toBeInTheDocument();
    expect(combobox).toHaveAttribute(
      'aria-activedescendant',
      expect.stringContaining('opt-a'),
    );

    await user.keyboard('p');
    expect(combobox).toHaveAttribute(
      'aria-activedescendant',
      expect.stringContaining('opt-ap'),
    );
  });

  it('opens the list and matches from the first option when closed', async () => {
    const user = userEvent.setup();
    render(
      <Select
        aria-label="Fruit"
        options={[
          { value: 'b', label: 'Banana' },
          { value: 'c', label: 'Cherry' },
        ]}
      />,
    );

    const combobox = screen.getByRole('combobox', { name: 'Fruit' });
    combobox.focus();
    await user.keyboard('c');

    expect(screen.getByRole('listbox')).toBeInTheDocument();
    expect(combobox).toHaveAttribute(
      'aria-activedescendant',
      expect.stringContaining('opt-c'),
    );
  });
});
