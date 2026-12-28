import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { StructureEntry, StructureView } from '../../types';
import { TeamIdentityDialog } from './TeamIdentityDialog';

vi.mock('../../api', () => ({
  addCompetitionEntry: vi.fn().mockResolvedValue({}),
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
};

const data = {
  competitionId: 'c1',
  participants: { entries: [entry] },
} as unknown as StructureView;

function renderAdd() {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  const onClose = vi.fn();
  render(
    <QueryClientProvider client={queryClient}>
      <TeamIdentityDialog mode="add" data={data} open onClose={onClose} />
    </QueryClientProvider>,
  );
  return { onClose };
}

function renderEdit() {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  const onClose = vi.fn();
  render(
    <QueryClientProvider client={queryClient}>
      <TeamIdentityDialog
        mode="edit"
        competitionId="c1"
        entry={entry}
        entries={[entry]}
        open
        onClose={onClose}
      />
    </QueryClientProvider>,
  );
  return { onClose };
}

describe('TeamIdentityDialog', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('derives short name from display name in add mode until short name is edited', async () => {
    const user = userEvent.setup();
    renderAdd();

    const name = screen.getByPlaceholderText(/Ex\./i);
    await user.type(name, 'Olympique Paris');

    const short = screen.getByRole('textbox', {
      name: 'Nom court',
    }) as HTMLInputElement;
    expect(short.value).toBe('OP');

    await user.clear(short);
    await user.type(short, 'OL');
    await user.type(name, ' FC');
    expect(short.value).toBe('OL');
  });

  it('does not change short name when display name changes in edit mode', async () => {
    const user = userEvent.setup();
    renderEdit();

    const name = screen.getByDisplayValue('FC Test');
    await user.clear(name);
    await user.type(name, 'Renamed FC');

    const short = screen.getByDisplayValue('TST') as HTMLInputElement;
    expect(short.value).toBe('TST');
  });

  it('submits edit rename only when display name changed', async () => {
    const user = userEvent.setup();
    const api = await import('../../api');
    renderEdit();

    await user.click(screen.getByRole('button', { name: 'Enregistrer' }));

    await waitFor(() => {
      expect(api.renameCompetitionEntry).not.toHaveBeenCalled();
      expect(api.updateEntryPresentation).toHaveBeenCalled();
    });
  });
});
