import type { ComponentProps } from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it } from 'vitest';

import type { StructureStageHubSummary } from '../../../types';
import { renderWithI18n } from '../../../test/renderWithI18n';
import { StructurePhaseOperationalStrip } from '../fiche/StructurePhaseOperationalStrip';
import { StructurePhaseMatchsLifecycleBlock } from './StructurePhaseMatchsLifecycleBlock';

const competitionId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';

function readyCupStage(
  partial: Partial<StructureStageHubSummary> = {},
): StructureStageHubSummary {
  return {
    stageId: 'cccccccc-cccc-cccc-cccc-cccccccccccc',
    name: 'Cup',
    status: 'Ready',
    teamCount: 8,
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
    formatKind: 'Cup',
    materialize: {
      commandCode: 'MaterializeFromOccupiedSlots',
      labelVariant: 'create',
      determinedCount: 4,
      eligibleCount: 4,
      materializedCount: 2,
      commandEnabled: true,
      confrontations: [],
    },
    matchProductionPresentation: {
      productionVisible: true,
      showPrimaryGauge: true,
      primaryGaugeMode: 'materialized',
      primaryGauge: {
        current: 2,
        capacity: 4,
        messageCode: 'Partial',
        messageKind: 'info',
      },
      materialize: {
        visible: true,
        enabled: true,
        commandCode: 'MaterializeFromOccupiedSlots',
        labelVariant: 'create',
      },
      dematerialize: { visible: false, enabled: false },
    },
    lifecycle: {
      transition: {
        code: 'StartStage',
        enabled: false,
        disabledReasonCode: 'IncompleteEntryRound',
      },
      cancelStartTransition: { code: null, enabled: false },
      revertTransition: { code: null, enabled: false },
    },
    ...partial,
  };
}

function renderAsideMatchsStrip(stage: StructureStageHubSummary) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  const props: ComponentProps<typeof StructurePhaseOperationalStrip> = {
    placement: null,
    showPlaces: false,
    showDraw: false,
    drawApplied: false,
    structureHubBackgroundRefresh: false,
    layoutVariant: 'aside-matchs',
    competitionId,
    competitionStatus: 'Draft',
    stage,
    structureStages: [stage],
    presentation: null,
  };

  return renderWithI18n(
    <MemoryRouter>
      <QueryClientProvider client={queryClient}>
        <StructurePhaseOperationalStrip {...props} />
      </QueryClientProvider>
    </MemoryRouter>,
  );
}

describe('cup entry start alert (matchs strip)', () => {
  it('shows the before-start banner in the Matchs strip when Start is blocked for IncompleteEntryRound', () => {
    renderAsideMatchsStrip(readyCupStage());
    const section = document.getElementById('operational-matchs')!;
    expect(
      within(section).getByText(
        /matchs d.entrée sont créés sans leurs deux équipes/i,
      ),
    ).toBeTruthy();
  });

  it('does not repeat the before-start copy in the lifecycle block', () => {
    const stage = readyCupStage();
    renderWithI18n(
      <MemoryRouter>
        <QueryClientProvider
          client={
            new QueryClient({
              defaultOptions: { queries: { retry: false } },
            })
          }
        >
          <StructurePhaseMatchsLifecycleBlock
            competitionId={competitionId}
            stage={stage}
          />
        </QueryClientProvider>
      </MemoryRouter>,
    );
    expect(
      screen.queryByText(/paires d.entrée du tableau avant de démarrer/i),
    ).toBeNull();
    expect(
      screen.queryByText(/matchs d.entrée sont créés sans leurs deux équipes/i),
    ).toBeNull();
  });
});
