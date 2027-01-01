import type { ComponentProps } from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ApiError } from '../../../api';
import { act, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { renderWithI18n } from '../../../test/renderWithI18n';
import { InboundSourceState } from './InboundSourceState';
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

type ProgressionSource = NonNullable<
  ComponentProps<
    typeof InboundSourceState
  >['stage']['applicableProgressionSources']
>[number];

function ProgressionSourceState({ source }: { source: ProgressionSource }) {
  return (
    <InboundSourceState
      competitionId="comp-1"
      stage={{
        stageId: 'dest',
        name: 'Suite',
        status: 'Ready',
        applicableProgressionSources: [source],
      }}
      sourceStageId={source.stageId}
      shownFeedKeys={new Set()}
      schematic={null}
    />
  );
}

const applyLabel = ['Appliquer', 'la', 'progression', '—', 'Demi'].join(' ');

describe('InboundProgressionAction', () => {
  beforeEach(() => {
    applyProgression.mockReset();
    vi.mocked(invalidateStructureQueries).mockReset();
  });

  it('renders the source button and describes its other effects on focus', async () => {
    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });
    renderWithI18n(
      <QueryClientProvider client={queryClient}>
        <ProgressionSourceState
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

    const button = screen.getByRole('button', { name: applyLabel });
    expect(button).toHaveAccessibleDescription(
      'Remplit aussi Finale. Fait aussi avancer une équipe dans Demi',
    );
    act(() => button.focus());

    const tooltip = await screen.findByRole('tooltip');
    expect(tooltip).toHaveTextContent('Remplit aussi Finale');
    expect(tooltip).toHaveTextContent(
      'Fait aussi avancer une équipe dans Demi',
    );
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
        <ProgressionSourceState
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
        <ProgressionSourceState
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
