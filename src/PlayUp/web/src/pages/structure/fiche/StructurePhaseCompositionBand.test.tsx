import type { ComponentProps, ReactNode } from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';

import type { StructureStageHubSummary } from '../../../types';
import { StructurePhaseCompositionBand } from './StructurePhaseCompositionBand';
import type { StructurePlacementOperationalSectionProps } from '../../../model/structure/fiche/structurePlacementOperationalProps';

vi.mock('./StructurePhaseOperationalStrip', () => ({
  StructurePhaseOperationalStrip: () => (
    <div data-testid="composition-operational-strip" />
  ),
}));

const competitionId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';

const baseStage: StructureStageHubSummary = {
  stageId: 'cccccccc-cccc-cccc-cccc-cccccccccccc',
  name: 'Cup',
  status: 'Draft',
  teamCount: 8,
  matchCount: 0,
  numberOfPeriods: 2,
  durationPerPeriod: 45,
  hasExtraTime: false,
  hasPenaltyShootout: false,
  hasDrawRules: true,
  hasQualificationRules: false,
  qualificationPathCount: 0,
  hasProgressionRules: false,
  progressionPathCount: 0,
  hasTieFormat: false,
  formatKind: 'Cup',
};

const basePlacement: StructurePlacementOperationalSectionProps = {
  competitionId,
  placesN: 8,
  poolFilled: 0,
  occupiedPlacesCount: 0,
  occupancyReady: true,
  showDrawCta: false,
  showActivateDrawCta: false,
  showResolvedPoolGauge: false,
  canManualPlace: false,
  canEditDraw: false,
  showReleaseCta: false,
  hasNonCancelledDraw: false,
  activeDraw: false,
  blockPerformDrawCta: false,
  createBlockedShort: null,
  createBlockedReason: null,
  showCreateBlockedCaption: false,
  showPoolHint: false,
  releasableAlignedCount: 0,
  releasableTotal: 0,
  releaseButtonLabel: '',
  releasePending: false,
  deactivateDrawPending: false,
  drawOperationalReady: true,
  onOpenDrawWorkflow: vi.fn(),
  onActivateDraw: vi.fn(),
  onEditDrawParams: vi.fn(),
  onManualPlace: vi.fn(),
  onReleasePlacements: vi.fn(),
  onDeactivateDraw: vi.fn(),
};

type BandProps = ComponentProps<typeof StructurePhaseCompositionBand>;

/** The values a test case varies, flat; `renderBand` groups them into props. */
type BandCase = {
  showCompositionBandEmpty?: boolean;
  showQualifiers?: boolean;
  compositionTileMode?: BandProps['layout']['tileMode'];
  showTeamsSection?: boolean;
  showPopulationColumn?: boolean;
  showPlaceAssignmentSection?: boolean;
  showCompositionDrawSection?: boolean;
  teamsRuntimePresentation?: BandProps['teams']['presentation'];
  teamsHasListContent?: boolean;
  teamsCanCompose?: boolean;
  placementOperationalProps?: StructurePlacementOperationalSectionProps;
  showPlacementBlock?: boolean;
  showDrawCta?: boolean;
  stage?: StructureStageHubSummary;
  entries?: BandProps['entries'];
  capacityIssueBanner?: ReactNode;
  compositionPopulationGaugeFooter?: ReactNode;
};

function renderBand(values: BandCase = {}) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  const props: BandProps = {
    stage: values.stage ?? baseStage,
    competitionId,
    structureStages: [baseStage],
    entries: values.entries ?? [],
    schematic: undefined,
    schematicReady: false,
    backgroundRefresh: false,
    layout: {
      bandEmpty: values.showCompositionBandEmpty ?? false,
      gridClass: 'structure-phase-composition__grid',
      tileMode: values.compositionTileMode ?? 'prep',
      placesStripLayout: 'full',
      showQualifiers: values.showQualifiers ?? false,
      showTeams: values.showTeamsSection ?? false,
      showContentEmpty: false,
      showPopulationColumn: values.showPopulationColumn ?? false,
      showPlaceAssignment: values.showPlaceAssignmentSection ?? false,
      showDrawColumn: values.showCompositionDrawSection ?? false,
      sharedPopulationGauge: false,
    },
    slots: {
      emptyAction: null,
      qualifiersEyebrow: null,
      composeToolbar: null,
      populationGauge: values.compositionPopulationGaugeFooter ?? null,
      capacityBanner: values.capacityIssueBanner ?? null,
    },
    qualifiers: { feedGroups: [] },
    teams: {
      rows: null,
      provenanceByEntryId: new Map(),
      placedEntryIds: new Set(),
      placeProjections: new Map(),
      hasListContent: values.teamsHasListContent ?? false,
      presentation: values.teamsRuntimePresentation ?? { kind: 'list' },
      canCompose: values.teamsCanCompose ?? false,
      composeActionLabel: values.teamsCanCompose ? 'Modifier les équipes' : '',
    },
    operations: {
      placement: values.placementOperationalProps ?? null,
      materialize: null,
      showPlacement: values.showPlacementBlock ?? false,
      showDrawCta: values.showDrawCta ?? false,
      showActivateDrawCta: false,
      drawApplied: false,
    },
    actions: { openCompose: vi.fn(), renderSourceAction: () => null },
  };

  return render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter>
        <StructurePhaseCompositionBand {...props} />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

