import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import i18n from '../../../i18n';
import {
  defaultSkeletonForm,
  skeletonStepValid,
} from './structureSkeletonForm';
import { CupTreeFormatParams } from './CupTreeFormatParams';
import {
  cupRoundCountOptions,
  firstRoundTeamCount,
  isValidCupTreeShape,
  MAX_FIRST_ROUND_CONFRONTATIONS,
} from '../../../model/structure/schematic/cupTreeShapeHelpers';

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

  it('renders cup mini-schematic for a complete 16-team bracket', () => {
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
    const preview = screen.getByRole('img', {
      name: 'Aperçu du tableau par tours',
    });
    expect(preview).toBeInTheDocument();
    expect(
      within(preview).getByText('Huitièmes de finale'),
    ).toBeInTheDocument();
    expect(within(preview).getByText('Finale')).toBeInTheDocument();
    expect(screen.queryByText(/8 → 4 → 2 → 1/)).toBeNull();
  });

  it('uses numbered rounds for truncated 12-team bracket', () => {
    const onChange = vi.fn();
    render(
      <CupTreeFormatParams
        state={{
          ...defaultSkeletonForm('Cup'),
          firstRoundConfrontations: 6,
          cupRoundCount: 2,
          thirdPlace: false,
        }}
        onChange={onChange}
      />,
    );
    const preview = screen.getByRole('img', {
      name: 'Aperçu du tableau par tours',
    });
    expect(within(preview).getByText('Tour 1')).toBeInTheDocument();
    expect(within(preview).getByText('Tour 2')).toBeInTheDocument();
    expect(within(preview).queryByText('Finale')).toBeNull();
  });

  it('shows third-place block under the final column when enabled', () => {
    const onChange = vi.fn();
    render(
      <CupTreeFormatParams
        state={{
          ...defaultSkeletonForm('Cup'),
          firstRoundConfrontations: 4,
          cupRoundCount: 3,
          thirdPlace: true,
        }}
        onChange={onChange}
      />,
    );
    expect(screen.getByText('3e')).toBeInTheDocument();
  });

  it('shows +N overflow on first round with many matches', () => {
    const onChange = vi.fn();
    render(
      <CupTreeFormatParams
        state={{
          ...defaultSkeletonForm('Cup'),
          firstRoundConfrontations: 48,
          cupRoundCount: 2,
          thirdPlace: false,
        }}
        onChange={onChange}
      />,
    );
    expect(screen.getByText('+44')).toBeInTheDocument();
  });

  it('hides third place when structurally unavailable for 12-team custom shape', () => {
    let state = {
      ...defaultSkeletonForm('Cup'),
      firstRoundConfrontations: 6,
      cupRoundCount: 3,
      thirdPlace: false,
    };
    const onChange = vi.fn((next: typeof state) => {
      state = next;
    });

    const { rerender } = render(
      <CupTreeFormatParams state={state} onChange={onChange} />,
    );

    expect(state.firstRoundConfrontations).toBe(6);
    expect(state.cupRoundCount).toBe(3);

    rerender(<CupTreeFormatParams state={state} onChange={onChange} />);
    expect(screen.queryByRole('switch', { name: 'Petite finale' })).toBeNull();
  });

  it('renders two slots per visible confrontation brick', () => {
    const onChange = vi.fn();
    const { container } = render(
      <CupTreeFormatParams
        state={{
          ...defaultSkeletonForm('Cup'),
          firstRoundConfrontations: 4,
          cupRoundCount: 3,
          thirdPlace: false,
        }}
        onChange={onChange}
      />,
    );
    const firstRoundColumn = container.querySelector(
      '.structure-cup-mini-column[data-round="1"]',
    );
    expect(firstRoundColumn).not.toBeNull();
    const matches = firstRoundColumn!.querySelectorAll(
      '.structure-cup-mini-column__match',
    );
    expect(matches.length).toBe(4);
    for (const match of matches) {
      expect(
        match.querySelectorAll('.structure-cup-mini-column__slot'),
      ).toHaveLength(2);
    }
  });

  it('custom value 96 teams yields five round tiles and valid submit', async () => {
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
    onChange({
      ...state,
      firstRoundConfrontations: 48,
      cupRoundCount: cupRoundCountOptions(48).at(-1)!,
      thirdPlace: false,
      cupFirstRoundTeamInputInvalid: false,
    });
    rerender(<CupTreeFormatParams state={state} onChange={onChange} />);

    expect(firstRoundTeamCount(48)).toBe(96);
    expect(cupRoundCountOptions(48)).toEqual([1, 2, 3, 4, 5]);
    expect(isValidCupTreeShape(48, 5, false)).toBe(true);
  });

  it('custom input clamps above max teams on blur', async () => {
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
    await user.type(input, '300');
    await user.tab();

    const last = onChange.mock.calls.at(-1)?.[0] as typeof state | undefined;
    expect(last?.firstRoundConfrontations).toBe(MAX_FIRST_ROUND_CONFRONTATIONS);
    expect(isValidCupTreeShape(129, 1, false)).toBe(false);
    rerender(<CupTreeFormatParams state={state} onChange={onChange} />);
    expect(screen.getByRole('button', { name: 'Augmenter' })).toBeDisabled();
  });

  it('blocks submit for odd custom team count', async () => {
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
    await user.type(input, '7');
    rerender(<CupTreeFormatParams state={state} onChange={onChange} />);

    const alert = screen.getByRole('alert');
    expect(alert).toHaveTextContent(
      "Un tableau à élimination directe requiert un nombre d'équipes pair.",
    );
    expect(skeletonStepValid(state)).toBe(false);
  });

  it('keeps round count when switching teams within max (arbitrage B)', async () => {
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
    const eightTeams = screen.getByRole('radio', {
      name: '8 · 4 confrontations',
    });
    await user.click(eightTeams);
    expect(state.cupRoundCount).toBe(2);
  });

  it('clamps round count when teams shrink below current round max (arbitrage B)', async () => {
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
    const fourTeams = screen.getByRole('radio', {
      name: '4 · 2 confrontations',
    });
    await user.click(fourTeams);
    expect(state.firstRoundConfrontations).toBe(2);
    expect(state.cupRoundCount).toBe(2);
    expect(cupRoundCountOptions(2)).toEqual([1, 2]);
  });

  it('keeps disabled team tiles same height with short entry-cap copy', () => {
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
    const group = container.querySelector('.structure-cup-shape__team-tiles');
    expect(group).not.toBeNull();
    const capCopy = within(group as HTMLElement).getAllByText(
      'Max. 24 équipes',
    )[0]!;
    const disabled = capCopy.closest('.ds-choice-tile');
    expect(disabled).not.toBeNull();
    expect(disabled).toHaveAttribute('data-disabled', 'true');
    const descriptions = within(group as HTMLElement).getAllByText(
      /confrontations|Max\./,
      { selector: '.ds-choice-tile__description' },
    );
    expect(descriptions.length).toBeGreaterThan(0);
    for (const description of descriptions) {
      expect(description).toHaveClass('ds-choice-tile__description');
    }
    expect(structureDialogsCss).toMatch(
      /\.structure-cup-shape__team-tiles \.ds-choice-tile__description[\s\S]*?white-space:\s*nowrap/,
    );
    expect(structureDialogsCss).toMatch(
      /\.structure-cup-shape__team-tiles \.ds-choice-tile[\s\S]*?min-height:\s*var\(--control-height\)/,
    );
  });

  it('does not focus custom input when mounted already on custom teams', () => {
    const onChange = vi.fn();
    render(
      <CupTreeFormatParams
        state={{
          ...defaultSkeletonForm('Cup'),
          firstRoundConfrontations: 5,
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

  it('keeps custom tile height aligned with quick team tiles', async () => {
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
    const quick = screen.getByRole('radio', { name: '4 · 2 confrontations' });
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
    expect(root.querySelector('.ds-choice-tile__check')).toBe(check);
  });

  it('lays out team tiles with count then confrontations in the label row', () => {
    const onChange = vi.fn();
    const { container } = render(
      <CupTreeFormatParams
        state={{
          ...defaultSkeletonForm('Cup'),
          firstRoundConfrontations: 4,
          cupRoundCount: 3,
          thirdPlace: false,
        }}
        onChange={onChange}
      />,
    );
    const group = container.querySelector('.structure-cup-shape__team-tiles');
    expect(group).not.toBeNull();
    const tile = within(group as HTMLElement).getByRole('radio', {
      name: '8 · 4 confrontations',
    });
    const label = tile.querySelector('.ds-choice-tile__label');
    expect(label).not.toBeNull();
    expect(label!.children[0]).toHaveClass('ds-choice-tile__title-row');
    expect(label!.children[1]).toHaveClass('ds-choice-tile__description');
    expect(within(tile).getByText('8', { selector: '.ds-choice-tile__title' }));
    expect(within(tile).getByText('4 confrontations'));
    const check = tile.querySelector('.ds-choice-tile__check');
    expect(check).not.toBeNull();
    expect(tile).toContainElement(check as HTMLElement);
  });

  it('focuses custom input on first select from a quick team tile', async () => {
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
    await user.click(
      screen.getByRole('radio', { name: '16 · 8 confrontations' }),
    );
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

    const teamGroup = screen.getByRole('radiogroup', {
      name: "Nombre d'équipes",
    });
    for (const radio of within(teamGroup).getAllByRole('radio')) {
      if (radio instanceof HTMLButtonElement) {
        expect(radio).toBeDisabled();
      } else {
        expect(radio).toHaveAttribute('aria-disabled', 'true');
      }
    }
    expect(screen.queryByRole('textbox')).toBeNull();
    expect(
      screen.getByText(
        "Le nombre d'équipes du tour 1 est figé ; utilisez Reconstruire pour le modifier.",
      ),
    ).toBeInTheDocument();
  });
});
