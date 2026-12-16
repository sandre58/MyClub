import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { screen, waitFor } from '@testing-library/react';
import type { ReactElement } from 'react';
import { renderWithI18n } from '../../../test/renderWithI18n';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { fetchMatchesByStage } from '../../../api';
import type { StructureStageHubSummary } from '../../../types';
import { StructurePhaseSchematicAndAside } from './StructurePhaseSchematicAndAside';
import type { StructurePhaseHeroFact } from '../fiche/StructurePhaseFicheHeader';

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  return {
    ...actual,
    fetchMatchesByStage: vi.fn().mockResolvedValue([]),
  };
});

vi.mock('./PhaseSchematic', () => ({
  PhaseSchematic: () => null,
}));

vi.mock('./StructureSchematicViewport', () => ({
  StructureSchematicViewport: ({
    children,
  }: {
    children: (schematic: { cases: [] }) => React.ReactNode;
  }) => children({ cases: [] }),
}));

const stage: StructureStageHubSummary = {
  stageId: 's1',
  name: 'Phase',
  status: 'Draft',
  teamCount: 0,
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
  roundCount: 2,
};

const heroFacts: StructurePhaseHeroFact[] = [
  {
    statKey: 'rounds',
    value: 2,
    icon: <span />,
    label: 'tours',
  },
];

function renderSchematic(
  overrides: Partial<{
    showHeroStats: boolean;
    canRebuild: boolean;
    onOpenSkeleton: () => void;
  }> = {},
) {
  const onOpenSkeleton = overrides.onOpenSkeleton ?? vi.fn();
  return renderWithQuery(
    <StructurePhaseSchematicAndAside
      showHeroStats={overrides.showHeroStats ?? true}
      heroFacts={heroFacts}
      canRebuild={overrides.canRebuild ?? false}
      onOpenSkeleton={onOpenSkeleton}
      schematicQuery={{
        data: undefined,
        isError: false,
        isFetching: false,
        isSuccess: false,
      }}
      stage={stage}
      hasExits={false}
      canManualPlace={false}
      onManualPlaceActivate={() => {}}
      schematicIssuesBanner={undefined}
      showAsideMatchsSection={false}
      structureHubBackgroundRefresh={false}
      placementOperationalProps={null}
      showPlacementBlock={false}
      showDrawCta={false}
      showActivateDrawCta={false}
      competitionId="c1"
      competitionStatus="Draft"
      structureStages={[stage]}
      materializePresentation={null}
      stageHasAppliedDraw={false}
      showOutRail={false}
      showSortiesRail={false}
      showAttributionRail={false}
      sortiesEditControl={null}
      exitsBanners={null}
      outboundGroups={[]}
      attributionEditControl={null}
      attributionBanners={null}
      hasAttribution={false}
      placementAwards={[]}
    />,
  );
}

function renderWithQuery(ui: ReactElement) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return renderWithI18n(
    <QueryClientProvider client={queryClient}>{ui}</QueryClientProvider>,
  );
}

function swissStage(
  generatedRoundCount: number,
  status: StructureStageHubSummary['status'] = 'Running',
): StructureStageHubSummary {
  return {
    ...stage,
    stageId: 'swiss-stage',
    status,
    formatKind: 'Swiss',
    swissGenerateNextRound: {
      ready: true,
      blockerCodes: [],
      generatedRoundCount,
      plannedRoundCount: 3,
      nextRoundIndex: generatedRoundCount + 1,
    },
  };
}

