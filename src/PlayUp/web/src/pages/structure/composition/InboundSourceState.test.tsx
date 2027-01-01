import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { ComponentProps } from 'react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { notify } from '@myclub/design-system';
import type { StructureBlockedInboundReason } from '../../../types';
import { renderWithI18n } from '../../../test/renderWithI18n';
import { invalidateStructureQueries } from '../shared/structureInvalidation';
import { InboundSourceState } from './InboundSourceState';

const applyQualification = vi.fn();

vi.mock('../../../api', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../../../api')>()),
  applyQualification: (...args: unknown[]) => applyQualification(...args),
}));

vi.mock('../shared/structureInvalidation', () => ({
  invalidateStructureQueries: vi.fn(),
}));

type Stage = ComponentProps<typeof InboundSourceState>['stage'];

const reason: StructureBlockedInboundReason = {
  code: 'SourceMatchesIncomplete',
  blockedStageId: 'src',
  blockedStageName: 'Poules',
  fixtureIds: [],
  slotKey: null,
  groupId: null,
  occupantEntryId: null,
  occupantName: null,
  occupantOrigin: null,
  occupantSourceName: 'Poules',
  correction: 'FinishSourceMatches',
  drawCancelRequired: false,
};

function blocked(
  ...reasons: Partial<StructureBlockedInboundReason>[]
): Stage['blockedInboundSources'] {
  return [
    {
      stageId: 'src',
      stageName: 'Poules',
      kind: 'Qualification',
      reasons: reasons.map((row) => ({ ...reason, ...row })),
    },
  ];
}

function renderState(stage: Partial<Stage>, onViewPhase = vi.fn()) {
  renderWithI18n(
    <QueryClientProvider client={new QueryClient()}>
      <InboundSourceState
        competitionId="comp-1"
        stage={{ stageId: 'dest', name: 'Demi', status: 'Draft', ...stage }}
        sourceStageId="src"
        shownFeedKeys={new Set()}
        schematic={null}
        onViewPhase={onViewPhase}
      />
    </QueryClientProvider>,
  );
  return onViewPhase;
}

const applyButton = () =>
  screen.queryByRole('button', { name: 'Appliquer la qualification — Poules' });

