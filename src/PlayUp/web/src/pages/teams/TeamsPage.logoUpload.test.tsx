import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  addCompetitionEntry,
  fetchStructureView,
  updateEntryPresentation,
  uploadMedia,
} from '../../api';
import type { StructureView } from '../../types';
import { structureReadiness } from '../../test/structureTestFixtures';
import { resizeLogo, UnreadableImageError } from './resizeLogo';
import { TeamsPage } from './TeamsPage';

vi.mock('../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../api')>();
  return {
    ...actual,
    fetchStructureView: vi.fn(),
    addCompetitionEntry: vi.fn(),
    updateEntryPresentation: vi.fn(),
    uploadMedia: vi.fn(),
  };
});

// jsdom cannot decode images; resizeLogo has its own tests.
vi.mock('./resizeLogo', async (importOriginal) => {
  const actual = await importOriginal<typeof import('./resizeLogo')>();
  return {
    ...actual,
    resizeLogo: vi.fn((file: File) => Promise.resolve(file)),
  };
});

const competitionId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';
const entryId = 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb';
const mediaId = 'cccccccc-cccc-cccc-cccc-cccccccccccc';

const view: StructureView = {
  competitionId,
  name: 'Spring Cup',
  status: 'Draft',
  participants: {
    activeCount: 1,
    occupyingCount: 1,
    entries: [
      {
        entryId,
        displayName: 'Alpha',
        shortName: 'ALP',
        status: 'Active',
        declaredMembers: [],
      },
    ],
  },
  format: {
    kind: null,
    primaryStageId: null,
    primaryStageName: null,
    primaryStageStatus: null,
  },
  regulation: {
    version: 'regulation-v1',
    minimumTeams: 2,
    maximumTeams: 64,
    durationPerPeriod: 45,
    numberOfPeriods: 2,
    winPoints: 3,
    drawPoints: 1,
    lossPoints: 0,
  },
  structure: {
    groupCount: 0,
    roundCount: 0,
    matchdayCount: 0,
    slotCount: 0,
    hasDrawRules: false,
    numberOfPots: null,
    matchGenerationFormat: 'SingleRoundRobin',
  },
  actions: ['AddEntry', 'RenameEntry', 'DeleteEntry'],
  readiness: structureReadiness({ blockers: ['InsufficientParticipants'] }),
  stages: [],
};

function renderTeamsPage() {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: { retry: false },
      mutations: { retry: false },
    },
  });
  render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter
        initialEntries={[`/competitions/${competitionId}/teams/${entryId}`]}
      >
        <Routes>
          <Route
            path="/competitions/:competitionId/teams/:entryId"
            element={<TeamsPage />}
          />
          <Route
            path="/competitions/:competitionId/teams"
            element={<TeamsPage />}
          />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

/** Each upload stays pending until the test resolves it. */
function holdUploads() {
  const uploads: {
    resolve: (value: { id: string }) => void;
    signal: AbortSignal | undefined;
  }[] = [];
  vi.mocked(uploadMedia).mockImplementation(
    (_file, signal) =>
      new Promise((resolve) => {
        uploads.push({ resolve, signal });
      }),
  );
  return uploads;
}

async function chooseLogo(user: UserEvent, dialog: HTMLElement, size = 1) {
  const input = dialog.querySelector<HTMLInputElement>('input[type="file"]');
  await user.upload(
    input!,
    new File([new Uint8Array(size)], 'logo.png', { type: 'image/png' }),
  );
}

async function typeName(user: UserEvent, dialog: HTMLElement, value: string) {
  await user.type(
    within(dialog).getByRole('textbox', {
      name: (name) => name.replace(/\s*\*$/, '').trim() === 'Nom',
    }),
    value,
  );
}

const dialogs = [
  {
    label: 'add dialog',
    openName: /Ajouter une équipe/i,
    submitName: 'Ajouter',
    fill: (user: UserEvent, dialog: HTMLElement) =>
      typeName(user, dialog, 'Gamma'),
    save: vi.mocked(addCompetitionEntry),
    savedLogo: () =>
      vi.mocked(addCompetitionEntry).mock.calls[0]?.[1].logoMediaId,
  },
  {
    label: 'identity dialog',
    openName: /Modifier l’identité/i,
    submitName: 'Enregistrer',
    fill: async () => {},
    save: vi.mocked(updateEntryPresentation),
    savedLogo: () =>
      vi.mocked(updateEntryPresentation).mock.calls[0]?.[2].logoMediaId,
  },
];

