import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { ColorPicker } from './ColorPicker';

function ColorPickerHarness({ initial = '#295A9E' }: { initial?: string }) {
  const [value, setValue] = useState(initial);
  return <ColorPicker value={value} onChange={setValue} />;
}

describe('ColorPicker', () => {
  it('opens the editor panel when the trigger is activated', async () => {
    const user = userEvent.setup();
    render(<ColorPickerHarness />);

    const trigger = screen.getByRole('button', { name: 'Color' });
    expect(trigger).toHaveAttribute('aria-expanded', 'false');
    await user.click(trigger);

    await waitFor(() => {
      expect(trigger).toHaveAttribute('aria-expanded', 'true');
    });
    expect(screen.getByRole('dialog', { name: 'Color' })).toBeInTheDocument();
  });

  it('clears the value when the trigger clear control is clicked', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<ColorPicker value="#295A9E" onChange={onChange} />);

    await user.click(screen.getByRole('button', { name: 'Clear' }));

    expect(onChange).toHaveBeenCalledWith('');
  });

  it('normalizes a short hex value when the hex field loses focus', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<ColorPicker value="" onChange={onChange} allowClear={false} />);

    const trigger = screen.getByRole('button', { name: 'Color' });
    await user.click(trigger);
    const hexField = screen.getByRole('textbox', { name: 'Hex value' });
    await user.type(hexField, '#abc');
    await user.tab();

    expect(onChange).toHaveBeenLastCalledWith('#AABBCC');
  });
});