describe('StructurePhaseCompositionBand', () => {
  it('renders the empty-band hint when the composition band has no content', () => {
    renderBand({ showCompositionBandEmpty: true });

    expect(
      screen.getByText(
        /Ajouter des équipes à la phase ou alimenter les entrées/i,
      ),
    ).toBeInTheDocument();
  });

  it('renders a single empty state under Équipes in exploitation when the pool is empty', () => {
    renderBand({
      showTeamsSection: true,
      compositionTileMode: 'exploitation',
      teamsRuntimePresentation: { kind: 'empty' },
    });

    expect(
      screen.getByRole('heading', { name: 'Équipes' }),
    ).toBeInTheDocument();
    expect(
      screen.getByText('Aucune équipe dans la phase', {
        selector: '.ds-empty__title',
      }),
    ).toBeInTheDocument();
    expect(screen.queryAllByText('Aucune équipe dans la phase')).toHaveLength(
      1,
    );
  });

  it('renders a PanelHead-aligned draw title in the standalone draw column', () => {
    renderBand({
      showCompositionDrawSection: true,
      showPopulationColumn: true,
      compositionTileMode: 'exploitation',
      showDrawCta: true,
      placementOperationalProps: basePlacement,
    });

    expect(screen.getByRole('heading', { name: 'Tirage' })).toBeInTheDocument();
  });

  it('renders the source shortfall banner after the team list and before the gauge', () => {
    renderBand({
      showTeamsSection: true,
      compositionTileMode: 'exploitation',
      teamsRuntimePresentation: { kind: 'list' },
      teamsHasListContent: true,
      stage: {
        ...baseStage,
        compositionEntryIds: ['e1'],
        compositionEntryCount: 1,
        compositionPreviewNames: ['Nord'],
      },
      entries: [
        {
          entryId: 'e1',
          displayName: 'Nord',
          status: 'Active',
        },
      ],
      capacityIssueBanner: (
        <p data-testid="shortfall-banner">Pas encore assez</p>
      ),
      compositionPopulationGaugeFooter: (
        <p data-testid="population-gauge">gauge</p>
      ),
    });

    const shortfall = screen.getByTestId('shortfall-banner');
    const gauge = screen.getByTestId('population-gauge');
    expect(
      shortfall.compareDocumentPosition(gauge) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(screen.getByText('Nord')).toBeInTheDocument();
    expect(
      shortfall.compareDocumentPosition(screen.getByText('Nord')) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeFalsy();
  });

  it('renders the place-assignment section and operational strip when affectation is shown', () => {
    renderBand({
      showPlaceAssignmentSection: true,
      showPopulationColumn: true,
      placementOperationalProps: basePlacement,
      showPlacementBlock: true,
    });

    expect(
      screen.getByRole('heading', { name: 'Affectation des places' }),
    ).toBeInTheDocument();
    expect(
      screen.getByTestId('composition-operational-strip'),
    ).toBeInTheDocument();
  });

  it('shows the source line above the empty message when the composition band is empty', () => {
    renderBand({
      showCompositionBandEmpty: true,
      compositionTileMode: 'exploitation',
      stage: {
        ...baseStage,
        status: 'Running',
        applicableQualificationSources: [
          { stageId: 'src', stageName: 'Poules' },
        ],
      },
    });

    expect(document.getElementById('composition-qualifiers')).toHaveTextContent(
      'Poules',
    );
    expect(
      screen.getByRole('button', {
        name: 'Appliquer la qualification — Poules',
      }),
    ).toBeInTheDocument();
    expect(
      screen.getByText(
        /Ajouter des équipes à la phase ou alimenter les entrées/i,
      ),
    ).toBeInTheDocument();
    expect(document.querySelectorAll('#composition-qualifiers')).toHaveLength(
      1,
    );
  });

  it('shows blocked arrivals without a button when nothing can be applied', () => {
    renderBand({
      compositionTileMode: 'exploitation',
      stage: {
        ...baseStage,
        status: 'Ready',
        blockedInboundSources: [
          {
            stageId: 'src',
            stageName: 'Poules',
            kind: 'Qualification',
            reasons: [
              {
                code: 'ManualAssignment',
                blockedStageId: baseStage.stageId,
                blockedStageName: 'Cup',
                fixtureIds: [],
                slotKey: 'S1',
                groupId: null,
                occupantEntryId: 'e1',
                occupantName: 'Nord',
                occupantOrigin: 'Direct',
                occupantSourceName: 'Poules',
                correction: 'None',
                drawCancelRequired: false,
              },
            ],
          },
        ],
      },
    });

    expect(screen.getByText('1 équipe bloquée')).toBeInTheDocument();
    expect(
      screen.getByText(/S1 est occupée par Nord, placée à la main/),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole('button', { name: /Appliquer la qualification/ }),
    ).not.toBeInTheDocument();
  });

  it('shows the progression apply button on the source line', () => {
    renderBand({
      compositionTileMode: 'exploitation',
      stage: {
        ...baseStage,
        status: 'Running',
        applicableProgressionSources: [
          {
            stageId: 'src',
            stageName: 'Demi',
            fixtureIds: ['fx-1'],
          },
        ],
      },
    });

    expect(document.getElementById('composition-qualifiers')).toHaveTextContent(
      'Demi',
    );
    expect(
      screen.getByRole('button', {
        name: ['Appliquer', 'la', 'progression', '—', 'Demi'].join(' '),
      }),
    ).toBeInTheDocument();
  });

  it('hides the banner when nothing is left to apply', () => {
    renderBand({
      compositionTileMode: 'exploitation',
      stage: {
        ...baseStage,
        status: 'Running',
      },
    });

    expect(document.getElementById('composition-qualifiers')).toBeNull();
  });

  it('hides the banner when the destination is completed', () => {
    renderBand({
      compositionTileMode: 'historical',
      stage: {
        ...baseStage,
        status: 'Completed',
        applicableQualificationSources: [
          { stageId: 'src', stageName: 'Poules' },
        ],
      },
    });

    expect(document.getElementById('composition-qualifiers')).toBeNull();
  });

  const waitingStage: StructureStageHubSummary = {
    ...baseStage,
    status: 'Ready',
    inboundComposition: {
      configuredVolume: 1,
      resolvedCount: 0,
      rules: [
        {
          feedKey: 'q-src-1',
          sourceStageId: 'src',
          seats: [{ entryId: null, displayName: null, placed: false }],
        },
      ],
      sources: [{ stageId: 'src', finishedMatches: 10, plannedMatches: 12 }],
    },
  };

  it.each(['Ready', 'Running'] as const)(
    'puts the source line at the top of the teams of a %s phase, outside the foldable list',
    (status) => {
      renderBand({
        showTeamsSection: true,
        compositionTileMode: 'exploitation',
        teamsHasListContent: true,
        stage: {
          ...waitingStage,
          status,
          compositionEntryIds: manyEntries.map((entry) => entry.entryId),
          compositionEntryCount: manyEntries.length,
        },
        entries: manyEntries,
      });

      const line = document.getElementById('composition-qualifiers')!;
      expect(line).toBeVisible();
      expect(line).toHaveTextContent('10/12 matchs');
      expect(line.closest('#rail-entries')).not.toBeNull();
      const fold = screen.getByRole('button', { name: 'Équipes 9' });
      expect(fold).toHaveAttribute('aria-expanded', 'false');
      const list = document.getElementById(
        fold.getAttribute('aria-controls')!,
      )!;
      expect(list).not.toBeVisible();
      expect(
        line.compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING,
      ).toBeTruthy();
    },
  );

  it('keeps the header action available while the teams are folded', () => {
    renderBand({
      showTeamsSection: true,
      teamsHasListContent: true,
      teamsCanCompose: true,
      stage: {
        ...baseStage,
        manualEntryIds: manyEntries.map((entry) => entry.entryId),
      },
      entries: manyEntries,
    });

    expect(screen.getByRole('button', { name: 'Équipes 9' })).toHaveAttribute(
      'aria-expanded',
      'false',
    );
    expect(
      screen.getByRole('button', { name: 'Modifier les équipes' }),
    ).toBeVisible();
  });

  it('keeps the qualifiers section as the alert target without making it focusable', () => {
    renderBand({ showQualifiers: true, stage: waitingStage });

    const target = document.getElementById('composition-qualifiers')!;
    expect(target).not.toHaveAttribute('tabindex');
    expect(document.querySelectorAll('#composition-qualifiers')).toHaveLength(
      1,
    );
  });
});

const manyEntries = Array.from({ length: 9 }, (_, index) => ({
  entryId: `e${index + 1}`,
  displayName: `Team ${index + 1}`,
  status: 'Active' as const,
}));
