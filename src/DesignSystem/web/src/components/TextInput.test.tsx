import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { TextInput } from './TextInput';

describe('TextInput', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });
  it('clears the value when the clear control is clicked', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(
      <TextInput
        defaultValue="RC Lens"
        allowClear
        onChange={onChange}
        aria-label="Team name"
      />,
    );

    await user.click(screen.getByRole('button', { name: 'Clear' }));

    expect(onChange).toHaveBeenCalled();
    expect(screen.getByRole('textbox', { name: 'Team name' })).toHaveValue('');
  });

  it('copies the current value to the clipboard when copy is enabled', async () => {
    const user = userEvent.setup();
    const writeText = vi.fn().mockResolvedValue(undefined);
    vi.stubGlobal('navigator', {
      ...navigator,
      clipboard: { writeText },
    });

    render(
      <TextInput
        defaultValue="3FPT"
        allowCopy
        copyLabel="Copy code"
        copiedLabel="Copied"
        aria-label="Code"
      />,
    );

    await user.click(screen.getByRole('button', { name: 'Copy code' }));

    expect(writeText).toHaveBeenCalledWith('3FPT');
    expect(screen.getByRole('button', { name: 'Copied' })).toBeInTheDocument();
  });
});
