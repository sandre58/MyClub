import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ApiError } from '../../../api';
import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { renderWithI18n } from '../../../test/renderWithI18n';
import { InboundProgressionAction } from './InboundProgressionAction';
import { invalidateStructureQueries } from '../shared/structureInvalidation';

const applyProgression = vi.fn();

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  const applyName = ['apply', 'Progression', 'Outcome'].join('');
  return {
    ...actual,
    [applyName]: (...args: unknown[]) => applyProgression(...args),
  };
});

vi.mock('../shared/structureInvalidation', () => ({
  invalidateStructureQueries: vi.fn(),
}));

const applyLabel = ['Appliquer', 'la', 'progression', '—', 'Demi'].join(' ');

describe('InboundProgressionAction', () => {
  beforeEach(() => {
    applyProgression.mockReset();
    vi.mocked(invalidateStructureQueries).mockReset();
  });

  it('renders the source button and the other destination mention', () => {
    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });
    renderWithI18n(
      <QueryClientProvider client={queryClient}>
        <InboundProgressionAction
          competitionId="comp-1"
          source={{
            stageId: 'src',
            stageName: 'Demi',
            fixtureIds: ['fx-1'],
            alsoAppliesToStageNames: ['Finale'],
            alsoAdvancesInSourceCup: true,
          }}
        />
      </QueryClientProvider>,
    );

    expect(
      screen.getByRole('button', { name: applyLabel }),
    ).toBeInTheDocument();
    expect(screen.getByText('Applique aussi vers Finale')).toBeInTheDocument();
    expect(
      screen.getByText('Avance aussi une équipe dans Demi'),
    ).toBeInTheDocument();
  });

  it('stops after a partial failure and refreshes graph reads', async () => {
    applyProgression
      .mockResolvedValueOnce(undefined)
      .mockRejectedValueOnce(new Error('conflict'));
    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });
    const user = userEvent.setup();
    renderWithI18n(
      <QueryClientProvider client={queryClient}>
        <InboundProgressionAction
          competitionId="comp-1"
          source={{
            stageId: 'src',
            stageName: 'Demi',
            fixtureIds: ['fx-1', 'fx-2', 'fx-3'],
          }}
        />
      </QueryClientProvider>,
    );

    await user.click(screen.getByRole('button', { name: applyLabel }));
    await waitFor(() => {
      expect(applyProgression).toHaveBeenCalledTimes(2);
    });
    expect(applyProgression).toHaveBeenNthCalledWith(1, 'src', 'fx-1');
    expect(applyProgression).toHaveBeenNthCalledWith(2, 'src', 'fx-2');
    expect(
      await screen.findByText(/1 confrontation\(s\) appliquée/),
    ).toBeInTheDocument();
    expect(invalidateStructureQueries).toHaveBeenCalledWith(
      queryClient,
      'comp-1',
      ['graph', 'matchReads'],
    );
  });

  it('shows translated reason on partial ApiError failure', async () => {
    applyProgression
      .mockResolvedValueOnce(undefined)
      .mockRejectedValueOnce(
        new ApiError(
          409,
          'Progression already applied',
          undefined,
          'Application.ProgressionAlreadyApplied',
        ),
      );
    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });
    const user = userEvent.setup();
    renderWithI18n(
      <QueryClientProvider client={queryClient}>
        <InboundProgressionAction
          competitionId="comp-1"
          source={{
            stageId: 'src',
            stageName: 'Demi',
            fixtureIds: ['fx-1', 'fx-2'],
          }}
        />
      </QueryClientProvider>,
    );

    await user.click(screen.getByRole('button', { name: applyLabel }));
    expect(
      await screen.findByText(/La progression a déjà été appliquée/),
    ).toBeInTheDocument();
  });
});
