import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useRef, useState } from 'react';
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

  it('shows LoadingState with accessible preview label while loading', async () => {
    vi.mocked(getSwissNextRoundPreview).mockImplementation(
      () => new Promise(() => {}),
    );
    renderDialog();

    const status = await screen.findByRole('status');
    expect(status).toHaveClass('ds-wait');
    expect(status).toHaveClass('ds-wait--region');
    expect(status).toHaveTextContent(
      /Chargement de l'aperçu|Chargement de l’aperçu|Loading.*preview/i,
    );
  });

  it('uses edit-dialog chrome: subtitle, footer icons, large panel', async () => {
    vi.mocked(getSwissNextRoundPreview).mockResolvedValue(readyPreview);
    renderDialog();

    await screen.findByText('Team A');
    expect(
      screen.getByText(
        /Vérifiez les appariements proposés|Review the proposed pairings/i,
      ),
    ).toBeInTheDocument();
    const dialog = screen.getByRole('dialog');
    expect(dialog.closest('.ds-dialog')?.getAttribute('data-size')).toBe('lg');
    const cancel = screen.getByRole('button', { name: /Annuler|Cancel/i });
    const create = screen.getByRole('button', {
      name: /Créer le tour|Create round/i,
    });
    expect(cancel.querySelector('svg')).toBeTruthy();
    expect(create.querySelector('svg')).toBeTruthy();
  });

  it('shows standings beside teams and on bye when provided', async () => {
    vi.mocked(getSwissNextRoundPreview).mockResolvedValue({
      ...readyPreview,
      standings: [
        { entryId: 'h1', rank: 1, points: 6 },
        { entryId: 'a1', rank: 2, points: 1 },
        { entryId: 'e-bye', rank: 3, points: 0 },
      ],
    });
    renderDialog();
    await screen.findByText('Team A');
    expect(
      document.querySelectorAll('.structure-swiss-preview-standing-mark'),
    ).toHaveLength(3);
    expect(screen.queryByText(/6\s*pts?/i)).not.toBeInTheDocument();
    expect(document.querySelector('.pu-match-row__team-stack')).toBeTruthy();
  });

  it('omits standings marks when preview has no standings', async () => {
    vi.mocked(getSwissNextRoundPreview).mockResolvedValue(readyPreview);
    renderDialog();
    await screen.findByText('Team A');
    expect(
      document.querySelector('.structure-swiss-preview-standing-mark'),
    ).toBeNull();
  });

  it('shows pairings, bye, and sends preview fingerprint on create', async () => {
    vi.mocked(getSwissNextRoundPreview).mockResolvedValue(readyPreview);
    vi.mocked(generateNextSwissRound).mockResolvedValue({
      roundIndex: 2,
      createdCount: 4,
      attachedMatchIds: ['m1'],
      byeEntryId: 'e-bye',
    });
    const user = userEvent.setup();
    const { onClose } = renderDialog();

    await screen.findByText('Team A');
    expect(screen.getByText('Team B')).toBeInTheDocument();
    expect(document.querySelector('.draw-slot-rows')).toBeInTheDocument();
    expect(screen.queryByText(/H vs A/i)).not.toBeInTheDocument();
    const pairings = document.querySelector(
      '.structure-swiss-preview-dialog__pairings',
    )!;
    expect(pairings.querySelector('.pu-match-row__score')?.textContent).toMatch(
      /vs/i,
    );
    expect(document.querySelector('.pu-match-row--teams-vs')).toBeTruthy();
    expect(
      screen.getByText(
        /Vérifiez les appariements proposés|Review the proposed pairings/i,
      ),
    ).toBeInTheDocument();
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

    await screen.findByText(
      /conditions listées ci-dessous|conditions listed below/i,
    );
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

  it('reloads preview on generation failure without auto-retrying create', async () => {
    vi.mocked(getSwissNextRoundPreview)
      .mockResolvedValueOnce(readyPreview)
      .mockResolvedValueOnce({
        ...readyPreview,
        previewFingerprint: 'fp-regenerated',
      });
    vi.mocked(generateNextSwissRound).mockRejectedValue(
      new ApiError(
        409,
        'failed',
        'failed',
        'Application.SwissRoundGenerationFailure',
      ),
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
  });

  it('clears stale notice when starting a new create attempt', async () => {
    vi.mocked(getSwissNextRoundPreview)
      .mockResolvedValueOnce(readyPreview)
      .mockResolvedValueOnce({
        ...readyPreview,
        previewFingerprint: 'fp-new',
      })
      .mockResolvedValue(readyPreview);
    vi.mocked(generateNextSwissRound)
      .mockRejectedValueOnce(
        new ApiError(
          409,
          'stale',
          'stale',
          'Application.SwissRoundPreviewStale',
        ),
      )
      .mockResolvedValue({
        roundIndex: 2,
        createdCount: 4,
        attachedMatchIds: ['m1'],
        byeEntryId: 'e-bye',
      });
    const user = userEvent.setup();
    renderDialog();

    await screen.findByText('Team A');
    await user.click(
      screen.getByRole('button', { name: /Créer le tour|Create round/i }),
    );
    await screen.findByText(/appariements ont changé|Pairings changed/i);

    await user.click(
      screen.getByRole('button', { name: /Créer le tour|Create round/i }),
    );

    await waitFor(() => {
      expect(
        screen.queryByText(/appariements ont changé|Pairings changed/i),
      ).not.toBeInTheDocument();
    });
    expect(generateNextSwissRound).toHaveBeenCalledTimes(2);
  });

  it('closes on Escape and returns focus to the trigger ref', async () => {
    vi.mocked(getSwissNextRoundPreview).mockResolvedValue(readyPreview);

    function Harness() {
      const [open, setOpen] = useState(false);
      const triggerRef = useRef<HTMLButtonElement>(null);
      const client = new QueryClient({
        defaultOptions: { queries: { retry: false } },
      });
      return (
        <QueryClientProvider client={client}>
          <button ref={triggerRef} type="button" onClick={() => setOpen(true)}>
            Ouvrir aperçu
          </button>
          <SwissNextRoundPreviewDialog
            open={open}
            competitionId={competitionId}
            stageId={stageId}
            onClose={() => setOpen(false)}
            returnFocusRef={triggerRef}
          />
        </QueryClientProvider>
      );
    }

    const user = userEvent.setup();
    render(<Harness />);
    const trigger = screen.getByRole('button', { name: 'Ouvrir aperçu' });
    await user.click(trigger);
    await screen.findByRole('dialog');
    await user.keyboard('{Escape}');
    await waitFor(() => {
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    });
    expect(trigger).toHaveFocus();
  });

  it('shows submit error when stale refetch fails instead of stale notice', async () => {
    vi.mocked(getSwissNextRoundPreview)
      .mockResolvedValueOnce(readyPreview)
      .mockRejectedValueOnce(new ApiError(500, 'down', 'down', 'ServerError'));
    vi.mocked(generateNextSwissRound).mockRejectedValue(
      new ApiError(409, 'stale', 'stale', 'Application.SwissRoundPreviewStale'),
    );
    const user = userEvent.setup();
    renderDialog();

    await screen.findByText('Team A');
    await user.click(
      screen.getByRole('button', { name: /Créer le tour|Create round/i }),
    );

    await waitFor(() => {
      expect(getSwissNextRoundPreview).toHaveBeenCalledTimes(2);
    });
    expect(
      screen.queryByText(/appariements ont changé|Pairings changed/i),
    ).not.toBeInTheDocument();
    expect(generateNextSwissRound).toHaveBeenCalledTimes(1);
    expect(screen.getByText('Team A')).toBeInTheDocument();
  });

  it('shows blockers, not the stale notice, when the reload is not ready', async () => {
    vi.mocked(getSwissNextRoundPreview)
      .mockResolvedValueOnce(readyPreview)
      .mockResolvedValueOnce({
        ...readyPreview,
        ready: false,
        blockerCodes: ['SwissAwaitingRoundResults'],
        pairs: [],
        bye: null,
        previewFingerprint: null,
      });
    vi.mocked(generateNextSwissRound).mockRejectedValue(
      new ApiError(
        409,
        'failed',
        'failed',
        'Application.SwissRoundGenerationFailure',
      ),
    );
    const invalidate = vi.spyOn(QueryClient.prototype, 'invalidateQueries');
    const user = userEvent.setup();
    const { onClose } = renderDialog();

    await screen.findByText('Team A');
    invalidate.mockClear();
    await user.click(
      screen.getByRole('button', { name: /Créer le tour|Create round/i }),
    );

    await screen.findByText(/résultats du tour en cours|current Swiss round/i);
    expect(
      screen.queryByText(/appariements ont changé|Pairings changed/i),
    ).not.toBeInTheDocument();
    await waitFor(() => expect(invalidate).toHaveBeenCalled());
    expect(onClose).not.toHaveBeenCalled();
    invalidate.mockRestore();
  });
});
