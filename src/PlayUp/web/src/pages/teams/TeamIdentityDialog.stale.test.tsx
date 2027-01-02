import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { renameCompetitionEntry, updateEntryPresentation } from '../../api';
import type { StructureEntry } from '../../types';
import { TeamIdentityDialog } from './TeamIdentityDialog';

vi.mock('../../api', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../../api')>()),
  renameCompetitionEntry: vi.fn().mockResolvedValue({}),
  updateEntryPresentation: vi.fn().mockResolvedValue({}),
}));

const entry: StructureEntry = {
  entryId: 'e1',
  displayName: 'FC Test',
  shortName: 'TST',
  status: 'Active',
  logoMediaId: null,
  primaryColor: null,
  secondaryColor: null,
  presentationVersion: 'v1',
};

function renderEdit() {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  const dialog = (current: StructureEntry) => (
    <QueryClientProvider client={queryClient}>
      <TeamIdentityDialog
        mode="edit"
        competitionId="c1"
        entry={current}
        entries={[current]}
        open
        onClose={vi.fn()}
      />
    </QueryClientProvider>
  );
  const { rerender } = render(dialog(entry));
  return { refresh: (next: StructureEntry) => rerender(dialog(next)) };
}

describe('TeamIdentityDialog outdated data', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('sends the version read when typing started, keeping the input', async () => {
    const user = userEvent.setup();
    const { refresh } = renderEdit();
    const short = screen.getByDisplayValue('TST');
    await user.clear(short);
    await user.type(short, 'ABC');

    refresh({ ...entry, primaryColor: '#111111', presentationVersion: 'v2' });
    await user.click(screen.getByRole('button', { name: 'Enregistrer' }));

    await waitFor(() => {
      expect(updateEntryPresentation).toHaveBeenCalledWith(
        'c1',
        'e1',
        expect.objectContaining({ shortName: 'ABC', expectedVersion: 'v1' }),
      );
    });
  });

  it('renames without resending the presentation', async () => {
    const user = userEvent.setup();
    renderEdit();
    const name = screen.getByDisplayValue('FC Test');
    await user.clear(name);
    await user.type(name, 'Renamed FC');

    await user.click(screen.getByRole('button', { name: 'Enregistrer' }));

    await waitFor(() => {
      expect(renameCompetitionEntry).toHaveBeenCalled();
    });
    expect(updateEntryPresentation).not.toHaveBeenCalled();
  });
});
