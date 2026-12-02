import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import i18n from '../../../i18n';
import { defaultSkeletonForm } from './structureSkeletonForm';
import { CupTreeFormatParams } from './CupTreeFormatParams';
import {
  cupRoundCountOptions,
  isValidCupTreeShape,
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
    expect(
      screen.getByText(
        /16 équipes · 8 confrontations au tour 1 · 4 tours \(8 → 4 → 2 → 1\)/,
      ),
    ).toBeInTheDocument();
  });

  it('exposes third place as visible but disabled for 12 custom shape', async () => {
    const user = userEvent.setup();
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

    await user.click(screen.getByRole('radio', { name: 'Personnalisé' }));
    expect(state.firstRoundConfrontations).toBe(12);
    expect(state.cupRoundCount).toBe(3);

    rerender(<CupTreeFormatParams state={state} onChange={onChange} />);
    const thirdPlace = screen.getByRole('checkbox', { name: 'Petite finale' });
    expect(thirdPlace).toBeInTheDocument();
    expect(thirdPlace).toHaveAttribute('aria-disabled', 'true');
  });

  it('custom value 48 yields five round tiles but is invalid for submit', async () => {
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
    expect(isValidCupTreeShape(48, 5, false)).toBe(false);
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
    const fourConfrontations = screen
      .getAllByRole('radio', { name: '4' })
      .find((node) => node.textContent?.includes('8 équipes'));
    expect(fourConfrontations).toBeDefined();
    await user.click(fourConfrontations!);
    expect(state.cupRoundCount).toBe(2);
  });
});
