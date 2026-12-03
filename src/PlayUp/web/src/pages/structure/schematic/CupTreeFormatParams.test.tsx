import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { render, screen, waitFor, within } from '@testing-library/react';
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

const structureDialogsCss = readFileSync(
  join(dirname(fileURLToPath(import.meta.url)), '../structure-dialogs.css'),
  'utf8',
);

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

  it('keeps disabled confrontation tiles same height with short entry-cap copy', () => {
    const onChange = vi.fn();
    const { container } = render(
      <CupTreeFormatParams
        state={{
          ...defaultSkeletonForm('Cup'),
          firstRoundConfrontations: 8,
          cupRoundCount: 4,
          thirdPlace: false,
        }}
        onChange={onChange}
        competitionMaximumTeams={24}
      />,
    );
    const group = container.querySelector(
      '.structure-cup-shape__confrontation-tiles',
    );
    expect(group).not.toBeNull();
    const capCopy = within(group as HTMLElement).getAllByText(
      'Max. 24 équipes',
    )[0]!;
    const disabled = capCopy.closest('.ds-choice-tile');
    expect(disabled).not.toBeNull();
    expect(disabled).toHaveAttribute('data-disabled', 'true');
    const descriptions = within(group as HTMLElement).getAllByText(
      /équipes|Max\./,
      { selector: '.ds-choice-tile__description' },
    );
    expect(descriptions.length).toBeGreaterThan(0);
    for (const description of descriptions) {
      expect(description).toHaveClass('ds-choice-tile__description');
    }
    expect(structureDialogsCss).toMatch(
      /\.structure-cup-shape__confrontation-tiles \.ds-choice-tile__description\s*\{[^}]*white-space:\s*nowrap/,
    );
    expect(structureDialogsCss).toMatch(
      /\.structure-cup-shape__confrontation-tiles \.ds-choice-tile\s*\{[^}]*min-height:\s*var\(--control-height\)/,
    );
  });

  it('does not focus custom input when mounted already on custom confrontations', () => {
    const onChange = vi.fn();
    render(
      <CupTreeFormatParams
        state={{
          ...defaultSkeletonForm('Cup'),
          firstRoundConfrontations: 10,
          cupRoundCount: 3,
          thirdPlace: false,
        }}
        onChange={onChange}
      />,
    );
    const input = document.querySelector(
      '.structure-cup-shape__custom-option input',
    );
    expect(input).not.toBeNull();
    expect(document.activeElement).not.toBe(input);
  });

  it('keeps custom tile height aligned with quick confrontation tiles', async () => {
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

    const { container, rerender } = render(
      <CupTreeFormatParams state={state} onChange={onChange} />,
    );
    const quick = screen.getByRole('radio', { name: '2 · 4 équipes' });
    const customOption = container.querySelector(
      '.structure-cup-shape__custom-option',
    );
    expect(customOption).not.toBeNull();
    const customTile = within(customOption as HTMLElement).getByRole('radio', {
      name: 'Personnalisé',
    });
    expect(customTile.getBoundingClientRect().height).toBe(
      quick.getBoundingClientRect().height,
    );

    await user.click(customTile);
    rerender(<CupTreeFormatParams state={state} onChange={onChange} />);
    expect(customTile.getBoundingClientRect().height).toBe(
      quick.getBoundingClientRect().height,
    );
  });

  it('orders custom tile controls as minus, value, plus before check', async () => {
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

    const { container, rerender } = render(
      <CupTreeFormatParams state={state} onChange={onChange} />,
    );
    await user.click(screen.getByRole('radio', { name: 'Personnalisé' }));
    rerender(<CupTreeFormatParams state={state} onChange={onChange} />);

    const option = container.querySelector(
      '.structure-cup-shape__custom-option',
    );
    expect(option).not.toBeNull();
    const root = option as HTMLElement;
    const decrease = within(root).getByRole('button', { name: 'Diminuer' });
    const textbox = within(root).getByRole('textbox');
    const increase = within(root).getByRole('button', { name: 'Augmenter' });
    const check = root.querySelector('.ds-choice-tile__check');
    expect(check).not.toBeNull();

    expect(decrease.compareDocumentPosition(textbox)).toBe(
      Node.DOCUMENT_POSITION_FOLLOWING,
    );
    expect(textbox.compareDocumentPosition(increase)).toBe(
      Node.DOCUMENT_POSITION_FOLLOWING,
    );
    const split = root.querySelector('.ds-input-number--split');
    expect(split?.firstElementChild).toBe(decrease);
    expect(split?.lastElementChild).toBe(increase);
    expect(split?.children[1]).toBe(textbox);
    expect(check).not.toBeNull();
    expect(root.querySelector('.ds-choice-tile__check')).toBe(check);
  });

  it('lays out confrontation tiles with count then teams in the label row', () => {
    const onChange = vi.fn();
    const { container } = render(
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
    const group = container.querySelector(
      '.structure-cup-shape__confrontation-tiles',
    );
    expect(group).not.toBeNull();
    const tile = within(group as HTMLElement).getByRole('radio', {
      name: '4 · 8 équipes',
    });
    const label = tile.querySelector('.ds-choice-tile__label');
    expect(label).not.toBeNull();
    expect(label!.children[0]).toHaveClass('ds-choice-tile__title-row');
    expect(label!.children[1]).toHaveClass('ds-choice-tile__description');
    expect(within(tile).getByText('4', { selector: '.ds-choice-tile__title' }));
    expect(within(tile).getByText('8 équipes'));
    const check = tile.querySelector('.ds-choice-tile__check');
    expect(check).not.toBeNull();
    expect(tile).toContainElement(check as HTMLElement);
  });

  it('focuses custom input on first select from a quick confrontation tile', async () => {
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
    await user.click(screen.getByRole('radio', { name: '8 · 16 équipes' }));
    await user.click(screen.getByRole('radio', { name: 'Personnalisé' }));
    rerender(<CupTreeFormatParams state={state} onChange={onChange} />);
    await waitFor(() => {
      expect(screen.getByRole('textbox')).toHaveFocus();
    });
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
