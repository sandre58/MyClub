import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import i18n from '../../../i18n';
import { defaultSkeletonForm } from './structureSkeletonForm';
import { CupTreeFormatParams } from './CupTreeFormatParams';
import {
  cupRoundCountOptions,
  isValidCupTreeShape,
  MAX_FIRST_ROUND_CONFRONTATIONS,
} from './cupTreeShapeHelpers';

await i18n.changeLanguage('fr');

describe('CupTreeFormatParams', () => {
  it('does not offer birth-mode tiles', () => {
    const onChange = vi.fn();
    render(
      <CupTreeFormatParams
        state={defaultSkeletonForm('Cup')}
        onChange={onChange}
      />,
    );
    expect(screen.queryByText('Arbre multi-tours')).toBeNull();
    expect(screen.queryByText('Taille du tableau')).toBeNull();
  });

  it('shows human structure hint for 8 confrontations and 4 rounds', () => {
    const onChange = vi.fn();
    render(
      <CupTreeFormatParams
        state={{
          ...defaultSkeletonForm('Cup'),
          firstRoundConfrontations: 8,
          cupRoundCount: 4,
          thirdPlace: false,
        }}
        onChange={onChange}
      />,
    );
    expect(screen.getByText('4 tours (8 → 4 → 2 → 1)')).toBeInTheDocument();
    const roundLabel = screen.getByText('Nombre de tours');
    const field = roundLabel.closest('.ds-field');
    expect(field).not.toBeNull();
    expect(
      within(field as HTMLElement).getByText('4 tours (8 → 4 → 2 → 1)'),
    ).toBeInTheDocument();
  });

  it('exposes third place as visible but disabled for 12 custom shape', () => {
    let state = {
      ...defaultSkeletonForm('Cup'),
      firstRoundConfrontations: 12,
      cupRoundCount: 3,
      thirdPlace: false,
    };
    const onChange = vi.fn((next: typeof state) => {
      state = next;
    });

    const { rerender } = render(
      <CupTreeFormatParams state={state} onChange={onChange} />,
    );

    expect(state.firstRoundConfrontations).toBe(12);
    expect(state.cupRoundCount).toBe(3);

    rerender(<CupTreeFormatParams state={state} onChange={onChange} />);
    const thirdPlace = screen.getByRole('switch', { name: 'Petite finale' });
    expect(thirdPlace).toBeInTheDocument();
    expect(thirdPlace).toBeDisabled();
  });

  it('custom value 48 yields five round tiles and valid submit', async () => {
    const user = userEvent.setup();
    let state = {
      ...defaultSkeletonForm('Cup'),
      firstRoundConfrontations: 8,
      cupRoundCount: 4,
      thirdPlace: false,
    };
    const onChange = vi.fn((next: typeof state) => {
      state = next;
    });

    const { rerender } = render(
      <CupTreeFormatParams state={state} onChange={onChange} />,
    );
    await user.click(screen.getByRole('radio', { name: 'Personnalisé' }));

    rerender(<CupTreeFormatParams state={state} onChange={onChange} />);
    // Simulate user entering 48 via parent onChange (InputNumber is controlled)
    onChange({
      ...state,
      firstRoundConfrontations: 48,
      cupRoundCount: cupRoundCountOptions(48).at(-1)!,
      thirdPlace: false,
    });
    rerender(<CupTreeFormatParams state={state} onChange={onChange} />);

    expect(cupRoundCountOptions(48)).toEqual([1, 2, 3, 4, 5]);
    expect(isValidCupTreeShape(48, 5, false)).toBe(true);
  });

  it('custom input clamps above max confrontations on blur', async () => {
    const user = userEvent.setup();
    let state = {
      ...defaultSkeletonForm('Cup'),
      firstRoundConfrontations: 8,
      cupRoundCount: 4,
      thirdPlace: false,
    };
    const onChange = vi.fn((next: typeof state) => {
      state = next;
    });

    const { rerender } = render(
      <CupTreeFormatParams state={state} onChange={onChange} />,
    );
    await user.click(screen.getByRole('radio', { name: 'Personnalisé' }));
    rerender(<CupTreeFormatParams state={state} onChange={onChange} />);

    const input = screen.getByRole('textbox');
    await user.clear(input);
    await user.type(input, '129');
    await user.tab();

    const last = onChange.mock.calls.at(-1)?.[0] as typeof state | undefined;
    expect(last?.firstRoundConfrontations).toBe(MAX_FIRST_ROUND_CONFRONTATIONS);
    expect(isValidCupTreeShape(129, 1, false)).toBe(false);
    rerender(<CupTreeFormatParams state={state} onChange={onChange} />);
    expect(screen.getByRole('button', { name: 'Augmenter' })).toBeDisabled();
  });

  it('keeps round count when switching confrontations within max (arbitrage B)', async () => {
    const user = userEvent.setup();
    let state = {
      ...defaultSkeletonForm('Cup'),
      firstRoundConfrontations: 8,
      cupRoundCount: 2,
      thirdPlace: false,
    };
    const onChange = vi.fn((next: typeof state) => {
      state = next;
    });

    render(<CupTreeFormatParams state={state} onChange={onChange} />);
    const fourConfrontations = screen.getByRole('radio', {
      name: '4 · 8 équipes',
    });
    expect(fourConfrontations).toBeDefined();
    await user.click(fourConfrontations!);
    expect(state.cupRoundCount).toBe(2);
  });

  it('clamps round count when confrontations shrink below current round max (arbitrage B)', async () => {
    const user = userEvent.setup();
    let state = {
      ...defaultSkeletonForm('Cup'),
      firstRoundConfrontations: 8,
      cupRoundCount: 4,
      thirdPlace: false,
    };
    const onChange = vi.fn((next: typeof state) => {
      state = next;
    });

    render(<CupTreeFormatParams state={state} onChange={onChange} />);
    const twoConfrontations = screen.getByRole('radio', {
      name: '2 · 4 équipes',
    });
    await user.click(twoConfrontations);
    expect(state.firstRoundConfrontations).toBe(2);
    expect(state.cupRoundCount).toBe(2);
    expect(cupRoundCountOptions(2)).toEqual([1, 2]);
  });

  it('focuses custom input when the custom tile surface is clicked', async () => {
    const user = userEvent.setup();
    let state = {
      ...defaultSkeletonForm('Cup'),
      firstRoundConfrontations: 8,
      cupRoundCount: 4,
      thirdPlace: false,
    };
    const onChange = vi.fn((next: typeof state) => {
      state = next;
    });

    const { rerender } = render(
      <CupTreeFormatParams state={state} onChange={onChange} />,
    );
    await user.click(screen.getByRole('radio', { name: 'Personnalisé' }));
    rerender(<CupTreeFormatParams state={state} onChange={onChange} />);
    const textbox = screen.getByRole('textbox');
    const option = textbox.closest('.structure-cup-shape__custom-option');
    expect(option).not.toBeNull();
    await user.click(option as HTMLElement);
    expect(textbox).toHaveFocus();
  });

  it('keeps custom InputNumber outside the custom radio control (RTL)', async () => {
    const user = userEvent.setup();
    document.documentElement.setAttribute('dir', 'rtl');
    let state = {
      ...defaultSkeletonForm('Cup'),
      firstRoundConfrontations: 8,
      cupRoundCount: 4,
      thirdPlace: false,
    };
    const onChange = vi.fn((next: typeof state) => {
      state = next;
    });

    const { container, rerender } = render(
      <CupTreeFormatParams state={state} onChange={onChange} />,
    );
    await user.click(screen.getByRole('radio', { name: 'Personnalisé' }));
    rerender(<CupTreeFormatParams state={state} onChange={onChange} />);

    const option = container.querySelector(
      '.structure-cup-shape__custom-option',
    );
    expect(option).not.toBeNull();
    const radio = within(option as HTMLElement).getByRole('radio', {
      name: 'Personnalisé',
    });
    const textbox = within(option as HTMLElement).getByRole('textbox');
    expect(radio).not.toContainElement(textbox);
    expect(textbox).toHaveAttribute('aria-labelledby', radio.id);

    radio.focus();
    expect(radio).toHaveFocus();
    await user.tab();
    expect(textbox).toHaveFocus();

    document.documentElement.removeAttribute('dir');
  });

  it('locks first-round tiles in draft cup-shape edit', () => {
    const onChange = vi.fn();
    render(
      <CupTreeFormatParams
        state={{
          ...defaultSkeletonForm('Cup'),
          firstRoundConfrontations: 8,
          cupRoundCount: 3,
          thirdPlace: false,
        }}
        onChange={onChange}
        lockFirstRound
      />,
    );

    const confrontationGroup = screen.getByRole('radiogroup', {
      name: 'Nombre de confrontations',
    });
    for (const radio of within(confrontationGroup).getAllByRole('radio')) {
      if (radio instanceof HTMLButtonElement) {
        expect(radio).toBeDisabled();
      } else {
        expect(radio).toHaveAttribute('aria-disabled', 'true');
      }
    }
    expect(screen.queryByRole('textbox')).toBeNull();
  });
});
