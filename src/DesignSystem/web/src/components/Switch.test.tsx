import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { Switch } from './Switch';
import { ChoiceTile, ChoiceSwatch } from './ChoiceTile';
import { ToggleButtonGroup } from './ToggleButtonGroup';

describe('Switch', () => {
  it('toggles checked state', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(
      <Switch checked={false} onChange={onChange} label="Prolongations" />,
    );

    await user.click(screen.getByRole('switch', { name: 'Prolongations' }));
    expect(onChange).toHaveBeenCalledWith(true);
  });
});

describe('ChoiceTile', () => {
  it('toggles selection', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(
      <ChoiceTile
        label="Jaune"
        selected={false}
        leading={<ChoiceSwatch color="#F5C518" />}
        onChange={onChange}
      />,
    );

    await user.click(screen.getByRole('checkbox', { name: 'Jaune' }));
    expect(onChange).toHaveBeenCalledWith(true);
  });

  it('shows the check glyph when selected and forwards aria-describedby', () => {
    render(
      <ChoiceTile
        label="Amiens"
        selected
        aria-describedby="capacity-hint"
        onChange={vi.fn()}
      />,
    );

    const tile = screen.getByRole('checkbox', { name: 'Amiens' });
    expect(tile).toHaveAttribute('aria-checked', 'true');
    expect(tile).toHaveAttribute('aria-describedby', 'capacity-hint');
    expect(tile.querySelector('.ds-choice-tile__check')).not.toBeNull();
    expect(tile).toHaveClass('ds-choice-tile');
    expect(tile).not.toHaveClass('ds-choice-tile--inline');
  });

  it('adds the inline modifier only when layout is inline', () => {
    const { rerender } = render(
      <ChoiceTile label="Amiens" selected={false} onChange={vi.fn()} />,
    );

    const tile = screen.getByRole('checkbox', { name: 'Amiens' });
    expect(tile).not.toHaveClass('ds-choice-tile--inline');

    rerender(
      <ChoiceTile
        label="Amiens"
        selected={false}
        layout="inline"
        onChange={vi.fn()}
      />,
    );
    expect(tile).toHaveClass('ds-choice-tile', 'ds-choice-tile--inline');
  });
});

describe('ToggleButtonGroup', () => {
  it('selects an option exclusively', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(
      <ToggleButtonGroup
        value="light"
        onChange={onChange}
        aria-label="Thème"
        options={[
          { value: 'system', label: 'Système' },
          { value: 'light', label: 'Clair' },
          { value: 'dark', label: 'Sombre' },
        ]}
      />,
    );

    expect(screen.getByRole('radio', { name: 'Clair' })).toHaveAttribute(
      'aria-checked',
      'true',
    );

    await user.click(screen.getByRole('radio', { name: 'Sombre' }));
    expect(onChange).toHaveBeenCalledWith('dark');
  });

  it('keeps a single tab stop with roving tabIndex on the selected radio', () => {
    render(
      <ToggleButtonGroup
        value="light"
        onChange={vi.fn()}
        aria-label="Thème"
        options={[
          { value: 'system', label: 'Système' },
          { value: 'light', label: 'Clair' },
          { value: 'dark', label: 'Sombre' },
        ]}
      />,
    );

    const radios = screen.getAllByRole('radio');
    expect(radios.map((radio) => radio.getAttribute('tabindex'))).toEqual([
      '-1',
      '0',
      '-1',
    ]);
  });

  it('moves selection and focus with arrow keys', async () => {
    const user = userEvent.setup();

    function Harness() {
      const [value, setValue] = useState<'system' | 'light' | 'dark'>('light');
      return (
        <ToggleButtonGroup
          value={value}
          onChange={setValue}
          aria-label="Thème"
          options={[
            { value: 'system', label: 'Système' },
            { value: 'light', label: 'Clair' },
            { value: 'dark', label: 'Sombre' },
          ]}
        />
      );
    }

    render(<Harness />);

    const light = screen.getByRole('radio', { name: 'Clair' });
    light.focus();
    await user.keyboard('{ArrowRight}');

    const dark = screen.getByRole('radio', { name: 'Sombre' });
    expect(dark).toHaveFocus();
    expect(dark).toHaveAttribute('aria-checked', 'true');
    expect(light).toHaveAttribute('aria-checked', 'false');
    expect(light).toHaveAttribute('tabindex', '-1');
    expect(dark).toHaveAttribute('tabindex', '0');
  });

  it('wraps arrow navigation and skips disabled options', async () => {
    const user = userEvent.setup();

    function Harness() {
      const [value, setValue] = useState<'alpha' | 'beta' | 'gamma' | 'delta'>(
        'alpha',
      );
      return (
        <ToggleButtonGroup
          value={value}
          onChange={setValue}
          aria-label="Sample"
          options={[
            { value: 'alpha', label: 'Alpha' },
            { value: 'beta', label: 'Beta', disabled: true },
            { value: 'gamma', label: 'Gamma' },
            { value: 'delta', label: 'Delta' },
          ]}
        />
      );
    }

    render(<Harness />);

    const alpha = screen.getByRole('radio', { name: 'Alpha' });
    alpha.focus();
    await user.keyboard('{ArrowRight}');

    const gamma = screen.getByRole('radio', { name: 'Gamma' });
    expect(gamma).toHaveFocus();
    expect(gamma).toHaveAttribute('aria-checked', 'true');
    expect(screen.getByRole('radio', { name: 'Beta' })).toHaveAttribute(
      'aria-checked',
      'false',
    );

    await user.keyboard('{ArrowRight}');
    const delta = screen.getByRole('radio', { name: 'Delta' });
    expect(delta).toHaveFocus();

    await user.keyboard('{ArrowRight}');
    expect(alpha).toHaveFocus();
    expect(alpha).toHaveAttribute('aria-checked', 'true');
  });
});
