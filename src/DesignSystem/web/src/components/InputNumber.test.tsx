import { fireEvent, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { InputNumber } from './InputNumber';

describe('InputNumber', () => {
  it('parses a decimal comma on blur', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<InputNumber defaultValue={1} onChange={onChange} />);

    const input = screen.getByRole('textbox');
    await user.clear(input);
    await user.type(input, '1,5');
    await user.tab();

    expect(onChange).toHaveBeenLastCalledWith(1.5);
    expect(input).toHaveValue('1.5');
  });

  it('does not clear the committed value when blur leaves unparsable text', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<InputNumber value={3} onChange={onChange} />);

    const input = screen.getByRole('textbox');
    await user.click(input);
    await user.keyboard('{Control>}a{/Control}not-a-number');
    onChange.mockClear();
    await user.tab();

    expect(onChange).not.toHaveBeenCalled();
    expect(input).toHaveValue('3');
  });

  it('steps once when the increment control receives a programmatic click', () => {
    const onChange = vi.fn();
    render(<InputNumber defaultValue={2} step={0.5} onChange={onChange} />);

    const increment = screen.getByRole('button', { name: 'Augmenter' });
    fireEvent.click(increment);

    expect(onChange).toHaveBeenCalledTimes(1);
    expect(onChange).toHaveBeenCalledWith(2.5);
  });

  it('does not double-step when the increment control is activated with a pointer', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<InputNumber defaultValue={5} onChange={onChange} />);

    const increment = screen.getByRole('button', { name: 'Augmenter' });
    await user.click(increment);

    expect(onChange).toHaveBeenCalledTimes(1);
    expect(onChange).toHaveBeenCalledWith(6);
  });
});
