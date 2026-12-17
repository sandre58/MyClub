import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { ApiError } from '../../../api/http';
import { previewCascadeReplace } from '../../../api';
import i18n from '../../../i18n';
import type {
  StructureResolutionOccupant,
  StructureStageHubSummary,
} from '../../../types';
import { notify } from '@myclub/design-system';
import { StructureCascadeReplaceAction } from './StructureCascadeReplaceAction';
import { useStructureCascadeReplace } from './structureCascadeReplaceContext';
import { StructureResolutionFreshnessBadge } from './StructureResolutionFreshnessBadge';

vi.mock('@myclub/design-system', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@myclub/design-system')>()),
  notify: { error: vi.fn(), success: vi.fn(), info: vi.fn() },
}));

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  return {
    ...actual,
    previewCascadeReplace: vi.fn(),
    confirmCascadeReplace: vi.fn(),
  };
});

const stageId = 'cccccccc-cccc-cccc-cccc-cccccccccccc';
const entryId = 'dddddddd-dddd-dddd-dddd-dddddddddddd';

const occupant: StructureResolutionOccupant = {
  target: 'Slot',
  entryId,
  provenanceKind: 'Qualification',
  sourcePathId: 'Q1',
  state: 'Perime',
  slotKey: 'S1',
  stalenessCause: 'ResultatAmont',
  cascadeReplaceable: true,
};

function stage(
  formatKind: 'Swiss' | 'Cup',
  status: 'Ready' | 'Running',
): StructureStageHubSummary {
  return {
    stageId,
    name: 'Suisse',
    status,
    formatKind,
    teamCount: 3,
    matchCount: 1,
    numberOfPeriods: 2,
    durationPerPeriod: 45,
    hasExtraTime: false,
    hasPenaltyShootout: false,
    hasDrawRules: false,
    hasQualificationRules: true,
    qualificationPathCount: 1,
    hasProgressionRules: false,
    progressionPathCount: 0,
    hasTieFormat: false,
    resolutionOccupants: [occupant],
  };
}

function ReplaceBadge() {
  const cascade = useStructureCascadeReplace();
  return (
    <StructureResolutionFreshnessBadge
      occupant={occupant}
      onReplace={cascade?.requestReplace}
    />
  );
}

function renderAction(current: StructureStageHubSummary) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  return render(
    <QueryClientProvider client={queryClient}>
      <StructureCascadeReplaceAction
        stage={current}
        competitionId="bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"
      >
        <ReplaceBadge />
      </StructureCascadeReplaceAction>
    </QueryClientProvider>,
  );
}

async function requestReplace() {
  const user = userEvent.setup();
  await user.click(
    screen.getByRole('button', {
      name: /Périmé — Résultat amont modifié/,
    }),
  );
}

describe('Swiss upstream correction', () => {
  beforeEach(async () => {
    vi.clearAllMocks();
    await i18n.changeLanguage('fr');
  });

  it('shows that correction is impossible once round 1 has been played', async () => {
    vi.mocked(previewCascadeReplace).mockRejectedValue(
      new ApiError(409, 'played', undefined, 'Stage.SwissRoundOnePlayed'),
    );
    renderAction(stage('Swiss', 'Running'));
    await requestReplace();

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'En cours — Correction impossible : tour 1 joué.',
    );
    expect(notify.error).not.toHaveBeenCalled();
    expect(screen.queryByRole('dialog')).toBeNull();
  });

  it('asks to remove round 1 while the Swiss phase is ready', async () => {
    vi.mocked(previewCascadeReplace).mockRejectedValue(
      new ApiError(
        409,
        'materialized',
        undefined,
        'Stage.MaterializedOpponentConflict',
      ),
    );
    renderAction(stage('Swiss', 'Ready'));
    await requestReplace();

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Prêt — Retirez le tour 1 avant de corriger l’amont.',
    );
    expect(notify.error).not.toHaveBeenCalled();
  });

  it('clears the preview alert when the phase status changes', async () => {
    vi.mocked(previewCascadeReplace).mockRejectedValue(
      new ApiError(409, 'played', undefined, 'Stage.SwissRoundOnePlayed'),
    );
    const queryClient = new QueryClient({
      defaultOptions: {
        queries: { retry: false },
        mutations: { retry: false },
      },
    });
    const view = render(
      <QueryClientProvider client={queryClient}>
        <StructureCascadeReplaceAction
          stage={stage('Swiss', 'Running')}
          competitionId="bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"
        >
          <ReplaceBadge />
        </StructureCascadeReplaceAction>
      </QueryClientProvider>,
    );
    await requestReplace();
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'En cours — Correction impossible : tour 1 joué.',
    );

    view.rerender(
      <QueryClientProvider client={queryClient}>
        <StructureCascadeReplaceAction
          stage={stage('Swiss', 'Ready')}
          competitionId="bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"
        >
          <ReplaceBadge />
        </StructureCascadeReplaceAction>
      </QueryClientProvider>,
    );

    expect(screen.queryByRole('alert')).toBeNull();
  });

  it('keeps a Cup refusal as a toast', async () => {
    vi.mocked(previewCascadeReplace).mockRejectedValue(
      new ApiError(
        409,
        'materialized',
        undefined,
        'Stage.MaterializedOpponentConflict',
      ),
    );
    renderAction(stage('Cup', 'Ready'));
    await requestReplace();

    expect(notify.error).toHaveBeenCalled();
    expect(
      screen.queryByText(/Retirez le tour 1 avant de corriger/),
    ).toBeNull();
    expect(screen.queryByRole('alert')).toBeNull();
  });
});