describe('InboundSourceState', () => {
  beforeEach(() => {
    applyQualification.mockReset();
    vi.mocked(invalidateStructureQueries).mockReset();
  });

  it('renders one apply button per source and describes the other destination before and during focus', async () => {
    renderState({
      applicableQualificationSources: [
        {
          stageId: 'src',
          stageName: 'Poules',
          alsoAppliesToStageNames: ['Finale'],
        },
      ],
    });

    expect(applyButton()).toHaveTextContent(/^Appliquer$/);
    expect(screen.queryByRole('tooltip')).not.toBeInTheDocument();
    expect(applyButton()).toHaveAccessibleDescription('Remplit aussi Finale');

    act(() => applyButton()!.focus());

    expect(await screen.findByRole('tooltip')).toHaveTextContent(
      'Remplit aussi Finale',
    );
    // Said once, although the open tooltip is also referenced.
    expect(applyButton()).toHaveAccessibleDescription(
      /^Remplit aussi Finale\s*$/,
    );
  });

  it('describes the other destination on a touch screen, where focus opens no tooltip', () => {
    vi.stubGlobal('matchMedia', (media: string) => ({
      matches: false,
      media,
      addEventListener: () => undefined,
      removeEventListener: () => undefined,
    }));
    try {
      renderState({
        applicableQualificationSources: [
          {
            stageId: 'src',
            stageName: 'Poules',
            alsoAppliesToStageNames: ['Finale'],
          },
        ],
      });
      act(() => applyButton()!.focus());

      expect(screen.queryByRole('tooltip')).not.toBeInTheDocument();
      expect(applyButton()).toHaveAccessibleDescription('Remplit aussi Finale');
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it('gives the button no description when applying fills this phase only', () => {
    renderState({
      applicableQualificationSources: [{ stageId: 'src', stageName: 'Poules' }],
    });

    expect(applyButton()).not.toHaveAttribute('aria-describedby');
  });

  it('renders the matches left without an apply button', () => {
    renderState({
      blockedInboundSources: blocked({}),
      inboundComposition: {
        configuredVolume: 0,
        resolvedCount: 0,
        rules: [],
        sources: [{ stageId: 'src', finishedMatches: 10, plannedMatches: 12 }],
      },
    });

    expect(applyButton()).not.toBeInTheDocument();
    expect(screen.getByText('10/12 matchs')).toBeVisible();
    const meter = screen.getByRole('progressbar', { name: 'Matchs terminés' });
    expect(meter).toHaveAttribute('aria-valuenow', '10');
    expect(meter).toHaveAttribute('aria-valuemax', '12');
    expect(meter).toHaveAttribute('aria-valuetext', '10/12 matchs');
  });

  it('confirms every filled destination after applying', async () => {
    const success = vi.spyOn(notify, 'success');
    applyQualification.mockResolvedValue(undefined);
    renderState({
      applicableQualificationSources: [
        {
          stageId: 'src',
          stageName: 'Poules',
          alsoAppliesToStageNames: ['Repêchage'],
        },
      ],
    });

    await userEvent.click(applyButton()!);

    await waitFor(() =>
      expect(success).toHaveBeenCalledWith(
        'Équipes appliquées dans Demi et Repêchage',
      ),
    );
    expect(applyQualification).toHaveBeenCalledWith('src');
    expect(invalidateStructureQueries).toHaveBeenCalled();
  });

  it('shows the error and refreshes the reads when applying is refused', async () => {
    applyQualification.mockRejectedValue(new Error('refused'));
    renderState({
      applicableQualificationSources: [{ stageId: 'src', stageName: 'Poules' }],
    });

    await userEvent.click(applyButton()!);

    expect(await screen.findByRole('alert')).toBeInTheDocument();
    expect(invalidateStructureQueries).toHaveBeenCalled();
  });

  it('links to the other phase that blocks the source', async () => {
    const onViewPhase = renderState({
      blockedInboundSources: blocked({
        code: 'ManualAssignment',
        blockedStageId: 'other',
        blockedStageName: 'Repêchage',
        slotKey: 'S1',
      }),
    });

    expect(applyButton()).not.toBeInTheDocument();
    await userEvent.click(
      screen.getByRole('button', {
        name: 'Bloqué par Repêchage : 1 place à libérer',
      }),
    );
    expect(onViewPhase).toHaveBeenCalledWith('other');
  });

  it('sums up every block of the other phase', () => {
    const elsewhere = {
      code: 'ManualAssignment',
      blockedStageId: 'other',
      blockedStageName: 'Repêchage',
      correction: 'ClearManualSlot',
    };
    renderState({
      blockedInboundSources: blocked(
        { ...elsewhere, slotKey: 'S1' },
        { ...elsewhere, slotKey: 'S2' },
        { ...elsewhere, blockedStageId: 'third', blockedStageName: 'Coupe' },
      ),
    });

    expect(
      screen.getByRole('button', {
        name: 'Bloqué par Repêchage : 2 places à libérer',
      }),
    ).toBeInTheDocument();
  });

  it('shows a Swiss block once for the whole source', () => {
    renderState({
      blockedInboundSources: blocked({
        code: 'SwissPreviousTeamOccupiesSlot',
        blockedStageId: 'dest',
        occupantName: 'FC Grasse',
        correction: 'ReplaceOnSchematic',
        feedKeys: ['q-src-1', 'q-src-2'],
      }),
    });

    expect(
      screen.getAllByText(
        'FC Grasse occupe encore une case. Remplacez-la sur la schématique.',
      ),
    ).toHaveLength(1);
  });

  it('keeps the apply button and the reason of another blocked confrontation', () => {
    renderState({
      applicableQualificationSources: [{ stageId: 'src', stageName: 'Poules' }],
      blockedInboundSources: blocked({ code: 'SourceCupConflict' }),
    });

    expect(applyButton()).toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: 'Avancement bloqué dans Poules' }),
    ).toBeInTheDocument();
  });

  it('shows nothing once the destination is completed', () => {
    renderState({
      status: 'Completed',
      applicableQualificationSources: [{ stageId: 'src', stageName: 'Poules' }],
      blockedInboundSources: blocked({}),
    });

    expect(applyButton()).not.toBeInTheDocument();
    expect(screen.queryByText(/matchs/)).not.toBeInTheDocument();
  });
});
