import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { StructureIntentEditorShell } from './StructureIntentEditorShell';

function shellProps(
  overrides: Partial<Parameters<typeof StructureIntentEditorShell>[0]> = {},
) {
  return {
    open: true,
    onRequestClose: vi.fn(),
    title: 'Intent editor',
    closeLabel: 'Close',
    closeDisabled: false,
    discardOpen: false,
    onDiscardCancel: vi.fn(),
    onDiscardConfirm: vi.fn(),
    discardCopy: {
      title: 'Discard',
      message: 'Lose changes?',
      confirmLabel: 'Discard',
      cancelLabel: 'Cancel',
      closeLabel: 'Close',
    },
    cancelLabel: 'Cancel',
    saveLabel: 'Save',
    savingLabel: 'Saving',
    savePending: false,
    saveDisabled: false,
    saveDirty: true,
    onSave: vi.fn(),
    figuresBanner: <div data-testid="figures">Facts</div>,
    children: <p>Body</p>,
    ...overrides,
  };
}

describe('StructureIntentEditorShell', () => {
  it('renders dialog chrome with fixed height and shared footer actions', () => {
    const onSave = vi.fn();
    render(
      <StructureIntentEditorShell
        {...shellProps({ onSave })}
        footerStatus={<p role="alert">Blocked</p>}
      />,
    );

    const dialog = document.querySelector('.ds-dialog');
    expect(dialog).toHaveAttribute('data-height', 'fixed');
    expect(screen.getByTestId('figures')).toBeInTheDocument();
    expect(screen.getByText('Body')).toBeInTheDocument();
    expect(screen.getByRole('alert')).toHaveTextContent('Blocked');

    const save = screen.getByRole('button', { name: 'Save' });
    expect(save).toBeEnabled();
  });

  it('opens discard confirmation without closing the editor', async () => {
    const user = userEvent.setup();
    render(
      <StructureIntentEditorShell
        {...shellProps({
          discardOpen: true,
          closeDisabled: true,
        })}
      />,
    );

    expect(
      screen.getByRole('dialog', { name: 'Intent editor' }),
    ).toBeInTheDocument();
    expect(screen.getByRole('dialog', { name: 'Discard' })).toBeInTheDocument();

    const discardDialog = screen.getByRole('dialog', { name: 'Discard' });
    await user.click(
      within(discardDialog).getByRole('button', { name: 'Cancel' }),
    );
    expect(
      screen.getByRole('dialog', { name: 'Intent editor' }),
    ).toBeInTheDocument();
  });
});
