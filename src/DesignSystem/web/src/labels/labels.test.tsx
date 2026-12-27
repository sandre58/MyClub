import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { ColorPicker } from '../components/ColorPicker';
import { InputNumber } from '../components/InputNumber';
import { DEFAULT_DESIGN_SYSTEM_LABELS } from './defaultLabels';
import { FRENCH_DESIGN_SYSTEM_LABELS } from './frenchLabels';
import { LabelsProvider } from './LabelsProvider';
import { resetDesignSystemLabels } from './context';

describe('design-system labels', () => {
  it('uses English defaults when no provider is mounted', () => {
    resetDesignSystemLabels();
    render(<InputNumber value={1} onChange={() => undefined} />);
    expect(
      screen.getByRole('button', {
        name: DEFAULT_DESIGN_SYSTEM_LABELS.increment,
      }),
    ).toBeInTheDocument();
  });

  it('uses provider labels and per-component overrides', () => {
    render(
      <LabelsProvider labels={FRENCH_DESIGN_SYSTEM_LABELS}>
        <InputNumber
          value={1}
          onChange={() => undefined}
          incrementLabel="Step up"
        />
      </LabelsProvider>,
    );
    expect(screen.getByRole('button', { name: 'Step up' })).toBeInTheDocument();
    expect(
      screen.getByRole('button', {
        name: FRENCH_DESIGN_SYSTEM_LABELS.decrement,
      }),
    ).toBeInTheDocument();
  });

  it('updates portaled ColorPicker panel labels when the provider changes', async () => {
    const user = userEvent.setup();
    const view = render(
      <LabelsProvider labels={DEFAULT_DESIGN_SYSTEM_LABELS}>
        <ColorPicker value="#295A9E" onChange={() => undefined} />
      </LabelsProvider>,
    );

    await user.click(screen.getByRole('button', { name: 'Color' }));
    expect(
      screen.getByRole('slider', {
        name: DEFAULT_DESIGN_SYSTEM_LABELS.colorSaturationBrightness,
      }),
    ).toBeInTheDocument();

    view.rerender(
      <LabelsProvider labels={FRENCH_DESIGN_SYSTEM_LABELS}>
        <ColorPicker value="#295A9E" onChange={() => undefined} />
      </LabelsProvider>,
    );

    expect(
      await screen.findByRole('slider', {
        name: FRENCH_DESIGN_SYSTEM_LABELS.colorSaturationBrightness,
      }),
    ).toBeInTheDocument();
  });
});
