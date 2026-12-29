import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';

import {
  completeStage,
  confirmDefinitiveResolutionRelease,
  previewDefinitiveResolutionRelease,
  resumeStage,
  suspendStage,
  startStage,
  revertStageToReady,
  type DefinitiveResolutionReleaseResponse,
} from '../../../api';
import type { StructureStageHubSummary } from '../../../types';
import { StructureDefinitiveReleaseOffer } from '../resolution/StructureDefinitiveReleaseOffer';
import { StructurePhaseMatchsLifecycleBlock } from './StructurePhaseMatchsLifecycleBlock';

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  return {
    ...actual,
    prepareStage: vi.fn(),
    startStage: vi.fn(),
    completeStage: vi.fn(),
    previewDefinitiveResolutionRelease: vi.fn(),
    confirmDefinitiveResolutionRelease: vi.fn(),
    revertStageToDraft: vi.fn(),
    suspendStage: vi.fn(),
    resumeStage: vi.fn(),
    revertStageToReady: vi.fn(),
  };
});

const competitionId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';

function renderBlock(stage: StructureStageHubSummary) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  return render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter>
        <StructurePhaseMatchsLifecycleBlock
          competitionId={competitionId}
          stage={stage}
        />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

const baseStage: StructureStageHubSummary = {
  stageId: 'cccccccc-cccc-cccc-cccc-cccccccccccc',
  name: 'League',
  status: 'Draft',
  teamCount: 4,
  matchCount: 0,
  numberOfPeriods: 2,
  durationPerPeriod: 45,
  hasExtraTime: false,
  hasPenaltyShootout: false,
  hasDrawRules: false,
  hasQualificationRules: false,
  qualificationPathCount: 0,
  hasProgressionRules: false,
  progressionPathCount: 0,
  hasTieFormat: false,
};

