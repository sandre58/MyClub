import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { Field } from './Field';
import { Select } from './Select';
import { TextInput } from './TextInput';

describe('Field', () => {
  it('names a Select via aria-labelledby and focuses it when the label is clicked', async () => {
    const user = userEvent.setup();
    const controlId = 'country-select';

    render(
      <Field label="Country" htmlFor={controlId}>
        <Select
          id={controlId}
          options={[
            { value: 'fr', label: 'France' },
            { value: 'be', label: 'Belgique' },
          ]}
        />
      </Field>,
    );

    const combobox = screen.getByRole('combobox', { name: 'Country' });
    expect(combobox).toHaveAttribute('id', controlId);
    expect(combobox).toHaveAttribute(
      'aria-labelledby',
      `${controlId}-field-label`,
    );

    await user.click(screen.getByText('Country'));
    expect(combobox).toHaveFocus();
  });

  it('links a hint message to the control with aria-describedby', () => {
    const controlId = 'team-name';

    render(
      <Field
        label="Team name"
        htmlFor={controlId}
        message="Must be unique"
        messageTone="warning"
      >
        <TextInput id={controlId} defaultValue="RC Lens" />
      </Field>,
    );

    const input = screen.getByRole('textbox', { name: 'Team name' });
    expect(input).toHaveAttribute(
      'aria-describedby',
      `${controlId}-field-message`,
    );
    expect(screen.getByText('Must be unique')).toHaveAttribute(
      'id',
      `${controlId}-field-message`,
    );
  });

  it('allows multiple children when htmlFor is omitted', () => {
    render(
      <Field label="Ranking criteria">
        <p className="ds-field__message ds-field__message--hint">
          Reorder list
        </p>
        <button type="button">Points</button>
      </Field>,
    );

    expect(screen.getByText('Ranking criteria')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Points' })).toBeInTheDocument();
  });

  it('merges aria-describedby when the control already references another id', () => {
    const controlId = 'format-select';

    render(
      <Field label="Format" htmlFor={controlId} message="Required field">
        <Select
          id={controlId}
          aria-describedby="external-hint"
          options={[{ value: 'a', label: 'Option A' }]}
        />
      </Field>,
    );

    const combobox = screen.getByRole('combobox', { name: 'Format' });
    expect(combobox).toHaveAttribute(
      'aria-describedby',
      `external-hint ${controlId}-field-message`,
    );
  });
});
