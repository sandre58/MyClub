import { ColorPicker, InputNumber } from '@myclub/design-system';
import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it } from 'vitest';
import i18n from './index';
import { renderWithI18n } from '../test/renderWithI18n';

describe('PlayUp design-system labels', () => {
  afterEach(async () => {
    await i18n.changeLanguage('fr');
  });

  it('announces English stepper labels when the locale is en', async () => {
    await i18n.changeLanguage('en');
    renderWithI18n(<InputNumber value={2} onChange={() => undefined} />);
    expect(
      screen.getByRole('button', { name: 'Increase' }),
    ).toBeInTheDocument();
  });

  it('announces French ColorPicker panel labels when the locale is fr', async () => {
    const user = userEvent.setup();
    await i18n.changeLanguage('fr');
    renderWithI18n(<ColorPicker value="#295A9E" onChange={() => undefined} />);

    await user.click(screen.getByRole('button', { name: 'Couleur' }));
    expect(
      screen.getByRole('slider', { name: 'Saturation et luminosité' }),
    ).toBeInTheDocument();
    expect(
      screen.getByRole('combobox', { name: 'Format de couleur' }),
    ).toBeInTheDocument();
  });
});