describe('StructurePhaseMatchsLifecycleBlock', () => {
  it('renders nothing when phase is completed', () => {
    const { container } = renderBlock({
      ...baseStage,
      status: 'Completed',
      lifecycle: { transition: { code: null, enabled: false } },
    });

    expect(container).toBeEmptyDOMElement();
  });

  it('keeps the grouped dialog open after the phase becomes completed', async () => {
    const user = userEvent.setup();
    const preview: DefinitiveResolutionReleaseResponse = {
      versionToken: 'token',
      releases: [
        {
          stageId: 'dest',
          target: 'Slot',
          slotKey: 'A',
          groupId: null,
          entryId: 'nord',
          entryName: 'Nord',
          stageName: 'Terminal',
          placeLabel: 'A',
          populationRemoved: false,
          sideEffect: false,
        },
      ],
      detachedMatches: [],
      exclusions: [],
      affectedOccupants: [],
    };
    vi.mocked(completeStage).mockResolvedValue(undefined);
    vi.mocked(previewDefinitiveResolutionRelease).mockResolvedValue(preview);
    vi.mocked(confirmDefinitiveResolutionRelease).mockResolvedValue(preview);
    const running = {
      ...baseStage,
      status: 'Running' as const,
      lifecycle: {
        transition: { code: 'CompleteStage' as const, enabled: true },
      },
    };
    const completed = {
      ...running,
      status: 'Completed' as const,
      lifecycle: { transition: { code: null, enabled: false } },
    };
    const queryClient = new QueryClient({
      defaultOptions: {
        queries: { retry: false },
        mutations: { retry: false },
      },
    });
    const tree = (stage: StructureStageHubSummary) => (
      <QueryClientProvider client={queryClient}>
        <MemoryRouter>
          <StructureDefinitiveReleaseOffer
            competitionId={competitionId}
            stageId={baseStage.stageId}
          >
            <StructurePhaseMatchsLifecycleBlock
              competitionId={competitionId}
              stage={stage}
            />
          </StructureDefinitiveReleaseOffer>
        </MemoryRouter>
      </QueryClientProvider>
    );
    const { rerender } = render(tree(running));

    await user.click(
      screen.getByRole('button', { name: /clôturer la phase/i }),
    );
    const completeConfirm = await screen.findByRole('dialog', {
      name: 'Terminer la phase',
    });
    expect(completeConfirm).toHaveTextContent('Il ne reste rien à jouer.');
    await user.click(
      within(completeConfirm).getByRole('button', {
        name: 'Terminer la phase',
      }),
    );
    expect(
      await screen.findByRole('dialog', { name: 'Libérer ces places ?' }),
    ).toBeVisible();
    expect(screen.getByText(/Nord — A/)).toBeVisible();

    rerender(tree(completed));

    expect(
      screen.getByRole('dialog', { name: 'Libérer ces places ?' }),
    ).toBeVisible();
    expect(screen.getByText(/Nord — A/)).toBeVisible();
    await user.click(screen.getByRole('button', { name: /^Libérer$/ }));
    const summary = await screen.findByRole('dialog', {
      name: 'Places libérées',
    });
    expect(within(summary).getByText(/Nord — A/)).toBeVisible();

    rerender(tree(completed));
    const stillOpen = screen.getByRole('dialog', { name: 'Places libérées' });
    expect(stillOpen).toBeVisible();
    expect(within(stillOpen).getByText(/Nord — A/)).toBeVisible();
  });

  it('asks for confirmation before completing the phase and cancel skips the command', async () => {
    const user = userEvent.setup();
    vi.mocked(completeStage).mockResolvedValue(undefined);

    renderBlock({
      ...baseStage,
      status: 'Running',
      lifecycle: {
        transition: { code: 'CompleteStage', enabled: true },
        matchProgress: {
          total: 1,
          finished: 1,
          open: 0,
          cancelled: 0,
          canComplete: true,
          missingPlannedMatchCount: 0,
        },
      },
    });

    await user.click(
      screen.getByRole('button', { name: /clôturer la phase/i }),
    );
    const dialog = await screen.findByRole('dialog', {
      name: 'Terminer la phase',
    });
    expect(dialog).toHaveTextContent('Il ne reste rien à jouer.');
    await user.click(within(dialog).getByRole('button', { name: 'Annuler' }));
    expect(completeStage).not.toHaveBeenCalled();
  });

  it('shows the missing planned match count when complete is disabled', () => {
    renderBlock({
      ...baseStage,
      status: 'Running',
      lifecycle: {
        transition: {
          code: 'CompleteStage',
          enabled: false,
          disabledReasonCode: 'MissingPlannedMatches',
        },
        matchProgress: {
          total: 2,
          finished: 2,
          open: 0,
          cancelled: 0,
          canComplete: false,
          missingPlannedMatchCount: 1,
        },
      },
    });

    expect(
      screen.getByRole('button', { name: /clôturer la phase/i }),
    ).toBeDisabled();
    expect(screen.getByText(/1 match prévu manque encore/i)).toBeVisible();
  });

  it('shows running complete action without open-matches banner', () => {
    renderBlock({
      ...baseStage,
      status: 'Running',
      lifecycle: {
        transition: {
          code: 'CompleteStage',
          enabled: false,
          disabledReasonCode: 'OpenMatches',
        },
        matchProgress: {
          total: 3,
          finished: 1,
          open: 2,
          cancelled: 0,
          canComplete: false,
        },
      },
    });

    expect(
      screen.queryByText(/des matchs ne sont pas terminés/i),
    ).not.toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: /clôturer la phase/i }),
    ).toBeDisabled();
  });

  it('enables start when the server allows it even if group pools look incomplete', async () => {
    const user = userEvent.setup();
    vi.mocked(startStage).mockResolvedValue(undefined);

    renderBlock({
      ...baseStage,
      status: 'Ready',
      formatKind: 'Groups',
      materialize: {
        commandCode: 'MaterializeMatches',
        labelVariant: 'idle',
        determinedCount: 0,
        eligibleCount: 0,
        materializedCount: 0,
        commandEnabled: false,
        confrontations: [],
        disabledReason: 'GroupsNotReady',
        groupsPlacementFilledCount: 1,
        groupsPlacementCapacityCount: 4,
      },
      lifecycle: {
        transition: { code: 'StartStage', enabled: true },
      },
    });

    const start = screen.getByRole('button', { name: /démarrer la phase/i });
    expect(start).toBeEnabled();
    await user.click(start);
    expect(startStage).toHaveBeenCalledWith(baseStage.stageId);
  });

  it('disables start when the server disables it', () => {
    renderBlock({
      ...baseStage,
      status: 'Ready',
      formatKind: 'Groups',
      materialize: {
        commandCode: 'MaterializeMatches',
        labelVariant: 'create',
        determinedCount: 2,
        eligibleCount: 2,
        materializedCount: 0,
        commandEnabled: true,
        confrontations: [],
        groupsPlacementFilledCount: 4,
        groupsPlacementCapacityCount: 4,
      },
      lifecycle: {
        transition: {
          code: 'StartStage',
          enabled: false,
          disabledReasonCode: 'UnmaterializedConfrontations',
        },
      },
    });

    expect(
      screen.getByRole('button', { name: /démarrer la phase/i }),
    ).toBeDisabled();
  });

  it('calls startStage when start is enabled', async () => {
    const user = userEvent.setup();
    vi.mocked(startStage).mockResolvedValue(undefined);

    renderBlock({
      ...baseStage,
      status: 'Ready',
      lifecycle: {
        transition: { code: 'StartStage', enabled: true },
      },
    });

    await user.click(
      screen.getByRole('button', { name: /démarrer la phase/i }),
    );
    expect(startStage).toHaveBeenCalledWith(baseStage.stageId);
  });

  it('shows disabled suspend control when revert to ready is blocked', () => {
    renderBlock({
      ...baseStage,
      status: 'Running',
      lifecycle: {
        transition: { code: 'CompleteStage', enabled: true },
        revertTransition: {
          code: 'SuspendStage',
          enabled: false,
          disabledReasonCode: 'MatchLiveInProgress',
        },
      },
    });

    expect(
      screen.getByRole('button', { name: /suspendre la phase/i }),
    ).toBeDisabled();
  });

  it('shows cancel start after suspend when running with scheduled matches only', async () => {
    const user = userEvent.setup();
    vi.mocked(revertStageToReady).mockResolvedValue(undefined);

    renderBlock({
      ...baseStage,
      status: 'Running',
      lifecycle: {
        transition: { code: 'CompleteStage', enabled: false },
        cancelStartTransition: { code: 'RevertToReadyStage', enabled: true },
        revertTransition: { code: 'SuspendStage', enabled: true },
      },
    });

    const cancel = screen.getByRole('button', {
      name: /annuler le démarrage/i,
    });
    const suspend = screen.getByRole('button', { name: /suspendre la phase/i });
    expect(
      suspend.compareDocumentPosition(cancel) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();

    await user.click(cancel);
    expect(revertStageToReady).toHaveBeenCalledWith(baseStage.stageId);
  });

  it('shows disabled cancel start when sportive engagement blocks revert', () => {
    renderBlock({
      ...baseStage,
      status: 'Running',
      lifecycle: {
        transition: { code: 'CompleteStage', enabled: true },
        cancelStartTransition: {
          code: 'RevertToReadyStage',
          enabled: false,
          disabledReasonCode: 'MatchLifecycleStarted',
        },
      },
    });

    expect(
      screen.getByRole('button', { name: /annuler le démarrage/i }),
    ).toBeDisabled();
  });

  it('calls resumeStage when resume is enabled', async () => {
    const user = userEvent.setup();
    vi.mocked(resumeStage).mockResolvedValue(undefined);

    renderBlock({
      ...baseStage,
      status: 'Suspended',
      lifecycle: {
        transition: { code: 'CompleteStage', enabled: false },
        revertTransition: { code: 'ResumeStage', enabled: true },
      },
    });

    await user.click(
      screen.getByRole('button', { name: /reprendre la phase/i }),
    );
    expect(resumeStage).toHaveBeenCalledWith(baseStage.stageId);
  });

  it('calls suspendStage when suspend is enabled', async () => {
    const user = userEvent.setup();
    vi.mocked(suspendStage).mockResolvedValue(undefined);

    renderBlock({
      ...baseStage,
      status: 'Running',
      lifecycle: {
        transition: { code: 'CompleteStage', enabled: false },
        revertTransition: { code: 'SuspendStage', enabled: true },
      },
    });

    await user.click(
      screen.getByRole('button', { name: /suspendre la phase/i }),
    );
    expect(suspendStage).toHaveBeenCalledWith(baseStage.stageId);
  });

  it('shows disabled revert control without inline ProductionPresent copy', () => {
    renderBlock({
      ...baseStage,
      status: 'Ready',
      lifecycle: {
        transition: { code: 'StartStage', enabled: true },
        revertTransition: {
          code: 'RevertToDraftStage',
          enabled: false,
          disabledReasonCode: 'ProductionPresent',
        },
      },
    });

    expect(
      screen.getByRole('button', { name: /revenir en brouillon/i }),
    ).toBeDisabled();
    expect(screen.queryByText(/matchs rattachés/i)).not.toBeInTheDocument();
  });

  it('renders nothing in Draft (prepare lives in MatchesColumn)', () => {
    const { container } = renderBlock({
      ...baseStage,
      lifecycle: {
        transition: { code: 'PrepareStage', enabled: false },
      },
    });
    expect(container).toBeEmptyDOMElement();
  });
});
