import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { generateNextSwissRound, getSwissNextRoundPreview } from '../../../api';
import { ApiError } from '../../../api/http';
import type { SwissNextRoundPreview } from '../../../types';
import { SwissNextRoundPreviewDialog } from './SwissNextRoundPreviewDialog';

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  return {
    ...actual,
    getSwissNextRoundPreview: vi.fn(),
    generateNextSwissRound: vi.fn(),
  };
});

const competitionId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';
const stageId = 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb';

const readyPreview: SwissNextRoundPreview = {
  ready: true,
  blockerCodes: [],
  nextRoundIndex: 2,
  generatedRoundCount: 1,
  plannedRoundCount: 3,
  pairs: [
    {
      homeEntryId: 'h1',
      homeDisplayName: 'Team A',
      awayEntryId: 'a1',
      awayDisplayName: 'Team B',
    },
  ],
  bye: { entryId: 'e-bye', displayName: 'Team C' },
  previewFingerprint: 'fp-abc',
};

function renderDialog(open = true) {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  const onClose = vi.fn();
  render(
    <QueryClientProvider client={client}>
      <SwissNextRoundPreviewDialog
        open={open}
        competitionId={competitionId}
        stageId={stageId}
        onClose={onClose}
      />
    </QueryClientProvider>,
  );
  return { onClose, client };
}

describe('SwissNextRoundPreviewDialog', () => {
  beforeEach(() => {
    vi.mocked(getSwissNextRoundPreview).mockReset();
    vi.mocked(generateNextSwissRound).mockReset();
  });

  it('shows pairings, bye, and sends preview fingerprint on create', async () => {
    vi.mocked(getSwissNextRoundPreview).mockResolvedValue(readyPreview);
    vi.mocked(generateNextSwissRound).mockResolvedValue({
      roundIndex: 2,
      createdCount: 4,
      attachedMatchIds: ['m1'],
      byeEntryId: 'e-bye',
      alreadyComplete: false,
    });
    const user = userEvent.setup();
    const { onClose } = renderDialog();

    await screen.findByText('Team A');
    expect(screen.getByText('Team B')).toBeInTheDocument();
    expect(screen.getByText(/Team C/)).toBeInTheDocument();
    expect(screen.getByText(/Exempt/i)).toBeInTheDocument();

    await user.click(
      screen.getByRole('button', { name: /Créer le tour|Create round/i }),
    );

    await waitFor(() => {
      expect(generateNextSwissRound).toHaveBeenCalledWith(stageId, 'fp-abc');
    });
    expect(generateNextSwissRound).toHaveBeenCalledTimes(1);
    await waitFor(() => expect(onClose).toHaveBeenCalled());
  });

  it('shows server blockers when preview is not ready', async () => {
    vi.mocked(getSwissNextRoundPreview).mockResolvedValue({
      ...readyPreview,
      ready: false,
      blockerCodes: ['SwissAwaitingRoundResults'],
      pairs: [],
      bye: null,
      previewFingerprint: null,
    });
    renderDialog();

    await screen.findByText(/n’est pas possible|cannot be generated/i);
    expect(
      screen.getByText(/résultats du tour en cours|current Swiss round/i),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole('button', { name: /Créer le tour|Create round/i }),
    ).toBeNull();
  });

  it('reloads preview on stale fingerprint without auto-retry', async () => {
    vi.mocked(getSwissNextRoundPreview)
      .mockResolvedValueOnce(readyPreview)
      .mockResolvedValueOnce({
        ...readyPreview,
        previewFingerprint: 'fp-new',
        pairs: [
          {
            homeEntryId: 'h2',
            homeDisplayName: 'Team X',
            awayEntryId: 'a2',
            awayDisplayName: 'Team Y',
          },
        ],
        bye: null,
      });
    vi.mocked(generateNextSwissRound).mockRejectedValue(
      new ApiError(409, 'stale', 'stale', 'Application.SwissRoundPreviewStale'),
    );
    const user = userEvent.setup();
    renderDialog();

    await screen.findByText('Team A');
    await user.click(
      screen.getByRole('button', { name: /Créer le tour|Create round/i }),
    );

    await screen.findByText(/appariements ont changé|Pairings changed/i);
    await waitFor(() => {
      expect(getSwissNextRoundPreview).toHaveBeenCalledTimes(2);
    });
    expect(generateNextSwissRound).toHaveBeenCalledTimes(1);
    await screen.findByText('Team X');
  });

  it('closes on alreadyComplete success', async () => {
    vi.mocked(getSwissNextRoundPreview).mockResolvedValue(readyPreview);
    vi.mocked(generateNextSwissRound).mockResolvedValue({
      roundIndex: 2,
      createdCount: 0,
      attachedMatchIds: [],
      byeEntryId: null,
      alreadyComplete: true,
    });
    const user = userEvent.setup();
    const { onClose } = renderDialog();

    await screen.findByText('Team A');
    await user.click(
      screen.getByRole('button', { name: /Créer le tour|Create round/i }),
    );
    await waitFor(() => expect(onClose).toHaveBeenCalled());
  });
});