describe.each(dialogs)('logo upload in the $label', (kind) => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(fetchStructureView).mockResolvedValue(view);
    vi.mocked(addCompetitionEntry).mockResolvedValue(view);
    vi.mocked(updateEntryPresentation).mockResolvedValue(view);
    URL.createObjectURL = vi.fn(() => 'blob:logo');
    URL.revokeObjectURL = vi.fn();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  async function openDialog(user: UserEvent) {
    await user.click(
      await screen.findByRole('button', { name: kind.openName }),
    );
    return screen.findByRole('dialog');
  }

  it('cannot be submitted until the upload ends', async () => {
    const user = userEvent.setup();
    const uploads = holdUploads();
    renderTeamsPage();

    const dialog = await openDialog(user);
    await kind.fill(user, dialog);
    await chooseLogo(user, dialog);
    const submit = within(dialog).getByRole('button', {
      name: kind.submitName,
    });
    expect(submit).toBeDisabled();
    await user.type(within(dialog).getAllByRole('textbox')[0], '{Enter}');
    expect(kind.save).not.toHaveBeenCalled();

    await act(async () => uploads[0].resolve({ id: mediaId }));
    expect(submit).toBeEnabled();
    await user.click(submit);

    await waitFor(() => expect(kind.save).toHaveBeenCalledTimes(1));
    expect(kind.savedLogo()).toBe(mediaId);
  });

  it('sends the resized logo, not the chosen file', async () => {
    const user = userEvent.setup();
    const resized = new File(['small'], 'logo.png', { type: 'image/png' });
    vi.mocked(resizeLogo).mockResolvedValueOnce(resized);
    holdUploads();
    renderTeamsPage();

    const dialog = await openDialog(user);
    await chooseLogo(user, dialog);

    expect(vi.mocked(uploadMedia).mock.calls[0]?.[0]).toBe(resized);
  });

  it('explains an unreadable image and sends nothing', async () => {
    const user = userEvent.setup();
    vi.mocked(resizeLogo).mockRejectedValueOnce(new UnreadableImageError());
    renderTeamsPage();

    const dialog = await openDialog(user);
    await kind.fill(user, dialog);
    await chooseLogo(user, dialog);

    expect(
      within(dialog).getByText(/Impossible de lire cette image/),
    ).toBeInTheDocument();
    expect(uploadMedia).not.toHaveBeenCalled();
    expect(
      within(dialog).getByRole('button', { name: kind.submitName }),
    ).toBeEnabled();
  });

  it('sends a file of exactly 2 MiB', async () => {
    const user = userEvent.setup();
    holdUploads();
    renderTeamsPage();

    const dialog = await openDialog(user);
    await chooseLogo(user, dialog, 2 * 1024 * 1024);

    expect(uploadMedia).toHaveBeenCalledTimes(1);
  });

  it('refuses a file over 2 MiB without sending it', async () => {
    const user = userEvent.setup();
    renderTeamsPage();

    const dialog = await openDialog(user);
    await kind.fill(user, dialog);
    await chooseLogo(user, dialog, 2 * 1024 * 1024 + 1);

    expect(uploadMedia).not.toHaveBeenCalled();
    expect(
      within(dialog).getByText(/Le fichier est trop volumineux/),
    ).toBeInTheDocument();
    expect(
      within(dialog).getByRole('button', { name: kind.submitName }),
    ).toBeEnabled();
  });

  it('cancels the upload on close and ignores a late result', async () => {
    const user = userEvent.setup();
    const uploads = holdUploads();
    renderTeamsPage();

    const first = await openDialog(user);
    await chooseLogo(user, first);
    await user.click(within(first).getByRole('button', { name: 'Fermer' }));
    const confirm = await screen.findByRole('dialog', {
      name: 'Quitter sans enregistrer ?',
    });
    await user.click(
      within(confirm).getByRole('button', {
        name: 'Abandonner',
      }),
    );
    await waitFor(() =>
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument(),
    );
    expect(uploads[0].signal?.aborted).toBe(true);

    const second = await openDialog(user);
    await kind.fill(user, second);
    await act(async () => uploads[0].resolve({ id: mediaId }));
    await user.click(
      within(second).getByRole('button', { name: kind.submitName }),
    );

    await waitFor(() => expect(kind.save).toHaveBeenCalledTimes(1));
    expect(kind.savedLogo() ?? null).toBeNull();
  });
});