describe('StructurePhaseSchematicAndAside Swiss match reads', () => {
  beforeEach(() => {
    vi.mocked(fetchMatchesByStage).mockClear();
  });

  it('does not fetch matches on Ready Swiss tour 1 while cases may still be filled', async () => {
    renderWithQuery(
      <StructurePhaseSchematicAndAside
        showHeroStats={false}
        heroFacts={heroFacts}
        canRebuild={false}
        onOpenSkeleton={() => {}}
        schematicQuery={{
          data: {
            stageId: 'swiss-stage',
            competitionId: 'c1',
            name: 'Suisse',
            status: 'Ready',
            formatKind: 'Swiss',
            cases: [],
            connections: [],
          },
          isError: false,
          isFetching: false,
          isSuccess: true,
        }}
        stage={swissStage(1, 'Ready')}
        hasExits={false}
        canManualPlace={false}
        onManualPlaceActivate={() => {}}
        schematicIssuesBanner={undefined}
        showAsideMatchsSection={false}
        structureHubBackgroundRefresh={false}
        placementOperationalProps={null}
        showPlacementBlock={false}
        showDrawCta={false}
        showActivateDrawCta={false}
        competitionId="c1"
        competitionStatus="Ready"
        structureStages={[swissStage(1, 'Ready')]}
        materializePresentation={null}
        stageHasAppliedDraw={false}
        showOutRail={false}
        showSortiesRail={false}
        showAttributionRail={false}
        sortiesEditControl={null}
        exitsBanners={null}
        outboundGroups={[]}
        attributionEditControl={null}
        attributionBanners={null}
        hasAttribution={false}
        placementAwards={[]}
      />,
    );

    await waitFor(() => {
      expect(fetchMatchesByStage).not.toHaveBeenCalled();
    });
  });

  it('fetches matches only for a Swiss stage with at least one generated round', async () => {
    renderWithQuery(
      <StructurePhaseSchematicAndAside
        showHeroStats={false}
        heroFacts={heroFacts}
        canRebuild={false}
        onOpenSkeleton={() => {}}
        schematicQuery={{
          data: {
            stageId: 'swiss-stage',
            competitionId: 'c1',
            name: 'Suisse',
            status: 'Draft',
            formatKind: 'Swiss',
            cases: [],
            connections: [],
          },
          isError: false,
          isFetching: false,
          isSuccess: true,
        }}
        stage={swissStage(1)}
        hasExits={false}
        canManualPlace={false}
        onManualPlaceActivate={() => {}}
        schematicIssuesBanner={undefined}
        showAsideMatchsSection={false}
        structureHubBackgroundRefresh={false}
        placementOperationalProps={null}
        showPlacementBlock={false}
        showDrawCta={false}
        showActivateDrawCta={false}
        competitionId="c1"
        competitionStatus="Draft"
        structureStages={[swissStage(1)]}
        materializePresentation={null}
        stageHasAppliedDraw={false}
        showOutRail={false}
        showSortiesRail={false}
        showAttributionRail={false}
        sortiesEditControl={null}
        exitsBanners={null}
        outboundGroups={[]}
        attributionEditControl={null}
        attributionBanners={null}
        hasAttribution={false}
        placementAwards={[]}
      />,
    );

    await waitFor(() => {
      expect(fetchMatchesByStage).toHaveBeenCalledWith('swiss-stage');
    });
  });

  it('does not fetch matches when no Swiss round has been generated', async () => {
    renderWithQuery(
      <StructurePhaseSchematicAndAside
        showHeroStats={false}
        heroFacts={heroFacts}
        canRebuild={false}
        onOpenSkeleton={() => {}}
        schematicQuery={{
          data: undefined,
          isError: false,
          isFetching: false,
          isSuccess: false,
        }}
        stage={swissStage(0)}
        hasExits={false}
        canManualPlace={false}
        onManualPlaceActivate={() => {}}
        schematicIssuesBanner={undefined}
        showAsideMatchsSection={false}
        structureHubBackgroundRefresh={false}
        placementOperationalProps={null}
        showPlacementBlock={false}
        showDrawCta={false}
        showActivateDrawCta={false}
        competitionId="c1"
        competitionStatus="Draft"
        structureStages={[swissStage(0)]}
        materializePresentation={null}
        stageHasAppliedDraw={false}
        showOutRail={false}
        showSortiesRail={false}
        showAttributionRail={false}
        sortiesEditControl={null}
        exitsBanners={null}
        outboundGroups={[]}
        attributionEditControl={null}
        attributionBanners={null}
        hasAttribution={false}
        placementAwards={[]}
      />,
    );

    await waitFor(() => {
      expect(fetchMatchesByStage).not.toHaveBeenCalled();
    });
  });
});

describe('StructurePhaseSchematicAndAside hero chrome', () => {
  it('shows ghost edit forme beside stats when canRebuild', async () => {
    const onOpenSkeleton = vi.fn();
    const user = userEvent.setup();
    renderSchematic({ canRebuild: true, onOpenSkeleton });

    const button = screen.getByRole('button', {
      name: /Modifier la structure/i,
    });
    expect(button).toHaveClass('structure-phase-hero__edit-forme');
    await user.click(button);
    expect(onOpenSkeleton).toHaveBeenCalledOnce();
  });

  it('shows edit forme without stats when rebuild allowed and no hero stats', () => {
    renderSchematic({ showHeroStats: false, canRebuild: true });
    expect(
      screen.getByRole('button', { name: /Modifier la structure/i }),
    ).toBeInTheDocument();
    expect(screen.queryByRole('list')).not.toBeInTheDocument();
  });
});
